using UnityEngine;

// 조준해서 스펠로 맞힐 수 있는 대상 (몬스터, 나중에 보스)
// IDamageable(맞을 수 있음) + 조준할 몸 중심 위치
public interface ITargetable : IDamageable
{
    Vector3 AimPoint { get; }   // 스펠이 날아갈 몸 중심
}