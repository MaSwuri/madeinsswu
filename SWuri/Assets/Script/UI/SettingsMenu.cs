using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 설정창: 음량 / BGM / SFX(환경음) / 마이크 / 해상도 / 전체화면 (SettingPanel에 붙이기)
public class SettingsMenu : MonoBehaviour
{
    [Header("UI 연결")]
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private Slider bgmSlider;
    [SerializeField] private Slider sfxSlider;
    [SerializeField] private TMP_Dropdown micDropdown;
    [SerializeField] private TMP_Dropdown resolutionDropdown;
    [SerializeField] private Toggle fullscreenToggle;

    // 저장 키
    private const string VolumeKey = "MasterVolume";
    private const string BgmVolumeKey = "Audio.BgmVolume";           // BGMManager 저장 키와 동일
    private const string AmbienceVolumeKey = "Audio.AmbienceVolume"; // BGMManager 저장 키와 동일
    private const string MicKey = "MicDevice";

    // 선택된 마이크 이름 ("" = 기본 마이크)
    public static string SelectedMicDevice => PlayerPrefs.GetString(MicKey, "");

    // 외부 스크립트(스킬 효과음 등)에서 현재 SFX 볼륨을 읽어갈 수 있는 프로퍼티
    public static float SfxVolume => PlayerPrefs.GetFloat(AmbienceVolumeKey, 0.35f);

    // 해상도 후보 (16:9, 모니터보다 큰 것은 제외)
    private static readonly Vector2Int[] ResolutionCandidates =
    {
        new Vector2Int(3840, 2160),
        new Vector2Int(2560, 1440),
        new Vector2Int(1920, 1080),
        new Vector2Int(1600, 900),
        new Vector2Int(1366, 768),
        new Vector2Int(1280, 720),
    };

    private readonly List<Vector2Int> resolutions = new List<Vector2Int>();
    private string[] micDevices = new string[0];

    // 게임 시작 시 저장된 전체 음량 적용
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ApplySavedVolume()
    {
        AudioListener.volume = PlayerPrefs.GetFloat(VolumeKey, 1f);
    }

    private void OnEnable()
    {
        SyncVolumeUI();
    }

    private void Start()
    {
        SetupVolume();
        SetupBgmVolume();
        SetupSfxVolume();
        SetupMic();
        SetupResolution();
        SetupFullscreen();
    }

    // 패널을 다시 열 때 슬라이더 값 동기화
    private void SyncVolumeUI()
    {
        if (volumeSlider != null)
        {
            volumeSlider.minValue = 0f;
            volumeSlider.maxValue = 1f;
            volumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat(VolumeKey, 1f));
        }

        if (bgmSlider != null)
        {
            bgmSlider.minValue = 0f;
            bgmSlider.maxValue = 1f;
            float savedBgm = BGMManager.Instance != null
                ? BGMManager.Instance.BgmVolume
                : PlayerPrefs.GetFloat(BgmVolumeKey, 0.5f);
            bgmSlider.SetValueWithoutNotify(savedBgm);
        }

        if (sfxSlider != null)
        {
            sfxSlider.minValue = 0f;
            sfxSlider.maxValue = 1f;
            float savedSfx = BGMManager.Instance != null
                ? BGMManager.Instance.AmbienceVolume
                : PlayerPrefs.GetFloat(AmbienceVolumeKey, 0.35f);
            sfxSlider.SetValueWithoutNotify(savedSfx);
        }
    }

    // ===== 전체 음량 =====
    private void SetupVolume()
    {
        if (volumeSlider == null) return;

        volumeSlider.minValue = 0f;
        volumeSlider.maxValue = 1f;
        volumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat(VolumeKey, 1f));
        volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
    }

    private void OnVolumeChanged(float value)
    {
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(VolumeKey, value);
        PlayerPrefs.Save();
    }

    // ===== BGM 음량 =====
    private void SetupBgmVolume()
    {
        if (bgmSlider == null) return;

        bgmSlider.minValue = 0f;
        bgmSlider.maxValue = 1f;
        float savedBgm = BGMManager.Instance != null
            ? BGMManager.Instance.BgmVolume
            : PlayerPrefs.GetFloat(BgmVolumeKey, 0.5f);
        bgmSlider.SetValueWithoutNotify(savedBgm);
        bgmSlider.onValueChanged.AddListener(OnBgmVolumeChanged);
    }

    private void OnBgmVolumeChanged(float value)
    {
        if (BGMManager.Instance != null)
        {
            BGMManager.Instance.SetBgmVolume(value);
            PlayerPrefs.Save();
        }
        else
        {
            PlayerPrefs.SetFloat(BgmVolumeKey, value);
            PlayerPrefs.Save();
            Debug.LogWarning("[SettingsMenu] BGMManager.Instance가 없습니다. 0_intro 씬부터 Play했는지 확인하세요.");
        }
    }

    // ===== SFX / 환경음 음량 =====
    private void SetupSfxVolume()
    {
        if (sfxSlider == null) return;

        sfxSlider.minValue = 0f;
        sfxSlider.maxValue = 1f;
        float savedSfx = BGMManager.Instance != null
            ? BGMManager.Instance.AmbienceVolume
            : PlayerPrefs.GetFloat(AmbienceVolumeKey, 0.35f);
        sfxSlider.SetValueWithoutNotify(savedSfx);
        sfxSlider.onValueChanged.AddListener(OnSfxVolumeChanged);
    }

    private void OnSfxVolumeChanged(float value)
    {
        if (BGMManager.Instance != null)
        {
            BGMManager.Instance.SetAmbienceVolume(value);
            PlayerPrefs.Save();
        }
        else
        {
            PlayerPrefs.SetFloat(AmbienceVolumeKey, value);
            PlayerPrefs.Save();
            Debug.LogWarning("[SettingsMenu] BGMManager.Instance가 없습니다. 0_intro 씬부터 Play했는지 확인하세요.");
        }
    }

    // ===== 마이크 =====
    private void SetupMic()
    {
        if (micDropdown == null) return;

        micDevices = Microphone.devices;
        micDropdown.ClearOptions();

        // 마이크 없음
        if (micDevices.Length == 0)
        {
            micDropdown.AddOptions(new List<string> { "No Microphone" });
            micDropdown.interactable = false;
            return;
        }

        micDropdown.AddOptions(new List<string>(micDevices));

        // 저장된 마이크가 있으면 선택, 없으면 첫 번째
        int index = System.Array.IndexOf(micDevices, PlayerPrefs.GetString(MicKey, ""));
        if (index < 0) index = 0;

        micDropdown.SetValueWithoutNotify(index);
        micDropdown.RefreshShownValue();
        SaveMic(index);

        micDropdown.onValueChanged.AddListener(SaveMic);
    }

    private void SaveMic(int index)
    {
        PlayerPrefs.SetString(MicKey, micDevices[index]);
        PlayerPrefs.Save();
    }

    // ===== 해상도 =====
    private void SetupResolution()
    {
        if (resolutionDropdown == null) return;

        int maxW = Display.main.systemWidth;
        int maxH = Display.main.systemHeight;

        // 모니터에 맞는 해상도만 목록에 추가
        resolutions.Clear();
        foreach (Vector2Int r in ResolutionCandidates)
        {
            if (r.x <= maxW && r.y <= maxH) resolutions.Add(r);
        }
        if (resolutions.Count == 0) resolutions.Add(new Vector2Int(Screen.width, Screen.height));

        var options = new List<string>();
        foreach (Vector2Int r in resolutions) options.Add($"{r.x} x {r.y}");

        resolutionDropdown.ClearOptions();
        resolutionDropdown.AddOptions(options);

        // 현재 해상도와 같거나 그보다 작은 것 중 가장 큰 항목 선택
        int current = resolutions.Count - 1;
        for (int i = 0; i < resolutions.Count; i++)
        {
            if (resolutions[i].x <= Screen.width && resolutions[i].y <= Screen.height) { current = i; break; }
        }
        resolutionDropdown.SetValueWithoutNotify(current);
        resolutionDropdown.RefreshShownValue();

        resolutionDropdown.onValueChanged.AddListener(OnResolutionChanged);
    }

    private void OnResolutionChanged(int index)
    {
        Vector2Int r = resolutions[index];
        Screen.SetResolution(r.x, r.y, Screen.fullScreenMode);
    }

    // ===== 전체화면 =====
    private void SetupFullscreen()
    {
        if (fullscreenToggle == null) return;

        fullscreenToggle.SetIsOnWithoutNotify(Screen.fullScreen);
        fullscreenToggle.onValueChanged.AddListener(OnFullscreenChanged);
    }

    private void OnFullscreenChanged(bool isOn)
    {
        FullScreenMode mode = isOn ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;

        if (resolutions.Count > 0 && resolutionDropdown != null)
        {
            Vector2Int r = resolutions[resolutionDropdown.value];
            Screen.SetResolution(r.x, r.y, mode);
        }
        else
        {
            Screen.fullScreenMode = mode;
        }
    }
}
