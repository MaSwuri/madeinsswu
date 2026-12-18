using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class SkillBookUI : MonoBehaviour
{
    [SerializeField] private List<SkillData> allSkills;
    [SerializeField] private SkillSlotUI[] slots;   // Slot_0 ~ Slot_7 순서대로

    private SkillCategory currentCategory = SkillCategory.Normal;
    private int currentPage = 0;

    private void OnEnable()
    {
        currentPage = 0;
        Refresh();
    }

    // 탭 버튼 On Click()에서 int로 호출 (0=All, 1=Fire, 2=Nature, 3=Water)
    public void ShowCategory(int category)
    {
        currentCategory = (SkillCategory)category;
        currentPage = 0;
        Refresh();
    }

    public void NextPage()
    {
        if ((currentPage + 1) * slots.Length < GetFiltered().Count)
        {
            currentPage++;
            Refresh();
        }
    }

    public void PrevPage()
    {
        if (currentPage > 0)
        {
            currentPage--;
            Refresh();
        }
    }

    private List<SkillData> GetFiltered()
    {
        if (currentCategory == SkillCategory.Normal) return allSkills;
        return allSkills.Where(s => s.category == currentCategory).ToList();
    }

    private void Refresh()
    {
        List<SkillData> list = GetFiltered();
        int start = currentPage * slots.Length;

        for (int i = 0; i < slots.Length; i++)
        {
            int index = start + i;
            if (index < list.Count) slots[i].SetData(list[index]);
            else slots[i].SetEmpty();
        }
    }
}