/// <summary>
/// 게임 상태 관리
/// 상태에 따라 시간 정지 및 팝업 허용 여부 결정
/// 씬 흐름 관리
/// 씬 바뀌어도 유지
/// </summary>

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 게임 상태
public enum GameState { Title, Cutscene, Playing, Paused, Loading, GameOver, Ending }

// 씬별 시작 상태
[Serializable]
public class StageInfo
{
    public string sceneName;
    public GameState startState = GameState.Playing;
}

// 게임 흐름 관리 (씬이 바뀌어도 유지)
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("씬 흐름")]
    [SerializeField] private string titleSceneName = "0_intro";
    [SerializeField] private List<StageInfo> stages = new List<StageInfo>(); // 타이틀 다음 씬부터 순서대로

    [Header("페이드")]
    [SerializeField] private float fadeTime = 0.4f;

    public GameState State { get; private set; } = GameState.Title;
    public bool IsPlaying => State == GameState.Playing;
    public int CurrentStageIndex { get; private set; } = -1;

    public event Action<GameState> StateChanged;

    private bool isLoading;

    // ===== 초기화 =====
    private void Awake()
    {
        // 중복 방지 + 씬 전환 시 유지
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        if (Instance != this) return;

        // 팝업 열림/닫힘 → 일시정지/재개
        UIManager ui = UIManager.Instance;
        if (ui == null)
        {
            Debug.LogError("[GameManager] UIManager가 없습니다.", this);
            return;
        }
        ui.PanelOpened += OnPanelOpened;
        ui.PanelClosed += OnPanelClosed;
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
        Instance = null;
    }

    // ===== 상태 변경 =====
    public void SetState(GameState next)
    {
        State = next;

        // 일시정지·게임 오버만 시간 정지
        Time.timeScale = (next == GameState.Paused || next == GameState.GameOver) ? 0f : 1f;

        // 타이틀·플레이·일시정지에서만 팝업 허용
        if (UIManager.Instance != null)
        {
            UIManager.Instance.IsLocked =
                !(next == GameState.Title || next == GameState.Playing || next == GameState.Paused);
        }

        StateChanged?.Invoke(next);
    }

    // 컷신 시작/끝
    public void SetCutscene(bool on)
    {
        if (on && State == GameState.Playing) SetState(GameState.Cutscene);
        else if (!on && State == GameState.Cutscene) SetState(GameState.Playing);
    }

    // 게임 오버 (체력 0일 때 호출)
    public void TriggerGameOver()
    {
        if (State != GameState.Playing) return;

        SetState(GameState.GameOver);
        if (UIManager.Instance != null) UIManager.Instance.Open(PanelType.GameOver, force: true);
    }

    // 다른 스크립트가 직접 씬을 불러올 때 호출
    public void BeginLoading()
    {
        SetState(GameState.Loading);
    }

    // 팝업 열림 → 일시정지
    private void OnPanelOpened(PanelType type)
    {
        if (State == GameState.Playing) SetState(GameState.Paused);
    }

    // 팝업 닫힘 → 재개
    private void OnPanelClosed()
    {
        if (State == GameState.Paused) SetState(GameState.Playing);
    }

    // ===== 씬 이동 =====
    public void StartNewGame()
    {
        if (stages.Count > 0) LoadScene(stages[0].sceneName);
    }

    // 다음 씬 (마지막 다음은 타이틀)
    public void LoadNextStage()
    {
        int next = CurrentStageIndex + 1;
        if (next < stages.Count) LoadScene(stages[next].sceneName);
        else GoToTitle();
    }

    public void RestartStage()
    {
        LoadScene(SceneManager.GetActiveScene().name);
    }

    public void GoToTitle()
    {
        LoadScene(titleSceneName);
    }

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

    // 어둡게 → 씬 전환 → 밝게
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

    // 씬이 열리면 Stages 목록으로 상태 결정
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return;

        if (scene.name == titleSceneName)
        {
            CurrentStageIndex = -1;
            SetState(GameState.Title);
        }
        else
        {
            CurrentStageIndex = stages.FindIndex(s => s.sceneName == scene.name);
            if (CurrentStageIndex < 0)
                Debug.LogWarning($"[GameManager] '{scene.name}'이 Stages에 없어 Playing으로 시작합니다.", this);

            SetState(CurrentStageIndex >= 0 ? stages[CurrentStageIndex].startState : GameState.Playing);
        }

        // 화면이 어두운 채로 넘어왔으면 밝게
        UIManager ui = UIManager.Instance;
        if (!isLoading && ui != null && ui.FadeAlpha > 0f) ui.FadeIn(fadeTime);
    }
}