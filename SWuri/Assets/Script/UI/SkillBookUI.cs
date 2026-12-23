using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

// 스킬북: 슬롯 표시, 탭 필터, 페이지 넘김
// 탭 On Click → ShowAll() 또는 ShowCategory(0=Normal, 1=Fire, 2=Nature, 3=Water)  ※ 기존 버튼 연결 그대로
// [추가] 탭별 표시 슬롯 수 (Normal 3칸, 나머지 전체)
// [추가] 선택된 탭이 살짝 아래로 내려가는 연출
public class SkillBookUI : MonoBehaviour
{
    [SerializeField] private SkillSlotUI[] slots;   // Slot_0 ~ 순서대로
    [SerializeField] private int openCategory = 0;  // 열 때 보여 줄 탭 (0=Normal, 1=Fire, 2=Nature, 3=Water, -1=전체)
    [SerializeField] private bool revealAll = false;

    [Header("탭별 표시 슬롯 수")]
    [SerializeField] private int[] slotsPerTab = { 3, 9, 9, 9 };   // [추가] Normal, Fire, Nature, Water (0 이하 = 슬롯 전체)

    [Header("탭 눌림 연출")]
    [SerializeField] private RectTransform[] tabVisuals;            // [추가] Normal, Fire, Nature, Water 순서
    [SerializeField] private float pressedOffsetY = -10f;           // [추가] 내려가는 거리
    [SerializeField] private float tabMoveSpeed = 18f;              // [추가] 이동 속도

    [Header("Tier 제목·배경 (Normal 탭에서는 첫 번째 열만 표시)")]
    [SerializeField] private GameObject tierGroup;                  // [추가] TierGroup (자식 0 = 배경 3개, 자식 1 = 제목 3개)
    [SerializeField] private string normalTitle = "Normal";         // Normal 탭의 첫 번째 열 제목

    private bool showAll = true;
    private MagicElement currentElement = MagicElement.Normal;
    private int currentTab = -1;        // [추가] -1 = 전체 보기
    private int currentPage = 0;
    private Vector2[] tabBasePos;       // [추가] 탭 원래 위치
    private string tierOneTitle;        // 첫 번째 열의 원래 제목 ("Tier 1")

    // [추가] 탭 원래 위치 저장
    private void Awake()
    {
        if (tabVisuals == null) return;
        tabBasePos = new Vector2[tabVisuals.Length];
        for (int i = 0; i < tabVisuals.Length; i++)
            if (tabVisuals[i] != null) tabBasePos[i] = tabVisuals[i].anchoredPosition;
    }

    private void OnEnable()
    {
        GameEvents.SpellUnlocked += OnSpellUnlocked;
        if (openCategory < 0) ShowAll();
        else ShowCategory(openCategory);
        MoveTabs(1f);   // [추가] 열 때는 애니메이션 없이 바로 위치 맞춤
    }

    private void OnDisable()
    {
        GameEvents.SpellUnlocked -= OnSpellUnlocked;
    }

    private void OnValidate()
    {
        if (Application.isPlaying && isActiveAndEnabled) Refresh();
    }

    // [추가] 팝업 중 Time.timeScale = 0이어도 움직이도록 unscaled 사용
    private void Update() => MoveTabs(Time.unscaledDeltaTime * tabMoveSpeed);

    private void OnSpellUnlocked(SpellData spell) => Refresh();

    // ===== 탭 =====
    public void ShowAll()
    {
        showAll = true;
        currentTab = -1;        // [추가]
        currentPage = 0;
        UpdateTierGroup();
        Refresh();
    }

    public void ShowCategory(int category)
    {
        showAll = false;
        currentTab = category;  // [추가]
        currentElement = TabToElement(category);
        currentPage = 0;
        UpdateTierGroup();
        Refresh();
    }

    // 속성 탭: Tier 1~3 열 모두 표시 / Normal 탭: 첫 번째 열만 (제목은 normalTitle) / 전체 보기: 열과 맞지 않아 숨김
    private void UpdateTierGroup()
    {
        if (tierGroup == null) return;
        tierGroup.SetActive(!showAll);
        if (showAll) return;

        bool normal = currentElement == MagicElement.Normal;
        Transform root = tierGroup.transform;
        for (int g = 0; g < root.childCount; g++)              // 배경 묶음, 제목 묶음
        {
            Transform columns = root.GetChild(g);
            for (int c = 1; c < columns.childCount; c++)       // 두 번째 열부터는 Normal에서 숨김
                columns.GetChild(c).gameObject.SetActive(!normal);
        }

        // 첫 번째 열 제목
        TMP_Text title = tierGroup.GetComponentInChildren<TMP_Text>(true);
        if (title == null) return;
        if (tierOneTitle == null) tierOneTitle = title.text;
        title.text = normal ? normalTitle : tierOneTitle;
    }

    private static MagicElement TabToElement(int tab) => tab switch
    {
        1 => MagicElement.Fire,
        2 => MagicElement.Grass,   // Nature 탭 = 풀 속성
        3 => MagicElement.Water,
        _ => MagicElement.Normal,
    };

    // [추가] 선택된 탭만 pressedOffsetY만큼 내려감
    private void MoveTabs(float t)
    {
        if (tabVisuals == null || tabBasePos == null) return;
        for (int i = 0; i < tabVisuals.Length; i++)
        {
            if (tabVisuals[i] == null) continue;
            Vector2 target = tabBasePos[i] + (i == currentTab ? new Vector2(0f, pressedOffsetY) : Vector2.zero);
            tabVisuals[i].anchoredPosition = Vector2.Lerp(tabVisuals[i].anchoredPosition, target, t);
        }
    }

    // ===== 페이지 =====
    // [추가] 현재 탭에서 한 페이지에 보여 줄 슬롯 수
    private int PageSize
    {
        get
        {
            int max = slots.Length;
            if (showAll || slotsPerTab == null || currentTab < 0 || currentTab >= slotsPerTab.Length) return max;
            int n = slotsPerTab[currentTab];
            return n > 0 ? Mathf.Min(n, max) : max;
        }
    }

    public void NextPage()
    {
        if ((currentPage + 1) * PageSize < GetFiltered().Count)   // [변경] slots.Length → PageSize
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
    private List<SpellData> GetFiltered()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.SpellDatabase == null) return new List<SpellData>();

        IEnumerable<SpellData> list = gm.SpellDatabase.All.Where(s => s != null);
        if (!showAll) list = list.Where(s => s.elementType == currentElement);
        return list.OrderBy(s => s.tier).ThenBy(s => s.name).ToList();
    }

    private void Refresh()
    {
        if (slots == null || slots.Length == 0) return;

        GameManager gm = GameManager.Instance;
        RunState run = gm != null ? gm.Run : null;
        // 타이틀에서는 진행 중인 판이 없으므로 저장된 스펠을 보여줌
        List<SpellData> saved = run == null && gm != null ? gm.GetSavedSpells() : null;

        List<SpellData> list = GetFiltered();
        int pageSize = PageSize;                 // [추가]
        int start = currentPage * pageSize;      // [변경]

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null) continue;

            // [추가] 이 탭에서 안 쓰는 슬롯은 숨김 (Grid Layout에서도 빠짐)
            if (i >= pageSize)
            {
                slots[i].gameObject.SetActive(false);
                continue;
            }

            int index = start + i;
            if (index < list.Count)
            {
                SpellData s = list[index];
                bool unlocked = revealAll || (run != null ? run.IsUnlocked(s)
                    : s.unlockedByDefault || (saved != null && saved.Contains(s)));
                slots[i].SetData(s, unlocked);
            }
            else
            {
                slots[i].SetEmpty();
            }
        }
    }
}