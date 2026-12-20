using UnityEngine;

// 단축키로 팝업 열고 닫기 (기본: Tab = 스킬북)
// 플레이 중에는 커서가 잠겨 있어 HUD의 스킬북 버튼을 누를 수 없으므로 키로 엶
// 열면 UIManager → GameManager가 일시정지 + 커서 해제, 닫으면 다시 플레이
// GlobalUI(전역)에 붙임
public class PanelHotkey : MonoBehaviour
{
    [SerializeField] private KeyCode key = KeyCode.Tab;
    [SerializeField] private PanelType panel = PanelType.SkillBook;

    private void Update()
    {
        if (!Input.GetKeyDown(key) || UIManager.Instance == null) return;
        UIManager.Instance.Toggle(panel);   // 열려 있으면 닫고, 닫혀 있으면 엶 (컷신·로딩 중에는 UIManager가 막음)
    }
}