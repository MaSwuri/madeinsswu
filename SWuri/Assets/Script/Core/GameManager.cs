using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameState { Title, Cutscene, Playing, Paused, Loading, GameOver, Ending }

[Serializable]
public class StageInfo
{
    public string sceneName;
    public GameState startState = GameState.Playing;
    [Tooltip("켜면 이 스테이지에 들어올 때 모든 스펠을 배운 상태가 됨")]
    public bool unlockAllSpells = false;
}

// 게임 상태 + 씬 흐름 + 한 판 데이터(RunState) + 커서 잠금 관리
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("씬 흐름")]
    [SerializeField] private string titleSceneName = "0_intro";
    [SerializeField] private string creditSceneName = "4_credit";
    [SerializeField] private List<StageInfo> stages = new List<StageInfo>();

    [Header("스펠")]
    [SerializeField] private SpellDatabase spellDatabase;   // 시작 스펠을 꺼낼 전체 스펠 목록
    public SpellDatabase SpellDatabase => spellDatabase;

    // [변경] 처치 점수 = 기본 점수 × 상성 배수 × 단계(Tier) 배수 (마지막 일격 스펠 기준)
    [Header("점수")]
    [SerializeField] private int killScore = 100;           // 기본 점수 (모든 몬스터 같음)
    [Tooltip("상성 배수 (스펠 속성 vs 몬스터 속성, ElementChart 기준)")]
    [SerializeField] private float advantageScoreMul = 1.5f;     // 유리
    [SerializeField] private float neutralScoreMul = 1f;         // 보통 (노말 스펠·노말 몬스터·같은 속성)
    [SerializeField] private float disadvantageScoreMul = 0.5f;  // 불리
    [Tooltip("스펠 단계(Tier) 배수 (0, 1, 2, 3단계 순서)")]
    [SerializeField] private float[] tierScoreMul = { 1f, 1f, 1.5f, 2f };

    [Header("페이드")]
    [SerializeField] private float fadeTime = 0.4f;

    public GameState State { get; private set; } = GameState.Title;
    public bool IsPlaying => State == GameState.Playing;
    public int CurrentStageIndex { get; private set; } = -1;
    public RunState Run { get; private set; }            // 한 판 데이터

    // [커서] 지금 커서를 잠가야 하는가: 등록된 스테이지에서 플레이 중일 때만
    public bool ShouldLockCursor => State == GameState.Playing && CurrentStageIndex >= 0;

    public event Action<GameState> StateChanged;

    private bool isLoading;
    private const string SavedStageKey = "SavedStageIndex";
    private const string SavedSpellsKey = "SavedSpells";   // 배운 스펠의 에셋 이름 (줄바꿈으로 구분)

    // 저장된 스테이지 번호 (없으면 0 = 처음)
    public int SavedStageIndex => PlayerPrefs.GetInt(SavedStageKey, 0);
    // 이어하기 가능 여부: 첫 스테이지를 깬 기록이 있거나(보스방 등), 기본 스펠 말고 모은 스펠이 있을 때
    public bool HasSave => SavedStageIndex > 0 || GetSavedSpells().Exists(s => !s.unlockedByDefault);

    private bool restarting;   // [추가] 다시 하기로 같은 씬을 여는 중 (스테이지 점수 되돌리기용)

    // 새 판 데이터: 기본 스펠(unlockedByDefault) + 지금까지 모은 스펠을 배운 상태로 시작
    private RunState CreateRun()
    {
        RunState run = new RunState(spellDatabase != null ? spellDatabase.DefaultSpells : null);
        run.UnlockAllSilently(GetSavedSpells());
        return run;
    }

    // ===== 초기화 (Managers가 UIManager.Init() 다음에 호출) =====
    public void Init()
    {
        Instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;

        UIManager ui = UIManager.Instance;
        if (ui != null)
        {
            ui.PanelOpened += OnPanelOpened;
            ui.PanelClosed += OnPanelClosed;
        }
        else
        {
            Debug.LogError("[GameManager] UIManager가 없습니다.", this);
        }

        // 게임 사건 구독
        GameEvents.PlayerDied += TriggerGameOver;
        GameEvents.TimeUp += TriggerGameOver;     // [추가] 시간 초과도 게임오버
        GameEvents.StageCleared += OnStageCleared;
        GameEvents.EnemyKilled += OnEnemyKilled;
        GameEvents.SpellUnlocked += OnSpellUnlocked;
    }

    private void OnDestroy()
    {
        if (Instance != this) return;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (UIManager.Instance != null)
        {
            UIManager.Instance.PanelOpened -= OnPanelOpened;
            UIManager.Instance.PanelClosed -= OnPanelClosed;
        }
        GameEvents.PlayerDied -= TriggerGameOver;
        GameEvents.TimeUp -= TriggerGameOver;
        GameEvents.StageCleared -= OnStageCleared;
        GameEvents.EnemyKilled -= OnEnemyKilled;
        GameEvents.SpellUnlocked -= OnSpellUnlocked;
        Instance = null;
    }

    // ===== 상태 변경 =====
    public void SetState(GameState next)
    {
        State = next;
        Time.timeScale = (next == GameState.Paused || next == GameState.GameOver) ? 0f : 1f;

        if (UIManager.Instance != null)
        {
            UIManager.Instance.IsLocked =
                !(next == GameState.Title || next == GameState.Playing || next == GameState.Paused);
        }

        ApplyCursor();                 // [커서]
        StateChanged?.Invoke(next);
    }

    // [커서] 커서 잠금·보이기는 여기서만 정한다
    private void ApplyCursor()
    {
        bool lockIt = ShouldLockCursor;
        Cursor.lockState = lockIt ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !lockIt;
    }

    public void SetCutscene(bool on)
    {
        if (on && State == GameState.Playing) SetState(GameState.Cutscene);
        else if (!on && State == GameState.Cutscene) SetState(GameState.Playing);
    }

    // 게임 오버 (PlayerDied·TimeUp 이벤트로 호출됨)
    public void TriggerGameOver()
    {
        if (State != GameState.Playing) return;
        SetState(GameState.GameOver);
        if (UIManager.Instance != null) UIManager.Instance.Open(PanelType.GameOver, force: true);
    }

    public void BeginLoading() => SetState(GameState.Loading);

    private void OnPanelOpened(PanelType type)
    {
        if (State == GameState.Playing) SetState(GameState.Paused);
    }

    private void OnPanelClosed()
    {
        if (State == GameState.Paused) SetState(GameState.Playing);
    }

    // ===== 게임 사건 처리 =====
    private void OnStageCleared()
    {
        if (State == GameState.GameOver) return;   // 죽은 뒤 들어온 클리어는 무시
        LoadNextStage();
    }

    private void OnEnemyKilled(Monster monster)
    {
        if (State != GameState.Playing) return;   // 컷신 중 정리된 몬스터는 점수 X
        if (monster != null && monster.isTutorial) return;   // 튜토리얼 몬스터는 점수 X
        int score = CalcKillScore(monster, monster != null ? monster.KilledBy : null);
        Run?.AddKill(score);                      // [변경] 처치 수 +1, 점수 + 공식 점수

        // [추가] 몬스터 머리 위 점수 팝업 (0점이면 안 띄움)
        if (score > 0 && monster != null)
        {
            Bounds b = monster.AimBounds;
            ScorePopup.Spawn(b.center + Vector3.up * (b.extents.y + 0.2f), score, monster.element);   // 몬스터 속성 색
        }
#if UNITY_EDITOR
        if (monster != null)
            Debug.Log($"[Score] {monster.name}({monster.element}) ← " +
                      (monster.KilledBy != null ? $"{monster.KilledBy.spellName}({monster.KilledBy.elementType} T{monster.KilledBy.tier})" : "스펠 없음") +
                      $" : +{score} (스테이지 {Run?.StageScore})");
#endif
    }

    // [추가] 처치 점수 = 기본 점수 × 상성 배수 × 단계(Tier) 배수 (반올림)
    // - 스펠 없이 죽은 몬스터(디버그 즉사 등)는 0점
    public int CalcKillScore(Monster monster, SpellData spell)
    {
        if (monster == null || spell == null) return 0;

        float affinity = ElementChart.Get(spell.elementType, monster.element) switch
        {
            Affinity.Advantage => advantageScoreMul,
            Affinity.Disadvantage => disadvantageScoreMul,
            _ => neutralScoreMul,
        };
        float tier = (tierScoreMul != null && tierScoreMul.Length > 0)
            ? tierScoreMul[Mathf.Clamp(spell.tier, 0, tierScoreMul.Length - 1)]
            : 1f;
        return Mathf.RoundToInt(killScore * affinity * tier);
    }

    // 다음 스테이지 진행도 저장 (클리어 팝업에서 메인 갈 때 호출)
    public void SaveNextStageProgress()
    {
        int next = CurrentStageIndex + 1;
        if (next < stages.Count)
        {
            PlayerPrefs.SetInt(SavedStageKey, next);
            PlayerPrefs.Save();
        }
    }

    // 스펠을 새로 배울 때마다 스테이지 기록과 함께 저장 (죽어서 타이틀로 나가도 유지)
    private void OnSpellUnlocked(SpellData spell)
    {
        if (Run == null || CurrentStageIndex < 0) return;

        List<string> names = new List<string>();
        foreach (SpellData s in Run.UnlockOrder) names.Add(s.name);
        PlayerPrefs.SetString(SavedSpellsKey, string.Join("\n", names));
        // 다음 스테이지로 넘어가는 중에 배워도 저장된 스테이지가 뒤로 가지 않게 큰 쪽을 사용
        PlayerPrefs.SetInt(SavedStageKey, Mathf.Max(SavedStageIndex, CurrentStageIndex));
        PlayerPrefs.Save();
    }

    // 저장된 스펠을 배운 순서대로 (새 판 시작, 타이틀 도감에서 사용)
    public List<SpellData> GetSavedSpells()
    {
        List<SpellData> list = new List<SpellData>();
        if (spellDatabase == null) return list;

        foreach (string spellName in PlayerPrefs.GetString(SavedSpellsKey, "").Split('\n'))
            foreach (SpellData s in spellDatabase.All)
                if (s != null && s.name == spellName) { list.Add(s); break; }
        return list;
    }

    // 모은 스펠 초기화 (타이틀 오른쪽 아래 동그란 버튼에서만 호출)
    public void ResetSpells()
    {
        PlayerPrefs.DeleteKey(SavedSpellsKey);
        PlayerPrefs.Save();
    }

    // 스테이지 진행도 초기화 (엔딩 보거나 새 게임 시작할 때). 모은 스펠은 남김
    public void ClearSave()
    {
        PlayerPrefs.DeleteKey(SavedStageKey);
        PlayerPrefs.Save();
    }

    // ===== 씬 이동 =====
    // 새 게임 시작: 저장된 스테이지만 지우고 stages[0]부터 (모은 스펠은 유지)
    public void StartNewGame()
    {
        ClearSave();
        Run = CreateRun();
        if (stages.Count > 0) LoadScene(stages[0].sceneName);
    }

    // 이어하기: HasSave일 때만. 저장된 스테이지가 없으면(크레딧까지 본 뒤) 처음 스테이지부터
    public void ContinueGame()
    {
        if (!HasSave) return;

        Run = CreateRun();
        int idx = Mathf.Clamp(SavedStageIndex, 0, stages.Count - 1);
        if (stages.Count > 0) LoadScene(stages[idx].sceneName);
    }

    // 현재 스테이지 진행도 저장 (설정창에서 메인으로 나갈 때 호출)
    public void SaveCurrentStageAndGoToTitle()
    {
        if (CurrentStageIndex >= 0)
        {
            PlayerPrefs.SetInt(SavedStageKey, CurrentStageIndex);
            PlayerPrefs.Save();
        }
        GoToTitle();
    }

    // 다음 스테이지로 이동할 때도 자동 저장
    public void LoadNextStage()
    {
        int next = CurrentStageIndex + 1;
        if (next < stages.Count)
        {
            PlayerPrefs.SetInt(SavedStageKey, next);
            PlayerPrefs.Save();
            LoadScene(stages[next].sceneName);
        }
        else
        {
            ClearSave(); // 다 깼으면 저장 초기화
            GoToTitle();
        }
    }

    // 클리어 팝업의 [MAIN MENU] 버튼용: 저장하고 메인으로
    public void SaveAndGoToTitle()
    {
        SaveNextStageProgress();
        GoToTitle();
    }

    // 다시 하기: Run은 그대로 유지 (배운 스펠 유지), 점수·처치 수만 이번 스테이지 시작 값으로 되돌림
    public void RestartStage()
    {
        if (isLoading) return;
        restarting = true;
        LoadScene(SceneManager.GetActiveScene().name);
    }

    public void GoToTitle() => LoadScene(titleSceneName);

    private void LoadScene(string sceneName)
    {
        if (isLoading) return;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"[GameManager] '{sceneName}' 씬이 Build Profiles에 없습니다.", this);
            return;
        }
        StartCoroutine(LoadRoutine(sceneName));
    }

    private IEnumerator LoadRoutine(string sceneName)
    {
        isLoading = true;
        SetState(GameState.Loading);

        UIManager ui = UIManager.Instance;
        if (ui != null) yield return ui.FadeOut(fadeTime);
        yield return SceneManager.LoadSceneAsync(sceneName);
        if (ui != null) yield return ui.FadeIn(fadeTime);

        isLoading = false;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return;

        if (scene.name == titleSceneName)
        {
            CurrentStageIndex = -1;
            Run = null;                            // 타이틀로 오면 판 종료
            restarting = false;
            SetState(GameState.Title);
        }
        else
        {
            CurrentStageIndex = stages.FindIndex(s => s.sceneName == scene.name);

            // 크레딧 씬에 진입하면 세이브 초기화 (이어하기 비활성화)
            if (scene.name == creditSceneName)
            {
                ClearSave();
            }

            if (CurrentStageIndex < 0)
                Debug.LogWarning($"[GameManager] '{scene.name}'이 Stages에 없어 Playing으로 시작합니다.", this);

            // 타이틀을 거치지 않고 바로 플레이한 경우
            if (Run == null)
            {
                Run = CreateRun();
                Debug.Log("[GameManager] 타이틀을 거치지 않아 새 RunState를 만들었습니다.");
            }

            // [추가] 스테이지 점수 기준점: 다시 하기면 되돌리고, 처음 들어온 스테이지면 지금 점수를 기억
            if (restarting) Run.ResetStage();
            else Run.BeginStage();
            restarting = false;

            // 모든 스펠을 쓰는 스테이지 (보스방): 획득 알림 없이 한 번에 해금
            if (CurrentStageIndex >= 0 && stages[CurrentStageIndex].unlockAllSpells && spellDatabase != null)
                Run.UnlockAllSilently(spellDatabase.All);

            SetState(CurrentStageIndex >= 0 ? stages[CurrentStageIndex].startState : GameState.Playing);
        }

        UIManager ui = UIManager.Instance;
        if (!isLoading && ui != null && ui.FadeAlpha > 0f) ui.FadeIn(fadeTime);
    }
}
