using UnityEngine;

// 1_mob 진행 (점수 모드)
// - 클리어: 제한 시간 안에 이번 스테이지 점수가 목표 점수 이상 → 소환 중지 → 남은 몬스터 정리 → 배 호출
// - 실패: 시간 초과 → GameEvents.TimeUp → GameManager가 게임오버 (체력 0은 PlayerHealth가 PlayerDied로 처리)
// - 점수는 GameManager가 처치마다 RunState에 더함. 여기서는 RunState.StageScore만 확인
// - 시간은 플레이 중일 때만 줄어듦 (일시정지·컷신·로딩·게임오버 중에는 멈춤)
// 배 탑승이 끝나면 Stage1AutoBoatTransition이 StageCleared를 발행
public class MobStageDirector : MonoBehaviour
{
    [Header("클리어 조건")]
    [SerializeField, Min(1f)] private float timeLimit = 180f;   // 제한 시간(초)
    [SerializeField, Min(1)] private int targetScore = 1000;    // 목표 점수 (이번 스테이지에서 얻은 점수 기준)

    [Header("연결")]
    [SerializeField] private MonsterSpawner spawner;
    [SerializeField] private Stage1AutoBoatTransition boat;

    public float TimeLeft { get; private set; }
    public float TimeLimit => timeLimit;
    public int TargetScore => targetScore;
    public int StageScore
    {
        get
        {
            GameManager gm = GameManager.Instance;
            return gm != null && gm.Run != null ? gm.Run.StageScore : 0;
        }
    }

    private bool finished;   // 클리어 또는 시간 초과로 끝남

    void Awake() => TimeLeft = timeLimit;

    void Update()
    {
        if (finished) return;
        GameManager gm = GameManager.Instance;
        if (gm != null && !gm.IsPlaying) return;

        // 점수는 처치 순간 GameManager가 더하므로, 여기서는 매 프레임 확인만
        if (StageScore >= targetScore)
        {
            Clear();
            return;
        }

        TimeLeft = Mathf.Max(0f, TimeLeft - Time.deltaTime);
        if (TimeLeft <= 0f)
        {
            finished = true;
            GameEvents.RaiseTimeUp();   // → GameManager.TriggerGameOver
        }
    }

    private void Clear()
    {
        finished = true;
        if (spawner != null) spawner.enabled = false;              // 소환 중지
        if (GameManager.Instance != null) GameManager.Instance.SetCutscene(true); // 무적 + 커서 해제

        // 남은 몬스터 정리 (클리어 순간 한 번만 찾음, 컷신 중이라 점수 X)
        foreach (Monster m in FindObjectsByType<Monster>(FindObjectsSortMode.None))
            if (!m.IsDead) m.TakeDamage(9999f);

        if (boat != null) boat.TriggerBoatSequence();
        else GameEvents.RaiseStageCleared();                       // 배가 없으면 바로 다음 씬
    }
}
