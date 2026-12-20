using TMPro;
using UnityEngine;

// 스킬북 슬롯 1칸
// [변경] SkillData 대신 SpellData 표시: 이름 / 발음(로마자) / 데미지
// [추가] 안 배운 스펠은 잠금 표시 (이름 ???, 단계만, 흐리게)
public class SkillSlotUI : MonoBehaviour
{
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text voiceText;
    [SerializeField] private TMP_Text freeText;

    [Header("잠금 표시")]
    [SerializeField] private CanvasGroup group;            // [추가] 잠금 시 흐리게 (비워도 됨)
    [SerializeField] private float lockedAlpha = 0.45f;    // [추가] 잠금 시 투명도
    [SerializeField] private bool showLockedName = false;  // [추가] 켜면 안 배운 스펠도 이름은 보임

    // [변경] (데이터, 배웠는지)
    public void SetData(SpellData data, bool unlocked)
    {
        gameObject.SetActive(true);
        if (group != null) group.alpha = unlocked ? 1f : lockedAlpha;

        if (unlocked)
        {
            nameText.text = data.spellName;
            // 발음: 로마자 (외국인 학습자가 읽을 수 있게). 에셋 끝에 탭 문자가 들어간 경우가 있어 Trim
            voiceText.text = $"voice: {(data.pronunciation ?? "").Trim()}";
            freeText.text = $"DMG: {data.baseDamage:0}";
        }
        else
        {
            nameText.text = showLockedName ? data.spellName : "???";
            voiceText.text = "voice: ???";
            freeText.text = $"Tier {data.tier}";   // 어느 단계 스펠인지만 힌트
        }
    }

    public void SetEmpty()
    {
        // 빈 슬롯을 배경만 남기려면 텍스트만 비우고, 완전히 숨기려면 SetActive(false)
        if (group != null) group.alpha = 1f;   // [추가]
        nameText.text = "";
        voiceText.text = "";
        freeText.text = "";
    }
}