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
}

// 게임 상태 + 씬 흐름 + 한 판 데이터(RunState) + 커서 잠금 관리
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("씬 흐름")]
    [SerializeField] private string titleSceneName = "0_intro";
    [SerializeField] private List<StageInfo> stages = new List<StageInfo>();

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
        GameEvents.StageCleared += OnStageCleared;
        GameEvents.EnemyKilled += OnEnemyKilled;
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
        GameEvents.StageCleared -= OnStageCleared;
        GameEvents.EnemyKilled -= OnEnemyKilled;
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

    // 게임 오버 (PlayerDied 이벤트로 호출됨)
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
        Run?.AddKill();   // 몬스터별 점수는 다음 단계에서 추가
    }

    // ===== 씬 이동 =====
    public void StartNewGame()
    {
        Run = new RunState();                      // 새 판 시작
        if (stages.Count > 0) LoadScene(stages[0].sceneName);
    }

    public void LoadNextStage()
    {
        int next = CurrentStageIndex + 1;
        if (next < stages.Count) LoadScene(stages[next].sceneName);
        else GoToTitle();
    }

    // 다시 하기: Run은 그대로 유지
    public void RestartStage() => LoadScene(SceneManager.GetActiveScene().name);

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
            SetState(GameState.Title);
        }
        else
        {
            CurrentStageIndex = stages.FindIndex(s => s.sceneName == scene.name);
            if (CurrentStageIndex < 0)
                Debug.LogWarning($"[GameManager] '{scene.name}'이 Stages에 없어 Playing으로 시작합니다.", this);

            // 타이틀을 거치지 않고 바로 Play한 경우
            if (Run == null)
            {
                Run = new RunState();
                Debug.Log("[GameManager] 타이틀을 거치지 않아 새 RunState를 만들었습니다.");
            }

            SetState(CurrentStageIndex >= 0 ? stages[CurrentStageIndex].startState : GameState.Playing);
        }

        UIManager ui = UIManager.Instance;
        if (!isLoading && ui != null && ui.FadeAlpha > 0f) ui.FadeIn(fadeTime);
    }
}