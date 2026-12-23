using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

// 타이틀 화면: 팝업이 열리면 타이틀 숨김, 시작·이어하기·종료 버튼
public class TitleMenu : MonoBehaviour
{
    [Header("팝업이 열리면 숨길 대상")]
    [SerializeField] private GameObject titleLogo;
    [SerializeField] private GameObject mainMenu;
    [SerializeField] private GameObject spellResetButton;   // 오른쪽 아래 스펠 초기화 버튼

    [Header("이어하기 버튼 (세이브 없으면 비활성화)")]
    [SerializeField] private Button continueButton;

    private UIManager ui;

    // 팝업 이벤트 구독 및 이어하기 버튼 상태 갱신
    private void Start()
    {
        ui = UIManager.Instance;
        if (ui == null)
        {
            Debug.LogError("[TitleMenu] Managers 프리팹이 없습니다.", this);
            return;
        }
        ui.PanelOpened += OnPanelOpened;
        ui.PanelClosed += OnPanelClosed;

        UpdateContinueButton();
    }

    // 구독 해제 (UIManager는 씬이 바뀌어도 남음)
    private void OnDestroy()
    {
        if (ui == null) return;
        ui.PanelOpened -= OnPanelOpened;
        ui.PanelClosed -= OnPanelClosed;
    }

    // 이어할 기록(깬 스테이지 또는 모은 스펠)이 있으면 CONTINUE 활성화 (스펠 초기화 버튼도 호출)
    public void UpdateContinueButton()
    {
        if (continueButton == null || GameManager.Instance == null) return;

        // 회색으로 비활성화 (클릭 불가)
        continueButton.interactable = GameManager.Instance.HasSave;

        // 아예 안 보이게 하고 싶다면 위 줄 대신 아래 줄 사용
        // continueButton.gameObject.SetActive(GameManager.Instance.HasSave);
    }

    // START 버튼 (새 게임)
    public void OnClickStart()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.StartNewGame();
    }

    // CONTINUE 버튼 (이어하기)
    public void OnClickContinue()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.ContinueGame();
    }

    // QUIT 버튼
    public void OnClickQuit()
    {
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnPanelOpened(PanelType type) => SetTitleVisible(false);
    private void OnPanelClosed() => SetTitleVisible(true);

    // 타이틀 로고·메뉴 표시/숨김
    private void SetTitleVisible(bool visible)
    {
        if (titleLogo != null) titleLogo.SetActive(visible);
        if (mainMenu != null) mainMenu.SetActive(visible);
        if (spellResetButton != null) spellResetButton.SetActive(visible);
    }
}
