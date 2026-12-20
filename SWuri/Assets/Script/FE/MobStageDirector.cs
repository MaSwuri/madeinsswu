using UnityEngine;

// 1_mob 진행: 몬스터를 목표 수만큼 잡으면 → 소환 중지 → 남은 몬스터 정리 → 배 호출
// 배 탑승이 끝나면 Stage1AutoBoatTransition이 StageCleared를 발행
public class MobStageDirector : MonoBehaviour
{
    [SerializeField] private int killsToClear = 10;
    [SerializeField] private MonsterSpawner spawner;
    [SerializeField] private Stage1AutoBoatTransition boat;

    public int Kills { get; private set; }
    public int KillsToClear => killsToClear;
    public event System.Action<int, int> ProgressChanged; // HUD용 (현재, 목표)

    private bool cleared;

    void OnEnable() => GameEvents.EnemyKilled += OnEnemyKilled;
    void OnDisable() => GameEvents.EnemyKilled -= OnEnemyKilled;
    void Start() => ProgressChanged?.Invoke(Kills, killsToClear);

    private void OnEnemyKilled(Monster monster)
    {
        if (cleared) return;
        Kills++;
        ProgressChanged?.Invoke(Kills, killsToClear);
        if (Kills >= killsToClear) Clear();
    }

    private void Clear()
    {
        cleared = true;
        if (spawner != null) spawner.enabled = false;              // 소환 중지
        if (GameManager.Instance != null) GameManager.Instance.SetCutscene(true); // 무적 + 커서 해제

        // 남은 몬스터 정리 (클리어 순간 한 번만 찾음)
        foreach (Monster m in FindObjectsByType<Monster>(FindObjectsSortMode.None))
            if (!m.IsDead) m.TakeDamage(9999f);

        if (boat != null) boat.TriggerBoatSequence();
        else GameEvents.RaiseStageCleared();                       // 배가 없으면 바로 다음 씬
    }
}