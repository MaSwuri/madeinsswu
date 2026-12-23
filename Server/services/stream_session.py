"""자막용 소리 변환: Unity 마이크의 샘플레이트 → 16kHz"""

from math import gcd

import numpy as np
from scipy.signal import resample_poly

from .audio_analysis import TARGET_SR


def to_16k(x: np.ndarray, sr: int) -> np.ndarray:
    """모노 float32 배열을 16kHz 로 바꾼다 (audio_analysis.decode_wav 와 같은 방식).

    음성 인식 모델은 16kHz 입력을 가정하므로 반드시 거쳐야 한다.
    """
    if sr != TARGET_SR:
        g = gcd(sr, TARGET_SR)
        x = resample_poly(x, TARGET_SR // g, sr // g)
    return np.ascontiguousarray(x, dtype=np.float32)
