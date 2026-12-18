using System;
using UnityEngine;

// 팝업 패널 공용 부품 (X 버튼 → Close 연결)
public class PopupPanel : MonoBehaviour
{
    [SerializeField] private bool closeByEscape = true;   // 게임 오버 창은 끄기

    public event Action Closed;

    public bool IsOpen => gameObject.activeSelf;
    public bool CloseByEscape => closeByEscape;

    // 열기
    public void Open()
    {
        gameObject.SetActive(true);
    }

    // 닫기 + 알림 (X 버튼용)
    public void Close()
    {
        if (!IsOpen) return;
        gameObject.SetActive(false);
        Closed?.Invoke();
    }

    // 알림 없이 숨김 (UIManager 내부용)
    public void Hide()
    {
        gameObject.SetActive(false);
    }
}