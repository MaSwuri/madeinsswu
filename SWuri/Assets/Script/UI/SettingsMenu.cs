using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 설정창: 음량 / 마이크 / 해상도 / 전체화면 (SettingPanel에 붙이기)
public class SettingsMenu : MonoBehaviour
{
    [Header("UI 연결")]
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private TMP_Dropdown micDropdown;
    [SerializeField] private TMP_Dropdown resolutionDropdown;
    [SerializeField] private Toggle fullscreenToggle;

    // 저장 키
    private const string VolumeKey = "MasterVolume";
    private const string MicKey = "MicDevice";

    // 선택된 마이크 이름 ("" = 기본 마이크)
    public static string SelectedMicDevice => PlayerPrefs.GetString(MicKey, "");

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

    // 게임 시작 시 저장된 음량 적용
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ApplySavedVolume()
    {
        AudioListener.volume = PlayerPrefs.GetFloat(VolumeKey, 1f);
    }

    private void Start()
    {
        SetupVolume();
        SetupMic();
        SetupResolution();
        SetupFullscreen();
    }

    // ===== 음량 =====
    private void SetupVolume()
    {
        if (volumeSlider == null) return;

        volumeSlider.minValue = 0f;
        volumeSlider.maxValue = 1f;
        volumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat(VolumeKey, 1f));
        volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
    }

    // 음량 적용 + 저장
    private void OnVolumeChanged(float value)
    {
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(VolumeKey, value);
        PlayerPrefs.Save();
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

    // 마이크 저장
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

    // 해상도 적용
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

    // 전체화면 / 창 모드 전환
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