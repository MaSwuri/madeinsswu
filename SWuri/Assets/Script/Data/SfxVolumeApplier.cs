using UnityEngine;

// AudioSource가 붙은 스킬 프리팹이나 효과음 오브젝트에 붙이면
// 설정창의 SFX 슬라이더(SettingsMenu.SfxVolume) 값을 자동으로 곱해줍니다.
[RequireComponent(typeof(AudioSource))]
public class SfxVolumeApplier : MonoBehaviour
{
    private AudioSource audioSource;
    private float baseVolume;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        baseVolume = audioSource.volume;
        ApplyVolume();
    }

    private void OnEnable()
    {
        ApplyVolume();
    }

    public void ApplyVolume()
    {
        if (audioSource == null) return;
        audioSource.volume = baseVolume * SettingsMenu.SfxVolume;
    }
}
