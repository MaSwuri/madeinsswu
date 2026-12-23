"""
음성 서비스(자막 + 최종 판정)를 서버 전체에서 하나만 만들어 공유한다.

- startup(): FastAPI 시작 시 한 번 호출. SenseVoice 모델을 불러오고 로딩 시간을 로그로 남긴다.
- service : CastService 인스턴스. 시작 전에는 None.
- sem     : 모델을 동시에 쓸 수 있는 요청 수 제한. 모델 하나를 여러 스레드가 동시에 쓰면 CPU 경합이 심하다.
- pending_finals : 모델을 기다리는 최종 판정 수. 0 보다 크면 자막은 새로 시작하지 않는다 (최종 판정 우선).
"""

import asyncio
import logging
import time

from .cast_service import CastService

MAX_CONCURRENT = 1

log = logging.getLogger("voice")

service: CastService | None = None
sem: asyncio.Semaphore | None = None
pending_finals: int = 0


async def startup() -> None:
    global service, sem

    # 수 초 걸리는 동기 작업이므로 별도 스레드에서 실행한다
    log.info("음성 인식 모델(SenseVoice) 로딩 중...")
    t0 = time.perf_counter()
    service = await asyncio.to_thread(CastService)
    sem = asyncio.Semaphore(MAX_CONCURRENT)
    log.info("음성 서버 준비 완료: %.2f초", time.perf_counter() - t0)
