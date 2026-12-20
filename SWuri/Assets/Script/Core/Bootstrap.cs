// 매니저 자동 생성
// 게임 시작 시 Resources/Managers를 1번 생성. 씬 바뀌어도 유지. 이미 있을 시 만들지 않음.
using UnityEngine;

public static class Bootstrap
{
    private const string PrefabPath = "Managers";   // Assets/Resources/Managers.prefab

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateManagers()
    {
        if (Managers.Instance != null) return;

        GameObject prefab = Resources.Load<GameObject>(PrefabPath);
        if (prefab == null)
        {
            Debug.LogError("[Bootstrap] Assets/Resources/Managers.prefab 을 찾을 수 없습니다.");
            return;
        }

        GameObject go = Object.Instantiate(prefab);
        go.name = prefab.name;   // "(Clone)" 없이 보이게
    }
}