using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 설정 패널: 음량 / 마이크 / 해상도 / 전체화면
/// - SettingsPanel에 붙이고 Inspector 칸 4개를 채우세요.
/// - 각 UI의 On Value Changed에는 아무것도 연결하지 마세요 (스크립트가 자동 연결).
/// - 음량과 마이크 선택은 PlayerPrefs에 저장, 해상도/전체화면은 Unity가 자동으로 기억.
/// ※ 해상도와 전체화면은 에디터에서는 바뀌지 않고, 빌드한 게임에서만 적용됩니다.
/// </summary>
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

    /// <summary>다른 스크립트(음성 인식 등)에서 쓸 선택된 마이크 이름. ""이면 기본 마이크</summary>
    public static string SelectedMicDevice => PlayerPrefs.GetString(MicKey, "");

    // 해상도 후보 (16:9). 모니터보다 큰 것은 자동 제외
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

    // 게임이 시작될 때 저장된 음량을 바로 적용 (설정 패널을 한 번도 안 열어도 적용됨)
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

        if (micDevices.Length == 0)
        {
            micDropdown.AddOptions(new List<string> { "No Microphone" });
            micDropdown.interactable = false;
            return;
        }

        micDropdown.AddOptions(new List<string>(micDevices));

        // 저장된 마이크가 아직 연결되어 있으면 그것을, 아니면 첫 번째 마이크 선택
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

        // 현재 해상도와 같거나, 그보다 작은 것 중 가장 큰 항목 표시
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