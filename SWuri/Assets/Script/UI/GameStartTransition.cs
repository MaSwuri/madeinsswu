using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 타이틀 → 다음 씬 전환
/// START 클릭 → 화면이 어두워짐 → (어두운 동안) 타이틀 UI 숨김 → 다시 밝아짐
///            → 카메라가 플레이어 시점으로 이동 → 다음 씬으로 전환
///
/// - Main Camera는 씬에 '타이틀 구도'로 배치해 둔다 (편집 화면 = 실제 타이틀 화면)
/// - 화면을 덮는 검은 막은 Fade Image 칸이 비어 있으면 스크립트가 자동으로 만든다
/// - 다음 씬은 카메라가 움직이는 동안 미리 불러 두어 끊김을 줄인다
///
/// 빈 GameObject(GameManager)에 붙이고, START 버튼 OnClick()에 StartGame()을 연결하세요.
/// ※ 다음 씬은 File > Build Profiles의 씬 목록(Scene List)에 등록되어 있어야 합니다.
/// </summary>
public class GameStartTransition : MonoBehaviour
{
    [Header("카메라")]
    [Tooltip("타이틀 구도로 배치해 둔 Main Camera (Player 밖, Hierarchy 최상위)")]
    [SerializeField] private Transform mainCamera;
    [Tooltip("카메라가 도착할 플레이어 시점: Player > CameraPivot 아래의 빈 오브젝트")]
    [SerializeField] private Transform playerCameraPoint;

    [Header("플레이어")]
    [Tooltip("타이틀 화면에서는 마우스 시점 조작을 꺼 둠 (Player의 CameraLook)")]
    [SerializeField] private CameraLook cameraLook;

    [Header("UI")]
    [SerializeField] private GameObject titleCanvas;   // 타이틀 메뉴 Canvas
    [SerializeField] private GameObject gameplayUI;    // 사용 안 함 (비워 둠)

    [Header("페이드 (어두워졌다 밝아지기)")]
    [Tooltip("화면 전체를 덮는 검은 Image. 비워 두면 자동으로 만듦")]
    [SerializeField] private Image fadeImage;
    [SerializeField] private float fadeOutTime = 0.4f;   // 어두워지는 시간 (초)
    [SerializeField] private float blackHoldTime = 0.2f; // 완전히 어두운 채로 있는 시간 (초)
    [SerializeField] private float fadeInTime = 0.5f;    // 다시 밝아지는 시간 (초)
    [Tooltip("다음 씬으로 넘어가기 직전에도 화면을 어둡게 할지")]
    [SerializeField] private bool fadeBeforeSceneChange = false;

    [Header("카메라 이동")]
    [SerializeField] private float moveDuration = 1.5f;  // 카메라 이동 시간 (초)
    [SerializeField] private float holdAfterMove = 0.3f; // 도착 후 잠깐 멈춰 있는 시간 (초)

    [Header("다음 씬")]
    [Tooltip("START 후 넘어갈 씬 이름 (Build Profiles 씬 목록에 있어야 함)")]
    [SerializeField] private string nextSceneName = "0_intro";

    private bool started;

    private void Awake()
    {
        if (mainCamera == null || playerCameraPoint == null || titleCanvas == null)
        {
            Debug.LogError("[GameStartTransition] Main Camera, Player Camera Point, Title Canvas 칸을 채워 주세요.", this);
            enabled = false;
            return;
        }

        // 타이틀 상태: 카메라는 배치해 둔 그대로, 플레이어 조작은 끔
        if (cameraLook != null) cameraLook.enabled = false;
        titleCanvas.SetActive(true);
        if (gameplayUI != null) gameplayUI.SetActive(false);

        // 검은 막 준비 (처음엔 투명하고, 클릭도 막지 않음)
        if (fadeImage == null) fadeImage = CreateFadeImage();
        SetFadeAlpha(0f);
        fadeImage.raycastTarget = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // START 버튼 OnClick()에 연결
    public void StartGame()
    {
        if (started || !enabled) return; // 연타 방지
        started = true;
        fadeImage.raycastTarget = true;  // 전환 중에는 다른 클릭 막기
        StartCoroutine(TransitionRoutine());
    }

    private IEnumerator TransitionRoutine()
    {
        // 다음 씬 미리 불러 두기 (아직 화면은 바뀌지 않음)
        AsyncOperation loading = null;
        if (Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            loading = SceneManager.LoadSceneAsync(nextSceneName);
            loading.allowSceneActivation = false;
        }
        else
        {
            Debug.LogError($"[GameStartTransition] '{nextSceneName}' 씬을 찾을 수 없습니다. " +
                           "씬 이름과 File > Build Profiles의 씬 목록을 확인하세요.", this);
        }

        // 1) 어두워짐 → 어두운 동안 타이틀 UI 숨김 → 다시 밝아짐
        yield return Fade(0f, 1f, fadeOutTime);
        titleCanvas.SetActive(false);
        if (blackHoldTime > 0f) yield return new WaitForSeconds(blackHoldTime);
        yield return Fade(1f, 0f, fadeInTime);

        // 2) 카메라를 플레이어 시점으로 이동
        Vector3 fromPos = mainCamera.position;
        Quaternion fromRot = mainCamera.rotation;
        float t = 0f;

        while (t < 1f)
        {
            t += Time.deltaTime / moveDuration;
            float e = Mathf.SmoothStep(0f, 1f, t); // 처음과 끝을 부드럽게

            mainCamera.SetPositionAndRotation(
                Vector3.Lerp(fromPos, playerCameraPoint.position, e),
                Quaternion.Slerp(fromRot, playerCameraPoint.rotation, e));

            yield return null;
        }
        mainCamera.SetPositionAndRotation(playerCameraPoint.position, playerCameraPoint.rotation);

        if (holdAfterMove > 0f) yield return new WaitForSeconds(holdAfterMove);

        // 3) (선택) 넘어가기 전에 다시 어둡게
        if (fadeBeforeSceneChange) yield return Fade(0f, 1f, fadeOutTime);

        // 4) 다음 씬으로 전환
        if (loading != null) loading.allowSceneActivation = true;
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        if (duration <= 0f) { SetFadeAlpha(to); yield break; }

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / duration;
            SetFadeAlpha(Mathf.Lerp(from, to, t));
            yield return null;
        }
        SetFadeAlpha(to);
    }

    private void SetFadeAlpha(float a)
    {
        Color c = fadeImage.color;
        c.a = a;
        fadeImage.color = c;
    }

    // 화면 전체를 덮는 검은 Image를 맨 앞에 자동 생성
    private Image CreateFadeImage()
    {
        var canvasGO = new GameObject("FadeCanvas");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000; // 다른 UI보다 항상 앞에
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