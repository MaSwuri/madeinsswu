using UnityEngine;

// 임시 테스트용: F1 = 스테이지 클리어, F2 = 플레이어 사망
public class DebugKeys : MonoBehaviour
{
#if UNITY_EDITOR
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F1)) GameEvents.RaiseStageCleared();
        if (Input.GetKeyDown(KeyCode.F2)) GameEvents.RaisePlayerDied();
    }
#endif
}