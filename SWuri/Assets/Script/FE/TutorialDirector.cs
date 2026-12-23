using System.Collections;
using TMPro;
using UnityEngine;

// 1_mob 튜토리얼: 말하기 → 첫 스펠 → 몬스터 2마리 → 도감 → 본 게임 시작
// - 게임을 멈추지 않는 안내창이라, 안내를 보면서 바로 주문을 말할 수 있음
// - 진행 중에는 제한 시간(MobStageDirector)과 자동 소환(MonsterSpawner)을 멈춰 둠
// - skipKey(Enter)로 언제든 건너뛰기. '다시 하기'로 같은 판을 이어가면 나오지 않음
// - 안내창 모양은 1_mob 씬 Canvas > Tutorial > Panel의 Image에서 바꿈
public class TutorialDirector : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] private MobStageDirector director;
    [SerializeField] private MonsterSpawner spawner;
    [SerializeField] private GameObject panel;            // 안내창 (배경 Image)
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text bodyText;
    [SerializeField] private TMP_Text skipText;

    [Header("연습할 기본 스펠 (첫 번째가 처음 배우는 스펠)")]
    [SerializeField] private SpellData[] practiceSpells;

    [Header("설정")]
    [SerializeField] private bool playTutorial = true;    // 끄면 바로 본 게임 시작
    [SerializeField] private KeyCode skipKey = KeyCode.Return;
    [SerializeField] private string spellColor = "#D9480F";   // 안내 문구에서 스펠 이름 색
    [SerializeField, Min(0f)] private float praiseTime = 1f;
    [SerializeField, Min(1f)] private float bookWaitTime = 8f;  // 도감을 안 열어도 이 시간이 지나면 넘어감

    [Header("튜토리얼 몬스터 위치 (정면 기준)")]
    [SerializeField] private float spawnArc = 40f;
    [SerializeField] private float spawnMinDistance = 9f;
    [SerializeField] private float spawnMaxDistance = 12f;

    private const int StepCount = 5;

    private static RunState finishedRun;   // 튜토리얼을 이미 끝낸 판 (다시 하기 때 생략용)

    private bool running;
    private string body = "";
    private SpellData lastCast;            // 이번 단계에서 마지막으로 시전한 스펠
    private bool bookOpened;
    private Monster monster;
    private float offlineTime;

    private static bool IsPlaying => GameManager.Instance == null || GameManager.Instance.IsPlaying;

    private void Awake()
    {
        RunState run = GameManager.Instance != null ? GameManager.Instance.Run : null;
        bool alreadyDone = run != null && run == finishedRun;

        running = playTutorial && !alreadyDone && director != null && spawner != null && panel != null && bodyText != null;
        if (panel != null) panel.SetActive(false);
        if (!running) return;

        director.enabled = false;   // 제한 시간·클리어 판정 멈춤
        spawner.Paused = true;      // 자동 소환 멈춤
    }

    private void OnEnable() => GameEvents.SpellCast += OnSpellCast;
    private void OnDisable() => GameEvents.SpellCast -= OnSpellCast;

    private void Start()
    {
        if (!running) return;
        if (skipText != null) skipText.text = skipKey == KeyCode.Return ? "[Enter] Skip" : $"[{skipKey}] Skip";
        StartCoroutine(Steps());
    }

    private void Update()
    {
        if (!running) return;

        // 도감·설정창이 열려 있거나 로딩 중이면 안내창을 숨김
        panel.SetActive(IsPlaying);
        if (!IsPlaying)
        {
            if (UIManager.Instance != null && UIManager.Instance.IsAnyOpen) bookOpened = true;
            return;
        }

        if (Input.GetKeyDown(skipKey)) { Finish(); return; }

        // 음성 서버가 3초 넘게 연결되지 않으면 안내 (튜토리얼에서 막히지 않게)
        bool online = VoiceService.Instance != null && VoiceService.Instance.IsConnected;
        offlineTime = online ? 0f : offlineTime + Time.deltaTime;
        string notice = VoiceServerLauncher.IsStarting ? "<color=#666666>Loading voice...</color>" : "<color=#C92A2A>Voice server not connected</color>";
        bodyText.text = offlineTime > 3f ? $"{body}\n<size=70%>{notice}</size>" : body;
    }

    private void OnSpellCast(SpellData spell, float power) => lastCast = spell;

    // ===== 진행 =====
    private IEnumerator Steps()
    {
        yield return new WaitUntil(() => IsPlaying);
        yield return new WaitForSeconds(0.5f);

        // 1. 말하기 조작
        Show(1, "Hold <b>Right Click</b> and speak!");
        lastCast = null;
        yield return new WaitUntil(() => lastCast != null || (VoiceService.Instance != null && VoiceService.Instance.IsListening));
        yield return new WaitUntil(() => VoiceService.Instance == null || !VoiceService.Instance.IsListening);

        // 2. 첫 스펠
        SpellData first = Spell(0);
        if (first != null && lastCast != first)
        {
            Show(2, $"Hold <b>Right Click</b> and say\n{Name(first)}");
            yield return new WaitUntil(() => lastCast == first);
        }
        yield return Praise("Great!");

        // 3. 첫 번째 몬스터
        Show(3, $"Aim at the monster and cast!\n{Name(first)}");
        yield return Fight();
        yield return Praise("Nice shot!");

        // 4. 두 번째 몬스터: 다른 스펠
        string others = Name(Spell(1));
        if (Spell(2) != null) others += "  or  " + Name(Spell(2));
        Show(4, $"Try another spell!\n{others}");
        yield return Fight();
        yield return Praise("Well done!");

        // 5. 도감
        Show(5, "Press <b>Tab</b> to see your spell book");
        bookOpened = false;
        for (float t = 0f; t < bookWaitTime && !bookOpened; t += Time.deltaTime) yield return null;
        yield return new WaitUntil(() => IsPlaying);

        titleText.text = "START!";
        body = $"Get <b>{director.TargetScore}</b> points in <b>{Mathf.RoundToInt(director.TimeLimit)}</b> seconds!";
        yield return new WaitForSeconds(2.5f);
        Finish();
    }

    // 몬스터 한 마리를 소환하고 처치할 때까지 기다림
    private IEnumerator Fight()
    {
        monster = null;
        for (int i = 0; i < 20 && monster == null; i++)
        {
            monster = spawner.SpawnTutorialMonster(spawnArc, spawnMinDistance, spawnMaxDistance);
            if (monster == null) yield return new WaitForSeconds(0.2f);
        }
        if (monster == null)
        {
            Debug.LogWarning("[TutorialDirector] 몬스터를 놓을 자리를 찾지 못해 이 단계를 건너뜁니다.", this);
            yield break;
        }
        yield return new WaitUntil(() => monster == null || monster.IsDead);
    }

    private IEnumerator Praise(string text)
    {
        body = $"<b>{text}</b>";
        yield return new WaitForSeconds(praiseTime);
    }

    private void Finish()
    {
        if (!running) return;
        running = false;
        StopAllCoroutines();
        if (GameManager.Instance != null) finishedRun = GameManager.Instance.Run;

        if (monster != null && !monster.IsDead) Destroy(monster.gameObject);   // 건너뛰었을 때 남은 연습용 몬스터
        panel.SetActive(false);
        spawner.Paused = false;
        director.enabled = true;
    }

    // ===== 표시 =====
    private void Show(int step, string text)
    {
        if (titleText != null) titleText.text = $"TUTORIAL {step}/{StepCount}";
        body = text;
    }

    private SpellData Spell(int i) => practiceSpells != null && i < practiceSpells.Length ? practiceSpells[i] : null;

    // "반짝반짝 (banjjakbanjjak)"
    private string Name(SpellData s) =>
        s == null ? "" : $"<b><color={spellColor}>{s.spellName}</color></b> ({(s.pronunciation ?? "").Trim()})";
}
