using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// 타이틀 화면: 팝업이 열리면 타이틀 숨김, 시작·이어하기·종료 버튼
public class TitleMenu : MonoBehaviour
{
    [Header("팝업이 열리면 숨길 대상")]
    [SerializeField] private GameObject titleLogo;
    [SerializeField] private GameObject mainMenu;

    private UIManager ui;

    // 팝업 이벤트 구독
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
    }

    // 구독 해제 (UIManager는 씬이 바뀌어도 남음)
    private void OnDestroy()
    {
        if (ui == null) return;
        ui.PanelOpened -= OnPanelOpened;
        ui.PanelClosed -= OnPanelClosed;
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
    }
}
