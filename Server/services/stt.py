"""
받아쓰기(STT). SenseVoice-Small int8 ONNX (sherpa-onnx) 를 쓴다. 자막과 최종 판정(cast_service)이 같은 모델을 쓴다.

모델 파일 위치는 아래 'SenseVoice 상수' 참고. 모델은 서버 시작 시 한 번만 불러온다.
입력은 16kHz 모노 float32 배열이어야 한다 (audio_analysis.decode_wav 의 출력).
"""

import logging
import os
import sys
from dataclasses import dataclass
from pathlib import Path

import numpy as np

log = logging.getLogger("voice.stt")

LANGUAGE = "ko"
CPU_THREADS = 8


@dataclass
class SttResult:
    text: str
    no_speech: float          # 잡음이면 1.0, 말소리면 0.0
    conf: float = 0.0         # SenseVoice 는 단어 확률을 주지 않아 항상 0.0
    tokens: int = 0           # 받아쓴 토큰 수 (서버 로그와 응답 stt.tokens)
    engine: str = "sensevoice"   # 응답 stt.engine, 서버 로그


# ─────────────────────────────────────────────────────────────
# SenseVoice 상수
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


def _model_path(p: Path) -> str:
    """모델 경로 문자열. 경로에 한글 등이 있으면 모델을 못 여는 경우가 있어, 가능하면 영문만 있는 상대 경로로 바꾼다."""
    if str(p).isascii():
        return str(p)
    try:
        rel = os.path.relpath(p)
    except ValueError:   # 다른 드라이브
        return str(p)
    return rel if rel.isascii() else str(p)


class SenseVoiceRecognizer:
    """SenseVoice-Small (sherpa-onnx) 래퍼.

    - 힌트를 줄 수 없다. 스펠 이름 맞추기는 skill_matcher 의 자모 매칭이 맡는다.
    - 한 번에 전체를 받아쓰는(비자기회귀) 방식이라 글자를 길게 지어내지 않는다.
    - no_speech: 빈 결과 / SENSEVOICE_NOISE_TEXTS / 말소리가 아닌 이벤트면 1.0, 아니면 0.0
    """

    engine = "sensevoice"

    def __init__(self):
        import sherpa_onnx

        d = sensevoice_model_dir()
        model, tokens = d / SENSEVOICE_MODEL_FILE, d / SENSEVOICE_TOKENS_FILE
        missing = [p.name for p in (model, tokens) if not p.is_file()]
        if missing:
            raise FileNotFoundError(
                f"SenseVoice 모델 파일이 없습니다: {d} (없는 파일: {', '.join(missing)}). "
                "services/stt.py 의 'SenseVoice 상수' 주석을 보고 모델을 받아 두세요.")

        self.model_dir = d
        self.recognizer = sherpa_onnx.OfflineRecognizer.from_sense_voice(
            model=_model_path(model),
            tokens=_model_path(tokens),
            num_threads=CPU_THREADS,
            language=SENSEVOICE_LANGUAGE,
            use_itn=SENSEVOICE_USE_ITN,
            debug=False,
        )

    def describe(self) -> str:
        return f"SenseVoice-Small int8 (sherpa-onnx, {SENSEVOICE_LANGUAGE or '자동 감지'}, 스레드 {CPU_THREADS})"

    def transcribe(self, audio: np.ndarray) -> SttResult:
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
        return SttResult(text=text, no_speech=1.0 if noise else 0.0,
                         tokens=len(r.tokens), engine=self.engine)

    def warmup(self) -> None:
        """첫 요청이 느린 것을 막기 위해 시작 시 한 번 돌려둔다."""
        self.transcribe(np.zeros(16000, dtype=np.float32))
