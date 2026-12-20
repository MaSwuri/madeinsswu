using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// [변경] 크레딧이 끝나면 GameManager를 통해 타이틀로 이동 (직접 LoadScene 하지 않음)
// - 페이드 아웃 → 0_intro → 페이드 인, 한 판 데이터(RunState) 정리까지 GameManager가 처리
public class CreditsScroller : MonoBehaviour
{
    [Header("대상 연결")]
    [SerializeField] private RectTransform viewportRect; // 검정 배경 패널 (비워두면 자기 자신)
    [SerializeField] private RectTransform contentRect;  // 올라갈 텍스트 (또는 로고+텍스트 묶음)

    [Header("속도 및 여백")]
    [Min(1f)][SerializeField] private float scrollSpeed = 80f;      // 기본 속도
    [Min(1f)][SerializeField] private float fastMultiplier = 3.5f;  // 스페이스/클릭 꾹 누르면 배속
    [SerializeField] private float startOffset = 60f;                // 시작 시 화면 아래 대기 여유
    [SerializeField] private float endOffset = 80f;                  // 끝날 때 화면 위 여유

    [Header("조작 및 종료 동작")]
    [SerializeField] private bool allowFastForward = true;
    [SerializeField] private bool allowSkipWithEsc = true;
    // [변경] nextSceneName(씬 이름 직접 입력) 대신: 끝나면 타이틀로 갈지 여부
    [SerializeField] private bool goToTitleOnFinish = true;          // 켜면 끝날 때 GameManager.GoToTitle()
    [SerializeField] private bool deactivateOnFinish = true;         // 패널 방식일 때 끝나면 자기 끄기 (타이틀로 가지 않을 때만)
    [SerializeField] private UnityEvent onFinished;

    [Header("BGM (선택)")]
    [SerializeField] private string creditsBgmKey;                   // BGMManager 등록 키 (비워두면 기존 곡 유지)

    private float baseX;
    private float startY;
    private float endY;
    private bool isReady;
    private bool isFinished;
    private Coroutine initCoroutine;

    private void Awake()
    {
        if (viewportRect == null)
            viewportRect = transform as RectTransform;
    }

    private void OnEnable()
    {
        isReady = false;
        isFinished = false;

        if (!string.IsNullOrWhiteSpace(creditsBgmKey) && BGMManager.Instance != null)
            BGMManager.Instance.PlayBGM(creditsBgmKey);

        if (contentRect == null || viewportRect == null)
        {
            Debug.LogWarning("[CreditsScroller] viewportRect 또는 contentRect를 연결해 주세요.");
            return;
        }

        baseX = contentRect.anchoredPosition.x;

        // 첫 프레임 깜빡임 방지용으로 미리 아래로 내려둠
        contentRect.anchorMin = new Vector2(0.5f, 0f);
        contentRect.anchorMax = new Vector2(0.5f, 0f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.anchoredPosition = new Vector2(baseX, -startOffset);

        if (initCoroutine != null) StopCoroutine(initCoroutine);
        initCoroutine = StartCoroutine(InitializeRoutine());
    }

    private void OnDisable()
    {
        if (initCoroutine != null)
        {
            StopCoroutine(initCoroutine);
            initCoroutine = null;
        }
    }

    private IEnumerator InitializeRoutine()
    {
        // ContentSizeFitter가 텍스트 높이를 확정할 때까지 1프레임 대기
        yield return null;
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);

        startY = -startOffset;
        endY = viewportRect.rect.height + contentRect.rect.height + endOffset;
        contentRect.anchoredPosition = new Vector2(baseX, startY);
        isReady = true;
        initCoroutine = null;
    }

    private void Update()
    {
        if (!isReady || isFinished || contentRect == null) return;

        if (allowSkipWithEsc && IsSkipPressed())
        {
            FinishCredits();
            return;
        }

        float speed = scrollSpeed;
        if (allowFastForward && IsFastForwardHeld())
            speed *= fastMultiplier;

        Vector2 pos = contentRect.anchoredPosition;
        pos.y += speed * Time.unscaledDeltaTime;
        contentRect.anchoredPosition = pos;

        if (pos.y >= endY)
            FinishCredits();
    }

    /// <summary>닫기/Skip 버튼 OnClick에서도 호출 가능</summary>
    public void FinishCredits()
    {
        if (isFinished) return;
        isFinished = true;

        onFinished?.Invoke();

        // [변경] 씬 이동은 GameManager만: 페이드 + 타이틀 상태 전환 + RunState 정리
        if (goToTitleOnFinish && GameManager.Instance != null)
        {
            GameManager.Instance.GoToTitle();
            return;
        }

        if (deactivateOnFinish)
            gameObject.SetActive(false);
    }

    private bool IsFastForwardHeld()
    {
#if ENABLE_INPUT_SYSTEM
        bool keyHeld = Keyboard.current != null &&
                       (Keyboard.current.spaceKey.isPressed || Keyboard.current.enterKey.isPressed);
        bool mouseHeld = Mouse.current != null && Mouse.current.leftButton.isPressed;
        return keyHeld || mouseHeld;
#else
        return Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.Return) || Input.GetMouseButton(0);
#endif
    }

    private bool IsSkipPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }
}