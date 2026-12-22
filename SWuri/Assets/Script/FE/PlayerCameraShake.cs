using UnityEngine;

// 메인 카메라를 잠깐 흔드는 스크립트. PlayerCameraShake.Shake(세기, 시간)으로 호출하면 카메라에 자동으로 붙음
// - 카메라의 localPosition만 흔듦 → 시점 회전(CameraLook의 CameraPivot)과 조준 방향은 그대로
public class PlayerCameraShake : MonoBehaviour
{
    private const float Frequency = 25f; // 흔들리는 빠르기

    private float strength;
    private float duration;
    private float timer;
    private Vector3 offset; // 지금 카메라에 더해져 있는 흔들림

    public static void Shake(float strength, float duration)
    {
        if (strength <= 0f || duration <= 0f) return;
        Camera cam = Camera.main;
        if (cam == null) return;

        PlayerCameraShake shake = cam.GetComponent<PlayerCameraShake>();
        if (shake == null) shake = cam.gameObject.AddComponent<PlayerCameraShake>();

        // 더 센 흔들림이 진행 중이면 약한 흔들림이 덮어쓰지 않음
        if (shake.timer > 0f && shake.strength * (shake.timer / shake.duration) > strength) return;

        shake.strength = strength;
        shake.duration = duration;
        shake.timer = duration;
    }

    void LateUpdate()
    {
        if (timer <= 0f) return;
        timer -= Time.deltaTime;

        Vector3 next = Vector3.zero;
        if (timer > 0f)
        {
            float power = strength * (timer / duration); // 점점 약해짐
            float t = Time.time * Frequency;
            next.x = (Mathf.PerlinNoise(t, 0f) - 0.5f) * 2f * power;
            next.y = (Mathf.PerlinNoise(0f, t) - 0.5f) * 2f * power;
        }
        SetOffset(next);
    }

    void OnDisable()
    {
        timer = 0f;
        SetOffset(Vector3.zero);
    }

    // 이전 흔들림을 빼고 새 흔들림을 더함 → 끝나면 정확히 원래 위치
    private void SetOffset(Vector3 next)
    {
        transform.localPosition += next - offset;
        offset = next;
    }
}
