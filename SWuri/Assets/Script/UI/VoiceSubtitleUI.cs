using TMPro;
using UnityEngine;

// 음성 자막 (HUD)
// - 녹음 중: 말하는 내용을 실시간 자막으로 (녹음 중 표시는 WandCharge가 지팡이 차징 이펙트로 보여 줌)
// - 결과: 성공이면 "스펠 이름!", 실패면 "다시 말해 주세요"를 잠깐 표시
// - 서버에 연결되지 않았으면 안내
// HUD Canvas에 붙임
public class VoiceSubtitleUI : MonoBehaviour
{
    [SerializeField] private TMP_Text subtitle;            // 자막 글자 (Canvas의 Subtitle 안 TMP)
    [SerializeField] private GameObject micIcon;           // 녹음 중 표시 (Canvas의 MicIcon)
    [SerializeField] private bool showMicIcon = false;     // 켜면 예전처럼 녹음 중에 마이크 아이콘도 표시
    [SerializeField] private bool showRoman = true;        // 켜면 로마자 자막 (한글 폰트 설정 전에는 켜 두기)
    [SerializeField] private float resultShowTime = 1.5f;  // 결과 문구를 보여 주는 시간 (초)

    private VoiceService voice;
    private float clearAt;

    private void Start()
    {
        SetText("");
        if (micIcon != null) micIcon.SetActive(false);
    }

    private void Update()
    {
        // VoiceService는 Managers(전역)에 있어 씬보다 먼저 생김 → 처음 찾았을 때 한 번 구독
        if (voice == null && VoiceService.Instance != null)
        {
            voice = VoiceService.Instance;
            voice.ListeningChanged += OnListening;
            voice.PartialReceived += OnPartial;
            voice.ResultReceived += OnResult;
        }

        if (micIcon != null) micIcon.SetActive(showMicIcon && voice != null && voice.IsListening);

        if (clearAt > 0f && Time.unscaledTime >= clearAt)
        {
            clearAt = 0f;
            SetText("");
        }
    }

    private void OnDestroy()
    {
        if (voice == null) return;
        voice.ListeningChanged -= OnListening;
        voice.PartialReceived -= OnPartial;
        voice.ResultReceived -= OnResult;
    }

    private void OnListening(bool on)
    {
        if (!on) return;
        clearAt = 0f;
        SetText("...");   // 듣는 중
    }

    private void OnPartial(string text, string roman)
    {
        SetText(showRoman && !string.IsNullOrEmpty(roman) ? roman : text);
    }

    private void OnResult(VoiceResult r)
    {
        // 한글 폰트 설정 전에도 읽을 수 있도록 결과 문구는 영어
        if (r.reason == "NOT_CONNECTED") SetText(VoiceServerLauncher.IsStarting ? "Loading voice..." : "Voice server not connected");
        else if (r.success)
        {
            string name = showRoman && !string.IsNullOrEmpty(r.textRoman) ? r.textRoman : r.spellName;
            SetText(r.casted ? $"{name}!" : $"{name} (can't cast now)");
        }
        else SetText("Say it again");

        clearAt = Time.unscaledTime + resultShowTime;
    }

    private void SetText(string text)
    {
        if (subtitle != null) subtitle.text = text;
    }
}