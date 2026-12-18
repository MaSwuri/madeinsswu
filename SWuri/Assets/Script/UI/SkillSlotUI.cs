using TMPro;
using UnityEngine;

public class SkillSlotUI : MonoBehaviour
{
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text voiceText;
    [SerializeField] private TMP_Text freeText;

    public void SetData(SkillData data)
    {
        gameObject.SetActive(true);
        nameText.text = data.skillName;
        voiceText.text = $"voice: {data.voiceCommand}";
        freeText.text = $"DMG: {data.freeText}";
    }

    public void SetEmpty()
    {
        // 빈 슬롯을 배경만 남기려면 텍스트만 비우고, 완전히 숨기려면 SetActive(false)
        nameText.text = "";
        voiceText.text = "";
        freeText.text = "";
    }
}