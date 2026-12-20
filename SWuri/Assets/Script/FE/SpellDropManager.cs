using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

// 주문 하나의 정보 (Inspector에서 추가/수정)
[Serializable]
public class SpellEntry
{
    public string text = "불";          // 플레이어가 말할 단어/짧은 문장
    public string element = "불";       // 상성 속성 (불, 얼음, 바람 등)
    public string meaning = "fire";     // 뜻 (외국인 학습자용, 알림에 같이 표시)
    public bool unlockedAtStart = false; // 처음부터 쓸 수 있는 주문이면 체크
}

// 몬스터를 잡으면 확률적으로 주문 두루마리를 떨어뜨리고, 먹으면 주문을 해제(사용 가능)함
// 씬에 빈 오브젝트를 하나 만들어 붙이세요 (예: SpellDropManager)
public class SpellDropManager : MonoBehaviour
{
    public static SpellDropManager Instance { get; private set; }

    [Header("이 스테이지에서 해제할 수 있는 주문들")]
    public List<SpellEntry> spells = new List<SpellEntry>
    {
        new SpellEntry { text = "불",         element = "불",   meaning = "fire", unlockedAtStart = true },
        new SpellEntry { text = "얼음",       element = "얼음", meaning = "ice" },
        new SpellEntry { text = "바람",       element = "바람", meaning = "wind" },
        new SpellEntry { text = "불이 탄다",   element = "불",   meaning = "the fire burns" },
        new SpellEntry { text = "얼음이 언다", element = "얼음", meaning = "the ice freezes" },
        new SpellEntry { text = "바람이 분다", element = "바람", meaning = "the wind blows" },
    };

    [Header("드랍 확률")]
    [Range(0f, 1f)] public float dropChance = 0.3f; // 몬스터 1마리당 드랍 확률
    public int pityKills = 5;   // 이만큼 연속으로 안 나오면 다음 처치 때 무조건 드랍 (운 나쁜 사람 보호)

    [Header("두루마리 (비우면 노란 종이 모양을 자동으로 만듦)")]
    public GameObject scrollPrefab;
    public float popUpTime = 0.8f;  // 떨어진 뒤 둥실 떠 있는 시간
    public float flySpeed = 12f;    // 플레이어에게 날아오는 속도

    [Header("해제 알림 (TextMeshPro 글자를 연결, 비우면 기본 글자로 표시)")]
    public TMP_Text popupText;
    public float popupDuration = 2.5f;

    [Header("저장 (체크하면 게임을 껐다 켜도 해제 상태 유지)")]
    public bool saveProgress = false;

    // 다른 스크립트(음성 판정 등)에서 구독: 새 주문이 해제될 때 호출
    public static event Action<SpellEntry> OnSpellUnlocked;

    static readonly HashSet<string> unlocked = new HashSet<string>();
    readonly HashSet<string> reserved = new HashSet<string>(); // 날아오는 중인 두루마리의 주문 (중복 드랍 방지)
    int killsSinceDrop;

    string guiMessage;
    float guiMessageUntil;
    Coroutine popupRoutine;

    const string SaveKey = "UnlockedSpells";

    void Awake()
    {
        Instance = this;

        if (saveProgress)
        {
            string saved = PlayerPrefs.GetString(SaveKey, "");
            foreach (string s in saved.Split('|'))
                if (!string.IsNullOrEmpty(s)) unlocked.Add(s);
        }
        foreach (SpellEntry s in spells)
            if (s.unlockedAtStart) unlocked.Add(s.text);

        if (popupText != null) popupText.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // Monster가 죽을 때 호출
    public static void NotifyKilled(Vector3 position)
    {
        if (Instance != null) Instance.OnKilled(position);
    }

    void OnKilled(Vector3 position)
    {
        List<SpellEntry> locked = new List<SpellEntry>();
        foreach (SpellEntry s in spells)
            if (!unlocked.Contains(s.text) && !reserved.Contains(s.text)) locked.Add(s);
        if (locked.Count == 0) return; // 이 스테이지 주문을 다 모았으면 더 안 떨어뜨림

        killsSinceDrop++;
        bool drop = UnityEngine.Random.value < dropChance || killsSinceDrop >= pityKills;
        if (!drop) return;
        killsSinceDrop = 0;

        SpellEntry pick = locked[UnityEngine.Random.Range(0, locked.Count)];
        reserved.Add(pick.text);
        SpawnScroll(position, pick);
    }

    void SpawnScroll(Vector3 position, SpellEntry spell)
    {
        GameObject go = scrollPrefab != null ? Instantiate(scrollPrefab) : CreateDefaultScroll();
        go.transform.position = position;

        SpellScroll scroll = go.GetComponent<SpellScroll>();
        if (scroll == null) scroll = go.AddComponent<SpellScroll>();
        scroll.Init(spell, this, popUpTime, flySpeed);
    }

    GameObject CreateDefaultScroll()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "SpellScroll";
        go.transform.localScale = new Vector3(0.35f, 0.55f, 0.04f);
        Destroy(go.GetComponent<Collider>());

        Renderer r = go.GetComponent<Renderer>();
        Color yellow = new Color(1f, 0.85f, 0.2f);
        if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", yellow);
        else r.material.color = yellow;
        if (r.material.HasProperty("_EmissionColor"))
        {
            r.material.EnableKeyword("_EMISSION");
            r.material.SetColor("_EmissionColor", yellow * 0.6f);
        }
        return go;
    }

    // SpellScroll이 플레이어에게 도착하면 호출
    public void Collect(SpellEntry spell)
    {
        reserved.Remove(spell.text);
        if (!unlocked.Add(spell.text)) return;

        if (saveProgress)
        {
            PlayerPrefs.SetString(SaveKey, string.Join("|", unlocked));
            PlayerPrefs.Save();
        }

        Debug.Log($"[Spell] 새 주문 해제: {spell.text} ({spell.meaning})");
        OnSpellUnlocked?.Invoke(spell);
        ShowPopup($"새 주문 해제!\n「{spell.text}」  {spell.meaning}");
    }

    // ---------- 다른 스크립트에서 쓰는 함수들 ----------

    // 이 주문을 쓸 수 있는지 (음성 판정에서 확인용)
    public static bool IsUnlocked(string text) => unlocked.Contains(text);

    // 지금 쓸 수 있는 주문 목록 (음성 판정 후보로 사용)
    public static List<string> GetUnlockedSpells() => new List<string>(unlocked);

    // 처음부터 다시 (테스트용)
    public static void ResetAll()
    {
        unlocked.Clear();
        PlayerPrefs.DeleteKey(SaveKey);
    }

    // ---------- 알림 ----------

    void ShowPopup(string message)
    {
        if (popupText != null)
        {
            if (popupRoutine != null) StopCoroutine(popupRoutine);
            popupRoutine = StartCoroutine(PopupRoutine(message));
        }
        else
        {
            guiMessage = message;
            guiMessageUntil = Time.time + popupDuration;
        }
    }

    IEnumerator PopupRoutine(string message)
    {
        popupText.text = message;
        popupText.gameObject.SetActive(true);
        popupText.alpha = 1f;
        yield return new WaitForSeconds(popupDuration - 0.5f);

        float t = 0f;
        while (t < 0.5f)
        {
            t += Time.deltaTime;
            popupText.alpha = 1f - t / 0.5f;
            yield return null;
        }
        popupText.gameObject.SetActive(false);
    }

    void OnGUI()
    {
        if (popupText != null || string.IsNullOrEmpty(guiMessage) || Time.time > guiMessageUntil) return;

        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            fontSize = Mathf.RoundToInt(Screen.height * 0.035f),
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold
        };
        float w = Screen.width * 0.4f, h = Screen.height * 0.14f;
        GUI.Box(new Rect((Screen.width - w) / 2f, Screen.height * 0.25f, w, h), guiMessage, style);
    }
}
