using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class BgmTrack
{
    public string key;                    // 예: "title", "winter", "boss"
    public AudioClip clip;
    [Range(0f, 1f)] public float volume = 1f; // 곡별 기본 음량 편차 보정용
}

public class BGMManager : MonoBehaviour
{
    public static BGMManager Instance { get; private set; }

    private const string BgmVolumePrefKey = "Audio.BgmVolume";
    private const string AmbienceVolumePrefKey = "Audio.AmbienceVolume";

    [Header("BGM 목록 (key로 호출)")]
    [SerializeField] private List<BgmTrack> bgmTracks = new List<BgmTrack>();
    [SerializeField] private string playOnStartKey;

    [Header("기본 볼륨 및 페이드")]
    [Range(0f, 1f)] [SerializeField] private float bgmVolume = 0.5f;
    [Range(0f, 1f)] [SerializeField] private float ambienceVolume = 0.35f;
    [Min(0f)] [SerializeField] private float defaultFadeDuration = 1.2f;
    [SerializeField] private bool useSequentialFade = true;        // 켜면 페이드 아웃 → 페이드 인, 끄면 크로스페이드
    [Min(0f)] [SerializeField] private float fadeGapDuration = 0.15f; // 완전히 꺼진 뒤 새 곡 시작 전 짧은 정적 (초)


    [Header("음성 인식 덕킹 (녹음 중 BGM 낮추기)")]
    [Range(0f, 1f)] [SerializeField] private float duckVolumeMultiplier = 0.35f;
    [Min(0.1f)] [SerializeField] private float duckFadeSpeed = 4f;

    public float BgmVolume => bgmVolume;
    public float AmbienceVolume => ambienceVolume;

    private readonly Dictionary<string, BgmTrack> trackMap =
        new Dictionary<string, BgmTrack>(StringComparer.OrdinalIgnoreCase);

    private AudioSource activeSource;
    private AudioSource fadingSource;
    private AudioSource ambienceSource;

    private float activeTrackVolume = 1f;
    private float fadingTrackVolume = 1f;
    private float activeFade;
    private float fadingFade;

    private float ambienceTrackVolume = 1f;
    private float ambienceFade;

    private bool isDucked;
    private float currentDuck = 1f;

    private Coroutine fadeCoroutine;
    private Coroutine ambienceFadeCoroutine;

    private AudioClip targetClip;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (PlayerPrefs.HasKey(BgmVolumePrefKey))
            bgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(BgmVolumePrefKey));
        if (PlayerPrefs.HasKey(AmbienceVolumePrefKey))
            ambienceVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(AmbienceVolumePrefKey));

        activeSource = CreateLoopSource("BGM_A");
        fadingSource = CreateLoopSource("BGM_B");
        ambienceSource = CreateLoopSource("Ambience");

        BuildTrackMap();
        ApplyVolumes();
    }

    private void Start()
    {
        if (!string.IsNullOrWhiteSpace(playOnStartKey) && activeSource.clip == null)
            PlayBGM(playOnStartKey, 0.8f);
    }

    private void Update()
    {
        float targetDuck = isDucked ? duckVolumeMultiplier : 1f;
        if (!Mathf.Approximately(currentDuck, targetDuck))
        {
            currentDuck = Mathf.MoveTowards(currentDuck, targetDuck, Time.unscaledDeltaTime * duckFadeSpeed);
            ApplyVolumes();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private AudioSource CreateLoopSource(string childName)
    {
        GameObject child = new GameObject(childName);
        child.transform.SetParent(transform, false);
        AudioSource src = child.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = true;
        src.spatialBlend = 0f; // 2D 사운드
        src.volume = 0f;
        return src;
    }

    private void BuildTrackMap()
    {
        trackMap.Clear();
        foreach (BgmTrack track in bgmTracks)
        {
            if (track == null || string.IsNullOrWhiteSpace(track.key)) continue;
            string normalizedKey = track.key.Trim();
            if (trackMap.ContainsKey(normalizedKey))
                Debug.LogWarning($"[BGMManager] 중복된 BGM key '{normalizedKey}' — 뒤 항목으로 덮어씁니다.");
            trackMap[normalizedKey] = track;
        }
    }

    /// <summary>등록된 key로 BGM 크로스페이드 재생</summary>
    public void PlayBGM(string key, float fadeDuration = -1f, bool restartIfSame = false)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            StopBGM(fadeDuration);
            return;
        }

        if (!trackMap.TryGetValue(key.Trim(), out BgmTrack track) || track.clip == null)
        {
            Debug.LogWarning($"[BGMManager] 등록되지 않았거나 클립이 비어 있는 BGM key: {key}");
            return;
        }

        PlayClip(track.clip, track.volume, fadeDuration, restartIfSame);
    }

    /// <summary>AudioClip을 직접 넘겨 BGM 크로스페이드 재생</summary>
    public void PlayClip(AudioClip clip, float volumeScale = 1f, float fadeDuration = -1f, bool restartIfSame = false)
{
    float duration = fadeDuration < 0f ? defaultFadeDuration : fadeDuration;
    if (clip == null)
    {
        StopBGM(duration);
        return;
    }

    if (!restartIfSame && activeSource.clip == clip && activeSource.isPlaying && fadeCoroutine == null)
    {
        activeTrackVolume = Mathf.Clamp01(volumeScale);
        ApplyVolumes();
        return;
    }
    if (!restartIfSame && fadeCoroutine != null && targetClip == clip)
        return;

    if (fadeCoroutine != null)
    {
        StopCoroutine(fadeCoroutine);
        fadeCoroutine = null;
    }

    if (useSequentialFade)
    {
        if (duration <= 0f)
        {
            StopImmediate();
            targetClip = clip;
            activeSource.clip = clip;
            activeSource.loop = true;
            activeTrackVolume = Mathf.Clamp01(volumeScale);
            activeFade = 1f;
            ApplyVolumes();
            activeSource.Play();
            return;
        }

        targetClip = clip;
        fadeCoroutine = StartCoroutine(SequentialFadeRoutine(clip, volumeScale, duration));
        return;
    }

    // 기존 크로스페이드 방식 (useSequentialFade를 껐을 때만 사용)
    AudioSource prevActive = activeSource;
    float prevTrackVol = activeTrackVolume;
    float prevFade = activeFade;

    AudioSource nextActive = fadingSource;
    nextActive.Stop();
    nextActive.clip = clip;
    nextActive.loop = true;
    nextActive.Play();

    activeSource = nextActive;
    activeTrackVolume = Mathf.Clamp01(volumeScale);

    fadingSource = prevActive;
    fadingTrackVolume = prevTrackVol;
    fadingFade = prevFade;
    targetClip = clip;

    if (duration <= 0f)
    {
        activeFade = 1f;
        fadingFade = 0f;
        fadingSource.Stop();
        fadingSource.clip = null;
        ApplyVolumes();
        return;
    }

    activeFade = 0f;
    ApplyVolumes();
    fadeCoroutine = StartCoroutine(FadeRoutine(duration));
}


    public void StopBGM(float fadeDuration = -1f)
    {
        float duration = fadeDuration < 0f ? defaultFadeDuration : fadeDuration;
        targetClip = null;
        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }

        if (duration <= 0f)
        {
            StopImmediate();
            return;
        }

        fadeCoroutine = StartCoroutine(FadeOutAllRoutine(duration));
    }

    /// <summary>바람·물소리 등 환경음(Ambience) 루프 재생. null을 넘기면 페이드아웃 정지</summary>
    public void PlayAmbience(AudioClip clip, float volumeScale = 1f, float fadeDuration = -1f)
    {
        float duration = fadeDuration < 0f ? defaultFadeDuration : fadeDuration;

        if (clip == null)
        {
            if (ambienceFadeCoroutine != null) StopCoroutine(ambienceFadeCoroutine);
            if (duration <= 0f)
            {
                ambienceSource.Stop();
                ambienceSource.clip = null;
                ambienceFade = 0f;
                ApplyVolumes();
                return;
            }
            ambienceFadeCoroutine = StartCoroutine(AmbienceTransitionRoutine(null, 0f, duration));
            return;
        }

        if (ambienceSource.clip == clip && ambienceSource.isPlaying)
        {
            ambienceTrackVolume = Mathf.Clamp01(volumeScale);
            if (ambienceFadeCoroutine == null) ApplyVolumes();
            return;
        }

        if (ambienceFadeCoroutine != null) StopCoroutine(ambienceFadeCoroutine);
        ambienceFadeCoroutine = StartCoroutine(AmbienceTransitionRoutine(clip, Mathf.Clamp01(volumeScale), duration));
    }

    public void SetBgmVolume(float volume)
    {
        bgmVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(BgmVolumePrefKey, bgmVolume);
        ApplyVolumes();
    }

    public void SetAmbienceVolume(float volume)
    {
        ambienceVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(AmbienceVolumePrefKey, ambienceVolume);
        ApplyVolumes();
    }

    /// <summary>음성 명령 녹음 중일 때 true, 끝나면 false로 호출</summary>
    public void SetDucking(bool active)
    {
        isDucked = active;
    }

    private void StopImmediate()
    {
        if (activeSource != null) { activeSource.Stop(); activeSource.clip = null; }
        if (fadingSource != null) { fadingSource.Stop(); fadingSource.clip = null; }
        activeFade = 0f;
        fadingFade = 0f;
        targetClip = null;
        ApplyVolumes();
    }

    private IEnumerator FadeRoutine(float duration)
    {
        float startFading = fadingFade;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            activeFade = t;
            fadingFade = Mathf.Lerp(startFading, 0f, t);
            ApplyVolumes();
            yield return null;
        }

        activeFade = 1f;
        fadingFade = 0f;
        fadingSource.Stop();
        fadingSource.clip = null;
        ApplyVolumes();
        fadeCoroutine = null;
    }

    private IEnumerator SequentialFadeRoutine(AudioClip nextClip, float nextVolume, float duration)
    {
        bool hasActive = activeSource != null && activeSource.isPlaying && activeFade > 0f;
        bool hasFading = fadingSource != null && fadingSource.isPlaying && fadingFade > 0f;

        // 1) 기존 곡 페이드 아웃
        if (hasActive || hasFading)
        {
            float outDuration = duration * 0.5f;
            float startActive = activeFade;
            float startFading = fadingFade;
            float elapsed = 0f;

            while (elapsed < outDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / outDuration);
                activeFade = Mathf.Lerp(startActive, 0f, t);
                fadingFade = Mathf.Lerp(startFading, 0f, t);
                ApplyVolumes();
                yield return null;
            }

            StopImmediate();
            targetClip = nextClip;

            if (fadeGapDuration > 0f)
                yield return new WaitForSecondsRealtime(fadeGapDuration);
        }

        // 2) 새 곡을 처음부터 재생하며 페이드 인
        activeSource.clip = nextClip;
        activeSource.loop = true;
        activeTrackVolume = Mathf.Clamp01(nextVolume);
        activeFade = 0f;
        ApplyVolumes();
        activeSource.Play();

        float inDuration = (hasActive || hasFading) ? duration * 0.5f : duration;
        float inElapsed = 0f;
        while (inElapsed < inDuration)
        {
            inElapsed += Time.unscaledDeltaTime;
            activeFade = Mathf.Clamp01(inElapsed / inDuration);
            ApplyVolumes();
            yield return null;
        }

        activeFade = 1f;
        ApplyVolumes();
        fadeCoroutine = null;
    }


    private IEnumerator FadeOutAllRoutine(float duration)
    {
        float startActive = activeFade;
        float startFading = fadingFade;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            activeFade = Mathf.Lerp(startActive, 0f, t);
            fadingFade = Mathf.Lerp(startFading, 0f, t);
            ApplyVolumes();
            yield return null;
        }

        StopImmediate();
        fadeCoroutine = null;
    }

    private IEnumerator AmbienceTransitionRoutine(AudioClip nextClip, float nextVolume, float duration)
    {
        bool hadPrevious = ambienceSource.isPlaying && ambienceFade > 0f;
        if (hadPrevious && duration > 0f)
        {
            float startFade = ambienceFade;
            float outDuration = nextClip == null ? duration : duration * 0.5f;
            float elapsed = 0f;

            while (elapsed < outDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                ambienceFade = Mathf.Lerp(startFade, 0f, Mathf.Clamp01(elapsed / outDuration));
                ApplyVolumes();
                yield return null;
            }
        }

        if (nextClip == null)
        {
            ambienceSource.Stop();
            ambienceSource.clip = null;
            ambienceFade = 0f;
            ApplyVolumes();
            ambienceFadeCoroutine = null;
            yield break;
        }

        ambienceSource.clip = nextClip;
        ambienceSource.loop = true;
        ambienceTrackVolume = nextVolume;
        ambienceSource.Play();

        if (duration <= 0f)
        {
            ambienceFade = 1f;
            ApplyVolumes();
            ambienceFadeCoroutine = null;
            yield break;
        }

        float inDuration = hadPrevious ? duration * 0.5f : duration;
        float inElapsed = 0f;
        while (inElapsed < inDuration)
        {
            inElapsed += Time.unscaledDeltaTime;
            ambienceFade = Mathf.Clamp01(inElapsed / inDuration);
            ApplyVolumes();
            yield return null;
        }

        ambienceFade = 1f;
        ApplyVolumes();
        ambienceFadeCoroutine = null;
    }

    private void ApplyVolumes()
    {
        float effectiveBgm = bgmVolume * currentDuck;
        if (activeSource != null)
            activeSource.volume = effectiveBgm * activeTrackVolume * activeFade;
        if (fadingSource != null)
            fadingSource.volume = effectiveBgm * fadingTrackVolume * fadingFade;
        if (ambienceSource != null)
            ambienceSource.volume = ambienceVolume * ambienceTrackVolume * ambienceFade;
    }
}
