using System.Collections.Generic;
using UnityEngine;

// 몬스터 처치 시 확률적으로 '아직 안 배운 스펠' 두루마리를 드랍
// - 확률: dropChance. 연속으로 pityKills번 안 나오면 다음 처치는 확정
// - 어떤 스펠인지: 안 배운 스펠 중 SpellData.ResolveDropWeight() 가중치 (1단계 60 / 2단계 30 / 3단계 10)
// - 두루마리가 플레이어에게 닿으면 RunState.Unlock → GameEvents.SpellUnlocked
// Managers 프리팹에 붙임 (모든 스테이지 공통)
public class DropSystem : MonoBehaviour
{
    [SerializeField] private SpellDatabase spellDatabase;
    [SerializeField] private SpellDrop dropPrefab;                 // 두루마리 프리팹
    [SerializeField, Range(0f, 1f)] private float dropChance = 0.35f;
    [SerializeField, Min(0)] private int pityKills = 3;            // 이만큼 연속 실패하면 다음은 확정 (0 = 끔)

    // 날아오는 중인 스펠: 같은 스펠이 두 번 드랍되지 않게
    private readonly HashSet<SpellData> pending = new HashSet<SpellData>();
    private int missStreak;

    private void OnEnable() => GameEvents.EnemyKilled += OnEnemyKilled;
    private void OnDisable() => GameEvents.EnemyKilled -= OnEnemyKilled;

    private void OnEnemyKilled(Monster monster)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || !gm.IsPlaying || gm.Run == null) return;   // 클리어 후 정리된 몬스터는 드랍 X
        if (dropPrefab == null || spellDatabase == null) return;
        if (monster != null && monster.isTutorial) return;           // 튜토리얼 몬스터는 드랍 X

        bool guaranteed = pityKills > 0 && missStreak >= pityKills;
        if (!guaranteed && Random.value > dropChance)
        {
            missStreak++;
            return;
        }

        SpellData spell = PickLockedSpell(gm.Run);
        if (spell == null) return;          // 다 배웠으면 드랍 없음
        missStreak = 0;

        // [추가] 어떤 스펠이 드랍됐는지 Console에 표시
        Debug.Log($"[DropSystem] 드랍: {spell.spellName} ({spell.elementType} {spell.tier}단계){(guaranteed ? " - 확정(pity)" : "")}");
        
        pending.Add(spell);
        SpellDrop drop = Instantiate(dropPrefab, monster.AimPoint, Quaternion.identity);
        drop.Init(spell, OnDropFinished);
    }

    // 안 배운 스펠 중 가중치 랜덤 (가중치가 클수록 잘 나옴)
    private SpellData PickLockedSpell(RunState run)
    {
        float total = 0f;
        foreach (SpellData s in spellDatabase.All)
            if (CanDrop(s, run)) total += s.ResolveDropWeight();
        if (total <= 0f) return null;

        float r = Random.value * total;
        SpellData last = null;
        foreach (SpellData s in spellDatabase.All)
        {
            if (!CanDrop(s, run)) continue;
            last = s;
            r -= s.ResolveDropWeight();
            if (r <= 0f) return s;
        }
        return last;   // 소수점 오차 대비
    }

    private bool CanDrop(SpellData s, RunState run) =>
        s != null && !run.IsUnlocked(s) && !pending.Contains(s);

    // 두루마리가 끝났을 때 (collected = 플레이어에게 닿음 / false = 씬 전환 등으로 사라짐)
    private void OnDropFinished(SpellData spell, bool collected)
    {
        pending.Remove(spell);

        if (!collected)
        {
            // [추가] 날아오다 씬이 바뀌어 못 먹은 경우
            Debug.Log($"[DropSystem] 획득 실패(사라짐): {spell.spellName}");
            return;
        }

        if (GameManager.Instance == null || GameManager.Instance.Run == null) return;

        // [변경] Unlock 결과(새로 배웠는지)를 로그로 확인
        bool isNew = GameManager.Instance.Run.Unlock(spell);   // → GameEvents.SpellUnlocked
        Debug.Log($"[DropSystem] 획득: {spell.spellName} → {(isNew ? "해금 완료" : "이미 배운 스펠")} (총 {GameManager.Instance.Run.Unlocked.Count}개)");
    }
}