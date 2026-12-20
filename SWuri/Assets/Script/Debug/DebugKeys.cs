using UnityEngine;

// 임시 테스트용: F1 = 스테이지 클리어, F2 = 플레이어 사망
public class DebugKeys : MonoBehaviour
{
#if UNITY_EDITOR
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F1)) GameEvents.RaiseStageCleared();
        if (Input.GetKeyDown(KeyCode.F2)) GameEvents.RaisePlayerDied();
        if (Input.GetKeyDown(KeyCode.F3))
        {
            foreach (Monster m in FindObjectsByType<Monster>(FindObjectsSortMode.None))
                if (!m.IsDead) { m.TakeDamage(9999f); break; }
        }
        // F4: 조준 중인 몬스터 처치 (조준 판정 테스트용)
        if (Input.GetKeyDown(KeyCode.F4) && AimTargeter.Instance != null && AimTargeter.Instance.Current != null)
            AimTargeter.Instance.Current.TakeDamage(9999f);
    }
#endif
}