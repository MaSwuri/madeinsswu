// 한 판 데이터
// 해금 스펠, 처치 수, 점수, Unlock()하면 SpellUnlocked 발행.
// GameManager가 생성 후 보관 (씬 오브젝트 아님.)
using System.Collections.Generic;
using UnityEngine;

public class RunState
{
    private readonly HashSet<SpellData> unlocked = new HashSet<SpellData>();
    private readonly List<SpellData> unlockOrder = new List<SpellData>();

    public IReadOnlyCollection<SpellData> Unlocked => unlocked;   // 배운 스펠 (조회용)
    public IReadOnlyList<SpellData> UnlockOrder => unlockOrder;   // 배운 순서 (도감 표시용)
    public int Kills { get; private set; }                        // 판 전체 처치 수
    public int Score { get; private set; }                        // 판 전체 점수
    public float StartTime { get; }                               // 판 시작 시각 (플레이 시간 계산용)

    public RunState(IEnumerable<SpellData> startSpells = null)
    {
        StartTime = Time.time;
        if (startSpells == null) return;
        foreach (SpellData spell in startSpells) AddSpell(spell);   // 시작 스펠은 알림 없이 추가
    }

    public bool IsUnlocked(SpellData spell) => spell != null && unlocked.Contains(spell);

    // 새로 배우면 true + SpellUnlocked 이벤트
    public bool Unlock(SpellData spell)
    {
        if (!AddSpell(spell)) return false;
        GameEvents.RaiseSpellUnlocked(spell);
        return true;
    }

    public void AddKill(int score = 0)
    {
        Kills++;
        Score += score;
    }

    public void AddScore(int amount) => Score += amount;

    private bool AddSpell(SpellData spell)
    {
        if (spell == null || !unlocked.Add(spell)) return false;   // 이미 배운 스펠이면 false
        unlockOrder.Add(spell);
        return true;
    }
}