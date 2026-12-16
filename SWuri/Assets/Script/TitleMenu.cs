using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// 타이틀 화면 버튼 기능: 도감, 설정, 패널 닫기, 종료
/// (시작하기 버튼은 GameStartTransition.StartGame()에 연결)
///
/// 사용법: 빈 GameObject(GameManager)에 붙이고,
/// 각 Button의 OnClick()에 아래 public 함수를 연결하세요.
/// </summary>
public class TitleMenu : MonoBehaviour
{
    [Header("패널 (처음엔 닫힌 상태로 시작)")]
    [SerializeField] private GameObject codexPanel;     // 도감
    [SerializeField] private GameObject settingsPanel;  // 설정

    private void Start()
    {
        CloseAllPanels();
    }

    // ===== 버튼 OnClick에 연결할 함수 =====

    // 도감 버튼
    public void OnClickCodex()
    {
        OpenPanel(codexPanel);
    }

    // 설정 버튼
    public void OnClickSettings()
    {
        OpenPanel(settingsPanel);
    }

    // 각 패널의 닫기(X) 버튼
    public void OnClickClosePanel()
    {
        CloseAllPanels();
    }

    // 종료하기 버튼
    public void OnClickQuit()
    {
#if UNITY_EDITOR
        EditorApplication.isPlaying = false; // 에디터에서는 플레이 모드 종료
#else
        Application.Quit();                  // 빌드에서는 게임 종료
#endif
    }

    // ===== 내부 처리 =====

    // 다른 패널은 닫고 선택한 패널만 열기
    private void OpenPanel(GameObject panel)
    {
        CloseAllPanels();
        if (panel != null) panel.SetActive(true);
    }

    private void CloseAllPanels()
    {
        if (codexPanel != null) codexPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
    }
}