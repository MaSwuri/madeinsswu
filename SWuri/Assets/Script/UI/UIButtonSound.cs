using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// 씬에 하나만 붙이면, 씬 안의 모든 버튼·탭·토글·드롭다운에 클릭 효과음을 자동으로 달아줌.
// 꺼져 있다가 나중에 켜지는 설정창·팝업 안의 버튼도 1초마다 다시 찾아서 달아줌.
public class UIButtonSound : MonoBehaviour
{
    [Header("효과음")]
    public AudioClip clickSound;   // 버튼·탭 누를 때
    public AudioClip toggleSound;  // 토글(체크박스) 누를 때 (비우면 clickSound 사용)
    public AudioClip hoverSound;   // 마우스를 올렸을 때 (비우면 소리 없음)
    [Range(0f, 1f)] public float volume = 0.7f;
    public bool randomPitch = true; // 같은 소리가 반복돼도 덜 지루하게 음높이를 살짝 바꿈

    [Header("씬이 바뀌어도 유지 (타이틀 씬에 하나만 두고 계속 쓰기)")]
    public bool keepAcrossScenes = false;

    static UIButtonSound instance;
    AudioSource source;
    readonly HashSet<int> hooked = new HashSet<int>(); // 이미 소리를 단 UI (중복 방지)
    float nextScan;

    void Awake()
    {
        if (keepAcrossScenes)
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            DontDestroyOnLoad(gameObject);
        }

        source = GetComponent<AudioSource>();
        if (source == null) source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;          // 2D 소리
        source.ignoreListenerPause = true; // 일시정지 중인 설정창에서도 소리 남

        if (clickSound == null) Debug.LogWarning("[UIButtonSound] Click Sound가 비어 있어요. 소리 파일을 넣어주세요.");
    }

    void Update()
    {
        // 1초마다 새로 생기거나 켜진 UI를 찾아서 소리 달기
        if (Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + 1f;
        HookAll();
    }

    void HookAll()
    {
        Selectable[] all = FindObjectsByType<Selectable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Selectable s in all)
        {
            if (s == null || !hooked.Add(s.GetInstanceID())) continue;

            if (s is Button b)
                b.onClick.AddListener(() => Play(clickSound));
            else if (s is Toggle t)
                t.onValueChanged.AddListener(_ => Play(toggleSound != null ? toggleSound : clickSound));
            else if (s is Dropdown d)
                d.onValueChanged.AddListener(_ => Play(clickSound));
            else if (s is TMPro.TMP_Dropdown td)
                td.onValueChanged.AddListener(_ => Play(clickSound));
            else
                continue; // 슬라이더·스크롤바는 드래그할 때마다 울려서 제외

            if (hoverSound != null) AddHover(s.gameObject);
        }
    }

    void AddHover(GameObject go)
    {
        EventTrigger trigger = go.GetComponent<EventTrigger>();
        if (trigger == null) trigger = go.AddComponent<EventTrigger>();
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        entry.callback.AddListener(_ => Play(hoverSound, 0.5f));
        trigger.triggers.Add(entry);
    }

    // 다른 스크립트에서도 호출 가능 (예: 패널 열 때 소리)
    public void Play(AudioClip clip, float volumeScale = 1f)
    {
        if (clip == null || source == null) return;
        source.pitch = randomPitch ? Random.Range(0.95f, 1.05f) : 1f;
        source.PlayOneShot(clip, volume * volumeScale * SettingsMenu.SfxVolume);   // 설정창 SFX 음량 적용
    }
}
