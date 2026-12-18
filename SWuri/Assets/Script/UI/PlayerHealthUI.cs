using UnityEngine;
using UnityEngine.UI;

public class PlayerHealthUI : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] private PlayerHealth playerHealth; // 플레이어 오브젝트
    [SerializeField] private RectMask2D noseMask;       // NoseMask 오브젝트

    [Header("연출")]
    [SerializeField] private float smoothSpeed = 2f;    // 초당 줄어드는 비율 (클수록 빠름)

    private float targetFill = 1f;
    private float currentFill = 1f;

    private void OnEnable()
    {
        // Inspector에서 연결 안 했으면 씬에서 자동으로 찾기
        if (playerHealth == null)
            playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (playerHealth != null)
            playerHealth.OnHealthChanged += HandleHealthChanged;
        else
            Debug.LogWarning("[PlayerHealthUI] PlayerHealth를 찾을 수 없습니다.");
    }
    
    private void OnDisable()
    {
        if (playerHealth != null)
            playerHealth.OnHealthChanged -= HandleHealthChanged;
    }

    private void Start()
    {
        if (playerHealth == null || noseMask == null) return;

        // 시작 시 현재 체력에 맞춰 바로 표시
        targetFill = GetRatio(playerHealth.currentHp, playerHealth.maxHp);
        currentFill = targetFill;
        ApplyFill(currentFill);
    }

    private void HandleHealthChanged(float current, float max)
    {
        targetFill = GetRatio(current, max);
    }

    private void Update()
    {
        if (noseMask == null) return;
        if (Mathf.Approximately(currentFill, targetFill)) return;

        // 한 번에 뚝 끊기지 않고 부드럽게 줄어들게
        currentFill = Mathf.MoveTowards(currentFill, targetFill, smoothSpeed * Time.deltaTime);
        ApplyFill(currentFill);
    }

    private void ApplyFill(float fill)
    {
        float width = noseMask.rectTransform.rect.width;
        // padding: (왼쪽, 아래, 오른쪽, 위) → 오른쪽을 가려서 코 끝부터 줄어들게
        noseMask.padding = new Vector4(0f, 0f, width * (1f - fill), 0f);
    }

    private float GetRatio(float current, float max)
    {
        return max > 0f ? Mathf.Clamp01(current / max) : 0f;
    }
}