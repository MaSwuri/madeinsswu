using UnityEngine;

public class SceneBGMTrigger : MonoBehaviour
{
    [Header("BGM 설정")]
    [SerializeField] private string bgmKey;            // BGMManager에 등록한 key
    [SerializeField] private bool stopBgmIfEmpty;
    [Min(0f)] [SerializeField] private float fadeDuration = 1.2f;

    [Header("환경음 설정 (선택)")]
    [SerializeField] private bool changeAmbience;
    [SerializeField] private AudioClip ambienceClip;   // 비워두면 환경음 정지
    [Range(0f, 1f)] [SerializeField] private float ambienceTrackVolume = 1f;

    private void Start()
    {
        if (BGMManager.Instance == null)
        {
            Debug.LogWarning("[SceneBgmTrigger] 씬에 BGMManager가 없습니다.");
            return;
        }

        if (!string.IsNullOrWhiteSpace(bgmKey))
            BGMManager.Instance.PlayBGM(bgmKey, fadeDuration);
        else if (stopBgmIfEmpty)
            BGMManager.Instance.StopBGM(fadeDuration);

        if (changeAmbience)
            BGMManager.Instance.PlayAmbience(ambienceClip, ambienceTrackVolume, fadeDuration);
    }
}
