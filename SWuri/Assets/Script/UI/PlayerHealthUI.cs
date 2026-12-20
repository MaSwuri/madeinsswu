using UnityEngine;
using UnityEngine.UI;

// 체력바 (마스크가 한쪽부터 가려서 바가 줄어듦)
// [변경] 플레이어를 PlayerHealth.Current로 연결 (Find 없이, 씬 시작 순서와 상관없이)
// [추가] 줄어드는 방향 선택: 1_mob 눈사람은 오른쪽(코 끝)부터, 3_boss 공룡은 왼쪽(꼬리)부터
public class PlayerHealthUI : MonoBehaviour
{
    public enum ShrinkFrom { Right, Left }

    [Header("연결")]
    [SerializeField] private RectMask2D noseMask;       // NoseMask 오브젝트

    [Header("연출")]
    [SerializeField] private float smoothSpeed = 2f;    // 초당 줄어드는 비율 (클수록 빠름)
    [SerializeField] private ShrinkFrom shrinkFrom = ShrinkFrom.Right;   // [추가] 어느 쪽부터 줄어들지

    // [변경] Inspector 연결 대신 PlayerHealth.Current를 따라감
    private PlayerHealth playerHealth;
    private float targetFill = 1f;
    private float currentFill = 1f;

    private void OnDisable()
    {
        Bind(null);   // [변경] 이벤트 구독 해제
    }

    private void Update()
    {
        // [추가] 플레이어가 아직 연결되지 않았거나 바뀌었으면 다시 연결
        // (UI와 Player 중 누가 먼저 켜지든 상관없이 동작)
        if (playerHealth != PlayerHealth.Current) Bind(PlayerHealth.Current);

        if (noseMask == null) return;
        if (Mathf.Approximately(currentFill, targetFill)) return;

        // 한 번에 뚝 끊기지 않고 부드럽게 줄어들게
        // [변경] unscaledDeltaTime: 게임오버(시간 정지) 중에도 바가 끝까지 줄어들게
        currentFill = Mathf.MoveTowards(currentFill, targetFill, smoothSpeed * Time.unscaledDeltaTime);
        ApplyFill(currentFill);
    }

    // [추가] 플레이어 연결: 이전 구독 해제 → 새 구독 → 지금 체력으로 바로 표시
    private void Bind(PlayerHealth hp)
    {
        if (playerHealth != null) playerHealth.OnHealthChanged -= HandleHealthChanged;
        playerHealth = hp;
        if (playerHealth == null) return;

        playerHealth.OnHealthChanged += HandleHealthChanged;
        targetFill = GetRatio(playerHealth.currentHp, playerHealth.maxHp);
        currentFill = targetFill;
        ApplyFill(currentFill);
    }

    private void HandleHealthChanged(float current, float max)
    {
        targetFill = GetRatio(current, max);
    }

    private void ApplyFill(float fill)
    {
        if (noseMask == null) return;   // [추가] 연결 안 됐을 때 에러 방지
        float hidden = noseMask.rectTransform.rect.width * (1f - fill);

        // padding: (왼쪽, 아래, 오른쪽, 위) → 가릴 쪽에 hidden만큼
        // [변경] 방향에 따라 오른쪽 또는 왼쪽을 가림
        noseMask.padding = shrinkFrom == ShrinkFrom.Right
            ? new Vector4(0f, 0f, hidden, 0f)
            : new Vector4(hidden, 0f, 0f, 0f);
    }

    private float GetRatio(float current, float max)
    {
        return max > 0f ? Mathf.Clamp01(current / max) : 0f;
    }
}