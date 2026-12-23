using UnityEngine;

// 지팡이 차징: 주문을 말하는 동안(녹음 중) 지팡이를 위로 들어 올리고, 힘이 모일수록 살짝 떨림
// - 버튼을 떼고 서버 판정을 기다리는 동안에도 들고 있음
// - 시전되면 앞으로 내려치고, 못 알아들었으면 그대로 내려옴
//   (RightHandPivot의 Cast_1~3·Fail 애니메이션은 지금 지팡이 방향과 180도 달라 재생하지 않음)
// - 손(HandHolder)을 움직임: 지팡이 애니메이션은 그 자식(RightHandPivot)이 재생하므로 서로 겹치지 않음
// - Managers 프리팹(전역)에 붙어 있어 모든 스테이지에서 동작
public class WandCharge : MonoBehaviour
{
    [Header("들어 올리기")]
    [SerializeField, Range(0f, 40f)] private float raiseAngle = 12f;  // 위로 드는 각도
    [SerializeField, Min(0f)] private float raiseHeight = 0.08f;      // 추가로 올라가는 높이(m)
    [SerializeField, Min(0.05f)] private float chargeTime = 0.6f;     // 다 들어 올릴 때까지 걸리는 시간(초)
    [SerializeField, Min(0.01f)] private float releaseTime = 0.15f;   // 내려오는 시간(초)

    [Header("떨림 (0이면 끔)")]
    [SerializeField, Min(0f)] private float shakeAmount = 0.012f;     // 떨리는 폭(m)
    [SerializeField, Min(0f)] private float shakeSpeed = 18f;

    [Header("시전할 때 내려치기")]
    [SerializeField, Range(0f, 40f)] private float swingAngle = 6f;   // 앞으로 내려치는 각도 (0이면 끔)
    [SerializeField, Min(0.05f)] private float swingTime = 0.35f;     // 내려쳤다가 돌아오는 시간(초)

    [Header("안전장치")]
    [SerializeField, Min(0f)] private float maxWaitTime = 2f;         // 판정을 기다리는 최대 시간 (서버가 끊겨도 계속 들고 있지 않게)

    private Transform castPoint;       // 지금 연결된 지팡이 (씬마다 바뀜)
    private Transform hand;            // HandHolder
    private Vector3 basePosition;
    private Quaternion baseRotation;
    private float charge;              // 0 = 내린 상태, 1 = 다 든 상태
    private float waitTimer;
    private float swing;               // 내려치기 남은 정도 (1 → 0)

    private void OnEnable() => GameEvents.SpellCast += OnSpellCast;

    private void OnDisable()
    {
        GameEvents.SpellCast -= OnSpellCast;
        charge = 0f;
        swing = 0f;
        ApplyPose();
    }

    private void LateUpdate()
    {
        if (!FindHand()) return;

        VoiceService voice = VoiceService.Instance;
        bool listening = voice != null && voice.IsListening;
        waitTimer = listening ? 0f : waitTimer + Time.deltaTime;
        bool waiting = !listening && voice != null && voice.IsWaitingResult && voice.IsConnected && waitTimer < maxWaitTime;

        if (listening) charge = Mathf.MoveTowards(charge, 1f, Time.deltaTime / chargeTime);
        else if (!waiting) charge = Mathf.MoveTowards(charge, 0f, Time.deltaTime / releaseTime);
        swing = Mathf.MoveTowards(swing, 0f, Time.deltaTime / swingTime);

        ApplyPose();
    }

    // 지팡이 기준점(CastPoint) → 위쪽의 Animator(RightHandPivot) → 그 부모(HandHolder)
    private bool FindHand()
    {
        Transform current = SpellCaster.Instance != null ? SpellCaster.Instance.CastPoint : null;
        if (current == castPoint && hand != null) return true;

        castPoint = current;
        hand = null;
        charge = 0f;
        swing = 0f;
        Animator animator = current != null ? current.GetComponentInParent<Animator>() : null;
        if (animator == null || animator.transform.parent == null) return false;

        hand = animator.transform.parent;
        basePosition = hand.localPosition;
        baseRotation = hand.localRotation;
        return true;
    }

    private void ApplyPose()
    {
        if (hand == null) return;
        float k = Mathf.SmoothStep(0f, 1f, charge);

        Vector3 offset = Vector3.up * (raiseHeight * k);
        float shake = shakeAmount * charge * charge;   // 다 들어 갈수록 크게 떨림
        if (shake > 0f)
        {
            float t = Time.time * shakeSpeed;
            offset.x += (Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2f * shake;
            offset.y += (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 2f * shake;
        }

        hand.localPosition = basePosition + offset;
        float down = swingAngle * Mathf.Sin(swing * Mathf.PI);   // 0 → 최대 → 0
        hand.localRotation = Quaternion.Euler(-raiseAngle * k + down, 0f, 0f) * baseRotation;
    }

    private void OnSpellCast(SpellData spell, float power) => swing = 1f;
}
