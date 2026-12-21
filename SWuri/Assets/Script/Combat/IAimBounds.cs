using UnityEngine;

// 점 하나가 아니라 '몸 전체 상자'로 조준 판정을 받는 대상 (Monster, BossController)
// AimTargeter가 이 상자를 화면에 투영해서, 조준 원이 상자에 닿으면 타겟으로 잡음
// 구현하지 않은 대상은 기존처럼 AimPoint 한 점으로 판정
public interface IAimBounds
{
    Bounds AimBounds { get; }
}
