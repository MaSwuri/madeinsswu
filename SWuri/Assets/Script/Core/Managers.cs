// 중복 방지 + 씬 전환 유지 + 초기화 순서 담당
// 각 매니저의 Init()을 정해진 순서로 호출
using UnityEngine;

[DefaultExecutionOrder(-1000)]
public class Managers : MonoBehaviour
{
    public static Managers Instance { get; private set; }

    [SerializeField] private UIManager ui;
    [SerializeField] private GameManager game;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => Instance = null;

    private void Awake()
    {
        // 씬에 Manager 중복 존재 안 하도록
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (ui == null) ui = GetComponentInChildren<UIManager>(true);
        if (game == null) game = GetComponent<GameManager>();

        // 초기화 순서: 여기 적힌 순서대로만 실행된다
        ui.Init();
        game.Init();
        // 나중에 추가: settings.Init(); save.Init(); sound.Init(); network.Init(); voice.Init();
    }
}
