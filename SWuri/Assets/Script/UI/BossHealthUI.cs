using UnityEngine;
using UnityEngine.UI;

// 보스 체력바 (3_boss 공룡 바)
// PlayerHealthUI와 같은 방식: 마스크(RectMask2D)가 한쪽부터 가려서 바가 줄어듦
// BossController의 currentHp / maxHp를 매 프레임 읽어서 표시 (보스 코드는 수정하지 않음)
// 보스 체력바 오브젝트(HP(temp))에 붙임
public class BossHealthUI : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] private BossController boss;      // 씬의 Boss
    [SerializeField] private RectMask2D barMask;       // NoseMask (바를 감싼 마스크)

    [Header("연출")]
    [SerializeField] private float smoothSpeed = 2f;   // 초당 줄어드는 비율 (클수록 빠름)
    [SerializeField] private bool shrinkFromLeft = true; // 켜면 왼쪽(꼬리)부터, 끄면 오른쪽부터 줄어듦

    private float currentFill = 1f;

    private void Start()
    {
        currentFill = TargetFill();
        ApplyFill(currentFill);
    }

    private void Update()
    {
        if (boss == null || barMask == null) return;

        float target = TargetFill();
        if (Mathf.Approximately(currentFill, target)) return;

        // 한 번에 뚝 끊기지 않고 부드럽게 줄어들게 (일시정지 중에도 끝까지)
        currentFill = Mathf.MoveTowards(currentFill, target, smoothSpeed * Time.unscaledDeltaTime);
        ApplyFill(currentFill);
    }

    // 보스 체력 비율 (0~1)
    private float TargetFill()
    {
        if (boss == null || boss.maxHp <= 0f) return 0f;
        // 보스의 Start가 아직 안 돌아서 currentHp가 0인 첫 프레임은 '가득'으로 취급
        if (!boss.IsDead && boss.currentHp <= 0f) return 1f;
        return Mathf.Clamp01(boss.currentHp / boss.maxHp);
    }

    private void ApplyFill(float fill)
    {
        if (barMask == null) return;
        float hidden = barMask.rectTransform.rect.width * (1f - fill);

        // padding: (왼쪽, 아래, 오른쪽, 위) → 가릴 쪽에 hidden만큼
        barMask.padding = shrinkFromLeft
            ? new Vector4(hidden, 0f, 0f, 0f)
            : new Vector4(0f, 0f, hidden, 0f);
    }
}