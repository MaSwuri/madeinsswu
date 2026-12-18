using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// 타이틀 화면 버튼 기능: 도감, 설정, 패널 닫기, 종료
/// (시작하기 버튼은 GameStartTransition.StartGame()에 연결)
/// </summary>
public class TitleMenu : MonoBehaviour
{
    [Header("패널 (처음엔 닫힌 상태로 시작)")]
    [SerializeField] private GameObject codexPanel;     // 도감
    [SerializeField] private GameObject settingsPanel;  // 설정

    [Header("패널이 열리면 숨길 대상")]                    // ★
    [SerializeField] private GameObject titleLogo;      // ★
    [SerializeField] private GameObject mainMenu;       // ★

    private void Start()
    {
        HideAllPanels();   // ★ 시작할 때는 패널만 닫고 타이틀은 건드리지 않음
    }

    // ===== 버튼 OnClick에 연결할 함수 =====

    public void OnClickCodex()
    {
        OpenPanel(codexPanel);
    }

    public void OnClickSettings()
    {
        OpenPanel(settingsPanel);
    }

    public void OnClickClosePanel()
    {
        HideAllPanels();
        SetTitleVisible(true);   // ★ 닫으면 타이틀·메뉴 복구
    }

    public void OnClickQuit()
    {
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ===== 내부 처리 =====

    private void OpenPanel(GameObject panel)
    {
        HideAllPanels();
        SetTitleVisible(false);   // ★ 열면 타이틀·메뉴 숨김
        if (panel != null) panel.SetActive(true);
    }

    private void HideAllPanels()
    {
        if (codexPanel != null) codexPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
    }

    // ★ 추가
    private void SetTitleVisible(bool visible)
    {
        if (titleLogo != null) titleLogo.SetActive(visible);
        if (mainMenu != null) mainMenu.SetActive(visible);
    }
}