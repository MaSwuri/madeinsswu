// 이벤트 허브
// EnemyKilled, SpellCast, SpellUnlocked, PlayerDied, TimeUp, StageCleared와 각 발행 메서드
// 실행할 때마다 구독자 초기화
using System;
using UnityEngine;

public static class GameEvents
{
    public static event Action<Monster> EnemyKilled;          // 몬스터 처치
    public static event Action<SpellData, float> SpellCast;   // 스펠 시전 (스펠, 영창 보너스)
    public static event Action<SpellData> SpellUnlocked;      // 스펠 해금
    public static event Action PlayerDied;                    // 플레이어 사망
    public static event Action TimeUp;                        // [추가] 제한 시간 초과 (실패)
    public static event Action StageCleared;                  // 스테이지 클리어

    public static void RaiseEnemyKilled(Monster monster) => EnemyKilled?.Invoke(monster);
    public static void RaiseSpellCast(SpellData spell, float power) => SpellCast?.Invoke(spell, power);
    public static void RaiseSpellUnlocked(SpellData spell) => SpellUnlocked?.Invoke(spell);
    public static void RaisePlayerDied() => PlayerDied?.Invoke();
    public static void RaiseTimeUp() => TimeUp?.Invoke();
    public static void RaiseStageCleared() => StageCleared?.Invoke();

    // 플레이를 시작할 때마다 이전 구독자 삭제
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetAll()
    {
        EnemyKilled = null;
        SpellCast = null;
        SpellUnlocked = null;
        PlayerDied = null;
        TimeUp = null;
        StageCleared = null;
    }
}