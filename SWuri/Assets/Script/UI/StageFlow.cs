using UnityEngine;

// 씬 안에서 GameManager 기능 호출용 (타임라인 Signal, 트리거, 버튼에 연결)
public class StageFlow : MonoBehaviour
{
    // 다음 씬 (컷신 끝, 클리어, 보스 처치)
    public void GoToNextStage()
    {
        if (GameManager.Instance != null) GameManager.Instance.LoadNextStage();
    }

    // 현재 씬 재시작
    public void RestartStage()
    {
        if (GameManager.Instance != null) GameManager.Instance.RestartStage();
    }

    // 타이틀로 (크레딧 끝)
    public void GoToTitle()
    {
        if (GameManager.Instance != null) GameManager.Instance.GoToTitle();
    }

    // 플레이 씬 중간 연출 시작/끝
    public void StartCutscene()
    {
        if (GameManager.Instance != null) GameManager.Instance.SetCutscene(true);
    }

    public void EndCutscene()
    {
        if (GameManager.Instance != null) GameManager.Instance.SetCutscene(false);
    }
}