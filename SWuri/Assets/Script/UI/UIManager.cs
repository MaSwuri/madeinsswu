using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 팝업 종류
public enum PanelType { SkillBook, Setting, GameOver }

// 팝업·커서·페이드 관리 (씬이 바뀌어도 유지)
public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Header("팝업")]
    [SerializeField] private PopupPanel skillBookPanel;
    [SerializeField] private PopupPanel settingPanel;
    [SerializeField] private PopupPanel gameOverPanel;

    [Header("페이드 (비워 두면 자동 생성)")]
    [SerializeField] private Image fadeImage;

    public event Action<PanelType> PanelOpened;
    public event Action PanelClosed;

    public bool IsLocked { get; set; }   // GameManager가 설정
    public bool IsAnyOpen => current != null;
    public bool IsFading { get; private set; }
    public float FadeAlpha => fadeImage.color.a;

    private PopupPanel current;
    private CursorLockMode savedLockState;
    private bool savedCursorVisible;
    private Coroutine fadeRoutine;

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

        RegisterPanel(skillBookPanel, "Skill Book Panel");
        RegisterPanel(settingPanel, "Setting Panel");
        RegisterPanel(gameOverPanel, "Game Over Panel");

        if (fadeImage == null) fadeImage = CreateFadeImage();
        SetFadeAlpha(0f);
        fadeImage.raycastTarget = false;

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // 패널 닫힘 알림 연결 + 숨김
    private void RegisterPanel(PopupPanel panel, string label)
    {
        if (panel == null)
        {
            Debug.LogError($"[UIManager] {label} 칸을 채워 주세요.", this);
            return;
        }
        panel.Closed += HandleClosed;
        panel.Hide();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    // ESC: 열려 있으면 닫기, 없으면 설정 열기
    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape)) return;

        if (IsAnyOpen)
        {
            if (current.CloseByEscape) Close();
        }
        else
        {
            Open(PanelType.Setting);
        }
    }

    // ===== 팝업 =====
    // force: 잠금 중에도 열기 (게임 오버)
    public void Open(PanelType type, bool force = false)
    {
        if (!force && (IsLocked || IsFading)) return;

        PopupPanel target = GetPanel(type);
        if (target == null || current == target) return;

        if (current != null) current.Hide();   // 다른 팝업과 교체
        else SaveAndShowCursor();               // 처음 열 때만 커서 상태 저장

        current = target;
        current.Open();
        PanelOpened?.Invoke(type);
    }

    public void Toggle(PanelType type)
    {
        if (current != null && current == GetPanel(type)) Close();
        else Open(type);
    }

    public void Close()
    {
        if (current != null) current.Close();
    }

    // 팝업이 닫혔을 때 (X, ESC, Close 공통)
    private void HandleClosed()
    {
        current = null;
        RestoreCursor();
        PanelClosed?.Invoke();
    }

    private PopupPanel GetPanel(PanelType type)
    {
        switch (type)
        {
            case PanelType.SkillBook: return skillBookPanel;
            case PanelType.Setting:   return settingPanel;
            case PanelType.GameOver:  return gameOverPanel;
            default:                  return null;
        }
    }

    // ===== 커서 =====
    private void SaveAndShowCursor()
    {
        savedLockState = Cursor.lockState;
        savedCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void RestoreCursor()
    {
        Cursor.lockState = savedLockState;
        Cursor.visible = savedCursorVisible;
    }

    // 씬이 바뀌면 열린 팝업 숨김
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return;

        if (current != null)
        {
            current.Hide();
            current = null;
        }
    }

    // ===== 페이드 =====
    public Coroutine FadeOut(float duration) => StartFade(1f, duration);
    public Coroutine FadeIn(float duration) => StartFade(0f, duration);

    private Coroutine StartFade(float target, float duration)
    {
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeRoutine(target, duration));
        return fadeRoutine;
    }

    private IEnumerator FadeRoutine(float target, float duration)
    {
        IsFading = true;
        fadeImage.raycastTarget = true;   // 페이드 중 클릭 차단

        float from = fadeImage.color.a;
        if (duration > 0f)
        {
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / duration;   // 일시정지 중에도 동작
                SetFadeAlpha(Mathf.Lerp(from, target, t));
                yield return null;
            }
        }
        SetFadeAlpha(target);

        fadeImage.raycastTarget = target > 0f;
        IsFading = false;
        fadeRoutine = null;
    }

    private void SetFadeAlpha(float a)
    {
        Color c = fadeImage.color;
        c.a = a;
        fadeImage.color = c;
    }

    // 화면 전체를 덮는 검은 Image 생성
    private Image CreateFadeImage()
    {
        var canvasGO = new GameObject("FadeCanvas");
        canvasGO.transform.SetParent(transform, false);

        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;   // 모든 UI보다 앞
        canvasGO.AddComponent<GraphicRaycaster>();

        var imageGO = new GameObject("FadeImage");
        imageGO.transform.SetParent(canvasGO.transform, false);
        var image = imageGO.AddComponent<Image>();
        image.color = Color.black;

        RectTransform rt = image.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        return image;
    }
}