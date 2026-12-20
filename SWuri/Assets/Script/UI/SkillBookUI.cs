using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 스킬북: 슬롯 표시, 탭 필터, 페이지 넘김
// 탭 On Click → ShowAll() 또는 ShowCategory(0=Normal, 1=Fire, 2=Nature, 3=Water)  ※ 기존 버튼 연결 그대로
// [변경] SkillData 대신 SpellData(GameManager.SpellDatabase, 30개)를 표시
// [추가] 배운 스펠(RunState)은 정보 표시, 안 배운 스펠은 잠금 표시
// [추가] 스킬북을 연 채로 새 스펠을 배우면 바로 갱신
public class SkillBookUI : MonoBehaviour
{
    [SerializeField] private SkillSlotUI[] slots;   // Slot_0 ~ 순서대로
    [SerializeField] private int openCategory = 0;  // [추가] 열 때 보여 줄 탭 (0=Normal, 1=Fire, 2=Nature, 3=Water, -1=전체)

    // [추가] 확인용: 켜면 해금 여부와 상관없이 모든 스펠을 배운 것처럼 표시 (Play 중에 켜고 꺼도 됨)
    [SerializeField] private bool revealAll = false;

    private bool showAll = true;
    private MagicElement currentElement = MagicElement.Normal;   // [변경] SkillCategory → MagicElement
    private int currentPage = 0;

    // [변경] 열 때마다 정해진 탭의 첫 페이지 (전체 보기 버튼이 없어서 Normal부터)
    private void OnEnable()
    {
        GameEvents.SpellUnlocked += OnSpellUnlocked;   // [추가]
        if (openCategory < 0) ShowAll();
        else ShowCategory(openCategory);
    }

    private void OnDisable()
    {
        GameEvents.SpellUnlocked -= OnSpellUnlocked;   // [추가]
    }

    // [추가] Inspector에서 revealAll을 바꾸면 열려 있는 스킬북에 바로 반영
    private void OnValidate()
    {
        if (Application.isPlaying && isActiveAndEnabled) Refresh();
    }

    // [추가] 새 스펠을 배우면 지금 페이지를 다시 그림
    private void OnSpellUnlocked(SpellData spell) => Refresh();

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
        currentElement = TabToElement(category);   // [변경]
        currentPage = 0;
        Refresh();
    }

    // [추가] 탭 번호(버튼 순서: Normal, Fire, Nature, Water) → MagicElement
    // MagicElement는 Normal, Water, Fire, Grass 순서라 숫자 그대로 바꾸면 어긋나므로 이름으로 맞춤
    private static MagicElement TabToElement(int tab) => tab switch
    {
        1 => MagicElement.Fire,
        2 => MagicElement.Grass,   // Nature 탭 = 풀 속성
        3 => MagicElement.Water,
        _ => MagicElement.Normal,
    };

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
    // [변경] 현재 탭에 맞는 스펠 목록 (단계 → 이름 순)
    private List<SpellData> GetFiltered()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.SpellDatabase == null) return new List<SpellData>();

        IEnumerable<SpellData> list = gm.SpellDatabase.All.Where(s => s != null);
        if (!showAll) list = list.Where(s => s.elementType == currentElement);
        return list.OrderBy(s => s.tier).ThenBy(s => s.name).ToList();
    }

    // 슬롯에 채우기 (남는 슬롯은 비움)
    private void Refresh()
    {
        if (slots == null || slots.Length == 0) return;

        // [추가] 배웠는지 판단: 판 진행 중이면 RunState, 타이틀처럼 판이 없으면 기본 스펠만 배운 것으로
        RunState run = GameManager.Instance != null ? GameManager.Instance.Run : null;

        List<SpellData> list = GetFiltered();
        int start = currentPage * slots.Length;

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null) continue;

            int index = start + i;
            if (index < list.Count)
            {
                SpellData s = list[index];
                bool unlocked = revealAll                         // [추가] 확인용: 전부 공개
                                || (run != null ? run.IsUnlocked(s) : s.unlockedByDefault);
                slots[i].SetData(s, unlocked);   // [변경]
            }
            else
            {
                slots[i].SetEmpty();
            }
        }
    }
}