using UnityEngine;

// 게임 오버 창 버튼 (PopupPanel과 함께 붙이기)
public class GameOverPanel : MonoBehaviour
{
    // 다시 하기 버튼
    public void OnClickRetry()
    {
        if (GameManager.Instance != null) GameManager.Instance.RestartStage();
    }

    // 타이틀로 버튼
    public void OnClickTitle()
    {
        if (GameManager.Instance != null) GameManager.Instance.GoToTitle();
    }
}