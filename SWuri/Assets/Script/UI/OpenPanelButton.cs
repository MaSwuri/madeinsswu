using UnityEngine;
using UnityEngine.UI;

// 버튼 클릭 → 팝업 열기
[RequireComponent(typeof(Button))]
public class OpenPanelButton : MonoBehaviour
{
    [SerializeField] private PanelType panel;
    [SerializeField] private bool toggle = false;   // 다시 누르면 닫기

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(OnClick);
    }

    private void OnClick()
    {
        UIManager ui = UIManager.Instance;
        if (ui == null)
        {
            Debug.LogError("[OpenPanelButton] UIManager가 없습니다.", this);
            return;
        }

        if (toggle) ui.Toggle(panel);
        else ui.Open(panel);
    }
}