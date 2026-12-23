using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 타이틀 오른쪽 아래의 동그란 스펠 초기화 버튼
// - 마우스를 올리면 옆에 설명이 뜨고, 실수로 누르지 않게 두 번 눌러야 초기화
// - 시간 안에 다시 안 누르면 취소
[RequireComponent(typeof(Button))]
public class SpellResetButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private GameObject hint;                      // 버튼 옆 말풍선 (평소에는 꺼짐)
    [SerializeField] private TMP_Text hintText;
    [SerializeField] private string idleText = "Reset Spells";
    [SerializeField] private string confirmText = "Click again to reset";
    [SerializeField] private string doneText = "Spells reset!";
    [SerializeField] private float waitSeconds = 3f;

    private bool hovering;
    private bool waitingConfirm;
    private float backTime = -1f;   // 이 시각이 되면 원래 상태로 (-1 = 원래 상태)

    private void Awake() => GetComponent<Button>().onClick.AddListener(OnClick);

    // 팝업 때문에 꺼졌다 켜져도 처음 상태로
    private void OnEnable()
    {
        hovering = false;
        BackToIdle();
    }

    private void Update()
    {
        if (backTime >= 0f && Time.unscaledTime >= backTime) BackToIdle();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovering = true;
        if (backTime < 0f) BackToIdle();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovering = false;
        if (backTime < 0f) BackToIdle();
    }

    private void OnClick()
    {
        if (!waitingConfirm)
        {
            waitingConfirm = true;
            ShowForAWhile(confirmText);
            return;
        }

        waitingConfirm = false;
        if (GameManager.Instance != null) GameManager.Instance.ResetSpells();

        TitleMenu menu = GetComponentInParent<TitleMenu>();
        if (menu != null) menu.UpdateContinueButton();   // 깬 스테이지 기록도 없으면 CONTINUE가 꺼짐

        ShowForAWhile(doneText);
    }

    private void ShowForAWhile(string text)
    {
        if (hintText != null) hintText.text = text;
        if (hint != null) hint.SetActive(true);
        backTime = Time.unscaledTime + waitSeconds;
    }

    private void BackToIdle()
    {
        waitingConfirm = false;
        backTime = -1f;
        if (hintText != null) hintText.text = idleText;
        if (hint != null) hint.SetActive(hovering);
    }
}
