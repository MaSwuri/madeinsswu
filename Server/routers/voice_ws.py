"""
음성 시전 웹소켓 (자막 + 판정 통합): /ws/voice/cast

소리를 한 번만 보낸다. 서버가 조각을 모아 두었다가, 말하는 동안에는 자막(partial)을,
end 를 받으면 모은 소리 전체로 최종 판정(result)을 보낸다. 자막과 판정 모두 같은 STT 모델(SenseVoice)을 쓴다.

Unity → 서버
  텍스트 {"type": "skills", "skills": [{"id": "...", "name": "...", "aliases": [...]}]}  연결 직후, 목록이 바뀔 때
  텍스트 {"type": "start", "id": "v1", "sample_rate": 16000}                           키를 누를 때
  바이너리 PCM16 모노 리틀엔디언 조각 (헤더 없음, 약 0.1초씩)                              말하는 동안
  텍스트 {"type": "end", "id": "v1"}                                                    키를 뗄 때 → 최종 판정
  텍스트 {"type": "cancel", "id": "v1"}                                                 버릴 때

서버 → Unity
  {"type": "skills_ack", "count", "warnings"}
  {"type": "partial", "id", "seq", "text", "text_roman", "audio_sec"}   말하는 동안 (글자가 바뀔 때만)
  {"type": "result", "id", "success", "reject_reason", "skill", "stt", "audio", "timing_ms"}   end 후 1번
  {"type": "error", "id", "code", "message"}

규칙
  - 연결 하나에 발화 하나. 새 start 가 오면 이전 발화는 버린다.
  - 최종 판정이 먼저: 모델이 사용 중이거나 판정이 기다리고 있으면 이번 자막은 건너뛴다.
  - end 를 받은 뒤에는 그 발화의 자막을 더 보내지 않는다.
"""

import asyncio
import io
import json
import logging
import wave

import numpy as np
from fastapi import APIRouter, WebSocket, WebSocketDisconnect

from services import romanize
from services import skill_matcher as sm
from services import voice_runtime
from services.cast_service import PROTOCOL_VERSION, CastError, build_error
from services.stream_session import to_16k

log = logging.getLogger("voice.cast")
router = APIRouter(prefix="/ws/voice", tags=["Voice WebSocket"])

# ── 설정값 (테스트 후 조정) ──
PARTIAL_INTERVAL_SEC = 0.5   # 자막 간격 (받은 소리 길이 기준). 늦으면 늘리고, 답답하면 줄인다
MAX_UTTERANCE_SEC = 5.0      # 발화 최대 길이 (판정 한도와 같음). 넘는 조각은 버린다
MIN_SAMPLE_RATE = 8000
MAX_SAMPLE_RATE = 48000


class Utterance:
    """start ~ end 사이의 발화 1개. PCM16 조각을 원래 샘플레이트 그대로 모은다."""

    def __init__(self, uid: str, sample_rate: int):
        self.id = uid
        self.sample_rate = sample_rate
        self.pcm = bytearray()
        self.max_bytes = int(MAX_UTTERANCE_SEC * sample_rate) * 2
        self.ended = False            # end 를 받음 (자막을 더 보내지 않음)
        self.cancelled = False        # 버려짐 (결과도 보내지 않음)
        self.partial_running = False
        self.next_partial_sec = PARTIAL_INTERVAL_SEC
        self.seq = 0
        self.last_text = ""

    @property
    def sec(self) -> float:
        return len(self.pcm) / 2 / self.sample_rate

    def add(self, data: bytes) -> None:
        room = self.max_bytes - len(self.pcm)
        if room > 0:
            self.pcm += data[:room]

    def samples(self) -> bytes:
        return bytes(self.pcm[: len(self.pcm) // 2 * 2])   # 홀수 바이트가 섞여도 짝수로 자른다

    def wav(self) -> bytes:
        """모은 소리를 WAV 로 (판정 함수 CastService.process 가 WAV 를 받는다)."""
        buf = io.BytesIO()
        with wave.open(buf, "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(self.sample_rate)
            w.writeframes(self.samples())
        return buf.getvalue()


def pcm_to_16k(pcm: bytes, sample_rate: int) -> np.ndarray:
    x = np.frombuffer(pcm, dtype="<i2").astype(np.float32) / 32768.0
    return to_16k(x, sample_rate)


@router.websocket("/cast")
async def voice_cast(ws: WebSocket):
    await ws.accept()
    log.info("[cast] 연결됨")

    skills: dict | None = None        # 이 연결의 스킬 목록
    utt: Utterance | None = None      # 지금 받고 있는 발화
    tasks: set[asyncio.Task] = set()  # 진행 중인 자막·판정 (참조 유지용)

    async def send(obj: dict) -> None:
        try:
            await ws.send_text(json.dumps(obj, ensure_ascii=False))
        except Exception:
            pass   # 그 사이 연결이 끊긴 경우

    def error(code: str, message: str, uid=None) -> dict:
        e = build_error(code, message, uid)
        e["id"] = uid
        return e

    def spawn(coro) -> None:
        t = asyncio.create_task(coro)
        tasks.add(t)
        t.add_done_callback(tasks.discard)

    # ── 자막 ──
    async def maybe_partial(u: Utterance) -> None:
        if u.ended or u.cancelled or u.partial_running or not skills or u.sec < u.next_partial_sec:
            return
        u.next_partial_sec = (int(u.sec / PARTIAL_INTERVAL_SEC) + 1) * PARTIAL_INTERVAL_SEC
        sem = voice_runtime.sem
        if voice_runtime.service is None or sem is None or sem.locked() or voice_runtime.pending_finals > 0:
            return   # 최종 판정 우선: 모델이 바쁘면 이번 자막은 건너뛴다
        await sem.acquire()   # 바로 위에서 비어 있음을 확인했으므로 기다리지 않는다
        u.partial_running = True
        u.seq += 1
        spawn(run_partial(u, u.seq, u.samples(), skills))

    async def run_partial(u: Utterance, seq: int, pcm: bytes, hint: dict) -> None:
        try:
            text = await asyncio.to_thread(
                lambda: voice_runtime.service.partial_text(pcm_to_16k(pcm, u.sample_rate), hint))
        except Exception:
            log.exception("[cast] 자막 받아쓰기 실패")
            text = None
        finally:
            voice_runtime.sem.release()
            u.partial_running = False

        if text is None or u.ended or u.cancelled or text == u.last_text:
            return
        u.last_text = text
        await send({
            "type": "partial", "version": PROTOCOL_VERSION, "id": u.id, "seq": seq,
            "text": text, "text_roman": romanize.to_roman(text), "audio_sec": round(len(pcm) / 2 / u.sample_rate, 2),
        })

    # ── 최종 판정 ──
    async def finish(u: Utterance, hint: dict) -> None:
        wav = u.wav()
        voice_runtime.pending_finals += 1   # 기다리는 동안 새 자막이 시작되지 않게 표시
        waiting = True
        try:
            async with voice_runtime.sem:
                voice_runtime.pending_finals -= 1
                waiting = False
                try:
                    res = await asyncio.to_thread(voice_runtime.service.process, wav, u.id, hint)
                except CastError as e:      # 너무 짧음 등
                    res = build_error(e.code, str(e), u.id)
                except Exception as e:
                    log.exception("[cast] 판정 중 예외")
                    res = build_error("INTERNAL", f"{type(e).__name__}: {e}", u.id)
        finally:
            if waiting:
                voice_runtime.pending_finals -= 1

        if u.cancelled:
            return
        res["id"] = u.id
        if res.get("type") == "cast_result":
            res["type"] = "result"
            res["stt"]["text_roman"] = romanize.to_roman(res["stt"]["text"])
            log.info("[cast] %s %s \"%s\" (%dms)", u.id,
                     f"발동 {res['skill']['name']}" if res["success"] else f"불발 {res['reject_reason']}",
                     res["stt"]["text"], res["timing_ms"]["total"])
        else:
            log.info("[cast] %s 오류 %s: %s", u.id, res.get("code"), res.get("message"))
        await send(res)

    # ── 수신 루프 ──
    try:
        while True:
            msg = await ws.receive()
            if msg["type"] == "websocket.disconnect":
                break

            data = msg.get("bytes")
            if data is not None:   # 소리 조각
                if utt is not None and not utt.ended and not utt.cancelled:
                    utt.add(data)
                    await maybe_partial(utt)
                continue

            text = msg.get("text")
            if text is None:
                continue
            try:
                m = json.loads(text)
                kind = m.get("type")
            except (json.JSONDecodeError, AttributeError):
                await send(error("BAD_MESSAGE", "JSON 객체가 아닌 텍스트입니다"))
                continue
            uid = str(m.get("id") or "")

            if kind == "skills":
                try:
                    skills = sm.parse_skill_list(m.get("skills"))
                except sm.SkillListError as e:
                    await send(error("BAD_SKILL_LIST", str(e)))
                    continue
                warnings = sm.find_collisions(skills)
                log.info("[cast] 스킬 %d개: %s", len(skills), ", ".join(v["name"] for v in skills.values()))
                for w in warnings:
                    log.warning("[cast] 비슷한 스킬 이름: %s", w)
                await send({"type": "skills_ack", "version": PROTOCOL_VERSION,
                            "count": len(skills), "warnings": warnings})

            elif kind == "start":
                if utt is not None:
                    utt.cancelled = True   # 이전 발화는 버린다
                    utt = None
                sr = m.get("sample_rate")
                if not isinstance(sr, int) or isinstance(sr, bool) or not MIN_SAMPLE_RATE <= sr <= MAX_SAMPLE_RATE:
                    await send(error("BAD_SAMPLE_RATE", f"sample_rate 가 올바르지 않습니다: {sr!r}", uid))
                    continue
                utt = Utterance(uid, sr)

            elif kind == "end":
                if utt is None or utt.id != uid:
                    await send(error("NO_UTTERANCE", "start 를 받지 않은 발화입니다", uid))
                    continue
                u, utt = utt, None
                u.ended = True
                if voice_runtime.service is None or voice_runtime.sem is None:
                    await send(error("NOT_READY", "음성 판정 모델이 아직 준비되지 않았습니다", uid))
                elif not skills:
                    await send(error("NO_SKILL_LIST", "스킬 목록(skills)을 받기 전입니다", uid))
                else:
                    spawn(finish(u, skills))

            elif kind == "cancel":
                if utt is not None and utt.id == uid:
                    utt.cancelled = True
                    utt = None

            else:
                await send(error("UNKNOWN_TYPE", f"알 수 없는 메시지입니다: {kind}", uid))

    except WebSocketDisconnect:
        pass
    finally:
        if utt is not None:
            utt.cancelled = True
        log.info("[cast] 연결 종료")
