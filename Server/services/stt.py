"""
받아쓰기(STT) 엔진 래퍼. 최종 판정(cast_service)이 쓴다.

엔진은 STT_ENGINE 으로 고른다. 두 엔진 모두 같은 함수(transcribe / token_limit / warmup / describe)와
같은 반환값(SttResult)을 쓰므로, 다른 파일은 create_recognizer() 로 만든 객체만 쓰면 된다.
    "whisper"    : faster-whisper (기존 방식)
    "sensevoice" : SenseVoice-Small int8 ONNX (sherpa-onnx). 모델 파일 위치는 아래 'SenseVoice 상수' 참고

모델은 서버 시작 시 한 번만 불러온다. 요청마다 불러오면 수 초씩 걸린다.
입력은 16kHz 모노 float32 배열이어야 한다 (audio_analysis.decode_wav 의 출력).
"""

import logging
import os
import sys
import time
from dataclasses import dataclass, replace
from pathlib import Path
from typing import Iterable

import numpy as np

log = logging.getLogger("voice.stt")

# ─────────────────────────────────────────────────────────────
# 엔진 선택
# ─────────────────────────────────────────────────────────────

# "whisper" / "sensevoice"
# 환경 변수 STT_ENGINE 이 있으면 그 값을 쓴다. 코드를 고치지 않고 바꿔 볼 수 있다.
#   Windows (cmd)        : set STT_ENGINE=sensevoice
#   Windows (PowerShell) : $env:STT_ENGINE = "sensevoice"
STT_ENGINE = os.environ.get("STT_ENGINE", "sensevoice").strip().lower()

# 두 엔진 공통
LANGUAGE = "ko"
CPU_THREADS = 8

# ─────────────────────────────────────────────────────────────
# Whisper 상수 (STT_ENGINE == "whisper")
# ─────────────────────────────────────────────────────────────

MODEL_SIZE = "small"      # GPU 서버라면 "large-v3"
DEVICE = "cpu"            # GPU: "cuda"
COMPUTE_TYPE = "int8"     # GPU: "float16"
BEAM_SIZE = 1             # 후보(스킬명)가 정해져 있으므로 탐색 폭이 넓을 필요가 없다

# 클라이언트(Unity)가 VAD 로 이미 잘라서 보내므로 기본은 끈다.
# 클라이언트가 앞뒤 무음을 길게 붙여 보낸다면 True 로 바꿔 서버에서 한 번 더 걸러낸다.
USE_VAD_FILTER = False

# 다시 받아쓰기(temperature fallback) 끄기.
#   faster-whisper 기본값은 [0.0, 0.2, ..., 1.0] 이라, 결과가 반복적이거나 확신이 낮으면 최대 6번까지 다시 받아쓴다.
#   작은 소리·무음에서 지어낸 긴 문장을 여러 번 만들며 20초 이상 걸리던 원인이라 숫자 하나(한 번만 받아씀)로 둔다.
TEMPERATURE = 0.0

# 생성 길이 제한(max_new_tokens). 스펠 목록(이름 + 별칭)에서 가장 긴 이름의 토큰 수로 자동 계산한다.
#   제한 = 가장 긴 이름 토큰 수 × FACTOR + MARGIN 을 [MIN, MAX] 로 묶는다.
#   MAX 는 힌트(최대 약 224토큰) + 제한 이 Whisper 한도 448 을 넘지 않게 하는 값이다.
TOKEN_LIMIT_FACTOR = 2
TOKEN_LIMIT_MARGIN = 8     # 문장부호, 시간 표시 토큰 등 여유분
TOKEN_LIMIT_MIN = 16
TOKEN_LIMIT_MAX = 96
TOKEN_LIMIT_CACHE_SIZE = 64   # 서로 다른 스펠 목록을 이만큼까지 기억한다 (넘으면 비우고 다시 계산)


@dataclass
class SttResult:
    text: str
    no_speech: float  # 세그먼트 중 최댓값. 세그먼트가 없으면 1.0
    conf: float       # 단어 확률 평균. 단어가 없으면 0.0
    tokens: int = 0                  # 실제로 생성한 토큰 수 (서버 로그와 응답 stt.tokens)
    token_limit: int | None = None   # 적용한 생성 길이 제한. None 이면 제한 없음
    engine: str = "whisper"          # 이 결과를 만든 엔진 (응답 stt.engine, 서버 로그)


@dataclass(frozen=True)
class TokenLimit:
    limit: int | None     # max_new_tokens 로 넘길 값. None 이면 제한 없음 (SenseVoice)
    longest: str          # 토큰 수가 가장 많은 이름
    longest_tokens: int   # 그 이름의 토큰 수
    elapsed_ms: float     # 처음 계산할 때 걸린 시간
    cached: bool = False  # True 면 저장해 둔 결과를 다시 쓴 것


class WhisperRecognizer:
    engine = "whisper"

    def __init__(self, initial_prompt: str | None = None):
        # SenseVoice 만 쓸 때는 faster-whisper 가 없어도 되도록 여기서 불러온다
        from faster_whisper import WhisperModel

        self.model = WhisperModel(
            MODEL_SIZE, device=DEVICE, compute_type=COMPUTE_TYPE,
            cpu_threads=CPU_THREADS,
        )
        self.initial_prompt = initial_prompt
        self._limit_cache: dict[frozenset, TokenLimit] = {}

    def describe(self) -> str:
        return f"faster-whisper {MODEL_SIZE} ({DEVICE}, {COMPUTE_TYPE}, 스레드 {CPU_THREADS})"

    def count_tokens(self, text: str) -> int:
        """Whisper 토크나이저 기준 토큰 수.

        받아쓰기 결과에서는 단어 앞에 띄어쓰기가 붙는 경우가 많아, 붙인 것과 안 붙인 것 중 큰 값을 쓴다.
        """
        tok = self.model.hf_tokenizer
        t = text.strip()
        return max(len(tok.encode(t, add_special_tokens=False).ids),
                   len(tok.encode(" " + t, add_special_tokens=False).ids))

    def token_limit(self, names: Iterable[str]) -> TokenLimit:
        """스펠 이름(별칭 포함) 목록에 맞는 생성 길이 제한. 같은 이름 묶음이면 저장해 둔 결과를 쓴다 (순서 무관)."""
        key = frozenset(n.strip() for n in names if n and n.strip())
        hit = self._limit_cache.get(key)
        if hit is not None:
            return replace(hit, cached=True)

        t0 = time.perf_counter()
        longest, longest_n = "", 0
        for name in sorted(key):   # 정렬해 두면 토큰 수가 같은 이름이 여럿일 때도 항상 같은 이름이 고정된다
            n = self.count_tokens(name)
            if n > longest_n:
                longest, longest_n = name, n
        limit = min(TOKEN_LIMIT_MAX, max(TOKEN_LIMIT_MIN, longest_n * TOKEN_LIMIT_FACTOR + TOKEN_LIMIT_MARGIN))
        result = TokenLimit(limit, longest, longest_n, (time.perf_counter() - t0) * 1000)

        if len(self._limit_cache) >= TOKEN_LIMIT_CACHE_SIZE:
            self._limit_cache.clear()
        self._limit_cache[key] = result
        return result

    def transcribe(self, audio: np.ndarray, initial_prompt: str | None = None,
                   max_new_tokens: int | None = None) -> SttResult:
        """max_new_tokens: 생성 길이 제한. None 이면 제한 없음 (token_limit() 의 limit 을 넘긴다)"""
        # 요청마다 힌트를 바꿀 수 있다. 주지 않으면 생성할 때 정한 기본 힌트를 쓴다.
        prompt = self.initial_prompt if initial_prompt is None else initial_prompt

        segments, _info = self.model.transcribe(
            audio,
            language=LANGUAGE,
            beam_size=BEAM_SIZE,
            temperature=TEMPERATURE,
            word_timestamps=False,
            initial_prompt=prompt,
            condition_on_previous_text=False,
            vad_filter=USE_VAD_FILTER,
            max_new_tokens=max_new_tokens,
        )
        # segments 는 제너레이터다. 여기서 소비하지 않으면 아래 계산이 빈 채로 통과한다.
        segs = list(segments)

        text = "".join(s.text for s in segs).strip()
        no_speech = max((s.no_speech_prob for s in segs), default=1.0)
        words = [w for s in segs for w in (s.words or [])]
        conf = sum(w.probability for w in words) / len(words) if words else 0.0

        # 생성한 토큰 수. 제한에 닿았으면 말이 아닌 소리에서 글자를 지어냈을 가능성이 높다 (판정은 그대로 진행)
        tokens = sum(len(s.tokens) for s in segs)
        if max_new_tokens is not None and tokens >= max_new_tokens - 1:
            log.warning("[STT] 생성 길이 제한(%d)에 도달: 지어낸 글자일 수 있음 \"%s\"",
                        max_new_tokens, text[:40])
        return SttResult(text=text, no_speech=float(no_speech), conf=float(conf),
                         tokens=tokens, token_limit=max_new_tokens, engine=self.engine)

    def warmup(self) -> None:
        """첫 요청이 느린 것을 막기 위해 시작 시 한 번 돌려둔다."""
        self.transcribe(np.zeros(16000, dtype=np.float32))


# ─────────────────────────────────────────────────────────────
# SenseVoice 상수 (STT_ENGINE == "sensevoice")
# ─────────────────────────────────────────────────────────────

# 모델 파일 위치: Server/models/sensevoice/<SENSEVOICE_MODEL_NAME>/{model.int8.onnx, tokens.txt}
#   받는 곳: https://github.com/k2-fsa/sherpa-onnx/releases/tag/asr-models
#            의 sherpa-onnx-sense-voice-zh-en-ja-ko-yue-2024-07-17.tar.bz2 (압축 약 1GB, fp32 모델 포함)
#            압축을 풀어 model.int8.onnx(약 240MB) 와 tokens.txt 만 남기면 된다.
#   Server/models/ 는 .gitignore 에 들어 있어 커밋되지 않는다.
#   환경 변수 SENSEVOICE_MODEL_DIR 로 다른 폴더를 지정할 수 있다.
SENSEVOICE_MODEL_NAME = "sherpa-onnx-sense-voice-zh-en-ja-ko-yue-2024-07-17"
SENSEVOICE_MODEL_FILE = "model.int8.onnx"
SENSEVOICE_TOKENS_FILE = "tokens.txt"

# 언어 고정. "" 이면 자동 감지하지만, 짧은 스펠 이름은 다른 언어로 잘못 감지될 수 있어 고정한다.
SENSEVOICE_LANGUAGE = LANGUAGE

# 역 텍스트 정규화(ITN: 말한 숫자를 "3" 처럼 바꾸고 문장부호를 붙임). 스펠 이름 매칭에 방해가 되어 끈다.
SENSEVOICE_USE_ITN = False

# 잡음으로 볼 결과 글자.
#   언어를 ko 로 고정하면 무음·잡음·웅웅거림에도 한 글자를 지어낸다 (실측: 0.8초 이상이면 "그", 0.5초 안팎이면 "응").
#   스펠 이름이 아니므로 잡음(NOISE)으로 처리한다. 튜닝 중 다른 글자가 반복해서 나오면 여기에 더한다.
SENSEVOICE_NOISE_TEXTS = ("그", "응")

# 말소리로 보는 이벤트 태그. 그 밖(<|BGM|> 등)이면 잡음으로 처리한다.
SENSEVOICE_SPEECH_EVENTS = ("<|Speech|>",)


def _server_dir() -> Path:
    """Server 폴더. PyInstaller 로 만든 exe 에서는 exe 가 있는 폴더 (dist/server)."""
    if getattr(sys, "frozen", False):
        return Path(sys.executable).resolve().parent
    return Path(__file__).resolve().parents[1]


def sensevoice_model_dir() -> Path:
    env = os.environ.get("SENSEVOICE_MODEL_DIR")
    if env:
        return Path(env)
    return _server_dir() / "models" / "sensevoice" / SENSEVOICE_MODEL_NAME


class SenseVoiceRecognizer:
    """SenseVoice-Small (sherpa-onnx) 래퍼. WhisperRecognizer 와 같은 함수·반환값을 쓴다.

    Whisper 와 다른 점
      - 힌트(initial_prompt)가 없다. 넘겨도 무시한다. 스펠 이름 맞추기는 skill_matcher 의 자모 매칭이 맡는다.
      - 한 번에 전체를 받아쓰는(비자기회귀) 방식이라 글자를 길게 지어내지 않는다. 생성 길이 제한이 필요 없다.
      - no_speech 확률과 단어 확률을 주지 않는다.
          no_speech: 빈 결과 / SENSEVOICE_NOISE_TEXTS / 말소리가 아닌 이벤트면 1.0, 아니면 0.0
          conf     : 항상 0.0
    """

    engine = "sensevoice"

    def __init__(self, initial_prompt: str | None = None):
        import sherpa_onnx

        d = sensevoice_model_dir()
        model, tokens = d / SENSEVOICE_MODEL_FILE, d / SENSEVOICE_TOKENS_FILE
        missing = [p.name for p in (model, tokens) if not p.is_file()]
        if missing:
            raise FileNotFoundError(
                f"SenseVoice 모델 파일이 없습니다: {d} (없는 파일: {', '.join(missing)}). "
                "services/stt.py 의 'SenseVoice 상수' 주석을 보고 모델을 받아 두세요.")

        self.model_dir = d
        self.initial_prompt = initial_prompt   # 호환용. 쓰지 않는다
        self.recognizer = sherpa_onnx.OfflineRecognizer.from_sense_voice(
            model=str(model),
            tokens=str(tokens),
            num_threads=CPU_THREADS,
            language=SENSEVOICE_LANGUAGE,
            use_itn=SENSEVOICE_USE_ITN,
            debug=False,
        )

    def describe(self) -> str:
        return f"SenseVoice-Small int8 (sherpa-onnx, {SENSEVOICE_LANGUAGE or '자동 감지'}, 스레드 {CPU_THREADS})"

    def token_limit(self, names: Iterable[str]) -> TokenLimit:
        """생성 길이 제한이 필요 없다. 호출하는 쪽을 그대로 두려고 '제한 없음'을 돌려준다."""
        return TokenLimit(limit=None, longest="", longest_tokens=0, elapsed_ms=0.0, cached=True)

    def transcribe(self, audio: np.ndarray, initial_prompt: str | None = None,
                   max_new_tokens: int | None = None) -> SttResult:
        """initial_prompt, max_new_tokens 는 Whisper 와 호출 모양을 맞추려고 받기만 한다."""
        stream = self.recognizer.create_stream()
        stream.accept_waveform(16000, np.ascontiguousarray(audio, dtype=np.float32))
        self.recognizer.decode_stream(stream)
        r = stream.result

        text = r.text.strip()
        event = getattr(r, "event", "") or ""
        noise = (not text
                 or text in SENSEVOICE_NOISE_TEXTS
                 or (event != "" and event not in SENSEVOICE_SPEECH_EVENTS))
        if noise and text:
            log.debug("[STT] SenseVoice 잡음으로 처리: \"%s\" (event %s)", text, event or "-")
        return SttResult(text=text, no_speech=1.0 if noise else 0.0, conf=0.0,
                         tokens=len(r.tokens), token_limit=None, engine=self.engine)

    def warmup(self) -> None:
        """첫 요청이 느린 것을 막기 위해 시작 시 한 번 돌려둔다."""
        self.transcribe(np.zeros(16000, dtype=np.float32))


# ─────────────────────────────────────────────────────────────
# 엔진 만들기
# ─────────────────────────────────────────────────────────────

# 예전 이름. 다른 곳에서 SpeechRecognizer 를 직접 쓰고 있어도 동작하도록 남겨 둔다 (Whisper 고정)
SpeechRecognizer = WhisperRecognizer


def create_recognizer(engine: str | None = None):
    """STT_ENGINE(또는 engine)에 맞는 받아쓰기 객체를 만든다."""
    engine = (engine or STT_ENGINE).strip().lower()
    if engine == "whisper":
        return WhisperRecognizer()
    if engine == "sensevoice":
        return SenseVoiceRecognizer()
    raise ValueError(f"알 수 없는 STT_ENGINE: {engine!r} (whisper / sensevoice 중 하나)")
