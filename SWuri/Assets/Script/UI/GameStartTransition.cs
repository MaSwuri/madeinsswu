using UnityEngine;

// 타이틀 START 버튼: 페이드 후 첫 스테이지(1_mob)로 이동
// TitleDirector에 붙이고 START 버튼 On Click → StartGame
public class GameStartTransition : MonoBehaviour
{
    [Header("플레이어")]
    [SerializeField] private CameraLook cameraLook;   // 타이틀에서는 시점 조작 끄기

    private bool started;

    // 타이틀에서는 마우스로 시점이 돌아가지 않게
    private void Awake()
    {
        if (cameraLook != null) cameraLook.enabled = false;
    }

    // START 버튼
    public void StartGame()
    {
        if (started) return;   // 연타 방지
        if (UIManager.Instance != null && UIManager.Instance.IsAnyOpen) return;

        if (GameManager.Instance == null)
        {
            Debug.LogError("[GameStartTransition] Managers 프리팹이 없습니다.", this);
            return;
        }

        started = true;
        GameManager.Instance.StartNewGame();   // 어둡게 → 1_mob → 밝게
    }
}