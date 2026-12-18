using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 스킬북: 슬롯 표시, 탭 필터, 페이지 넘김
// 탭 On Click → ShowAll() 또는 ShowCategory(0=Normal, 1=Fire, 2=Nature, 3=Water)
public class SkillBookUI : MonoBehaviour
{
    [SerializeField] private List<SkillData> allSkills = new List<SkillData>();
    [SerializeField] private SkillSlotUI[] slots;   // Slot_0 ~ Slot_7 순서대로

    private bool showAll = true;
    private SkillCategory currentCategory = SkillCategory.Normal;
    private int currentPage = 0;

    // 열 때마다 전체 목록 첫 페이지
    private void OnEnable()
    {
        showAll = true;
        currentPage = 0;
        Refresh();
    }

    // ===== 탭 =====
    public void ShowAll()
    {
        showAll = true;
        currentPage = 0;
        Refresh();
    }

    public void ShowCategory(int category)
    {
        showAll = false;
        currentCategory = (SkillCategory)category;
        currentPage = 0;
        Refresh();
    }

    // ===== 페이지 =====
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

    // ===== 표시 =====
    // 현재 탭에 맞는 스킬 목록
    private List<SkillData> GetFiltered()
    {
        IEnumerable<SkillData> list = allSkills.Where(s => s != null);
        if (!showAll) list = list.Where(s => s.category == currentCategory);
        return list.ToList();
    }

    // 슬롯에 채우기 (남는 슬롯은 비움)
    private void Refresh()
    {
        if (slots == null || slots.Length == 0) return;

        List<SkillData> list = GetFiltered();
        int start = currentPage * slots.Length;

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null) continue;

            int index = start + i;
            if (index < list.Count) slots[i].SetData(list[index]);
            else slots[i].SetEmpty();
        }
    }
}