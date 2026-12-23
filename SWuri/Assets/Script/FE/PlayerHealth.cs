using UnityEngine;

public class PlayerHealth : MonoBehaviour, IDamageable
{
    // 몬스터·보스가 Find 없이 플레이어를 찾는 통로
    public static PlayerHealth Current { get; private set; }

    [Header("플레이어 체력")]
    public float maxHp = 100f;
    public float currentHp;
    public float invincibleDuration = 0.6f; // 피격 직후 연속 피해 방지(초)
    public bool showHpBar = false;          // 디버그용 HP바

    [Header("기본 피격 카메라 흔들림 (일반 몬스터 등, 0이면 끔)")]
    // 보스 공격은 BossController의 hitShakeStrength / hitShakeDuration(더 셈)을 사용
    [Min(0f)] public float hitShakeStrength = 0.05f;
    [Min(0f)] public float hitShakeDuration = 0.2f;

    public event System.Action<float, float> OnHealthChanged; // HUD용 (현재, 최대)
    public event System.Action OnDied;

    public bool IsDead => isDead;

    private float invincibleTimer;
    private bool isDead;

    void Awake() => currentHp = maxHp;
    void OnEnable() => Current = this;
    void OnDisable() { if (Current == this) Current = null; }
    void Start() => OnHealthChanged?.Invoke(currentHp, maxHp); // HUD 초기값

    void Update()
    {
        if (invincibleTimer > 0f) invincibleTimer -= Time.deltaTime;
    }

    public void TakeDamage(float damage, SpellData spell = null)
    {
        if (isDead || invincibleTimer > 0f) return;
        // 컷신(배 탑승 등)·일시정지 중에는 맞지 않음
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;

        currentHp = Mathf.Max(0f, currentHp - damage);
        PlayerCameraShake.Shake(hitShakeStrength, hitShakeDuration);
        invincibleTimer = invincibleDuration;
        OnHealthChanged?.Invoke(currentHp, maxHp);

        if (currentHp <= 0f)
        {
            isDead = true;
            OnDied?.Invoke();               // 플레이어 내부용 (쓰러지는 연출 등)
            GameEvents.RaisePlayerDied();   // 게임 전체에 알림 → GameManager가 게임오버
        }
    }


    // 테스트용: Play 중 Inspector에서 컴포넌트 우클릭 → "Test Damage 10"
    [ContextMenu("Test Damage 10")]
    private void TestDamage() => TakeDamage(10f);

    void OnGUI()
    {
        if (!showHpBar) return;

        // 해상도가 달라도 화면에서 같은 크기로 보이게 (1080p 기준)
        float ui = Screen.height / 1080f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(ui, ui, 1f));

        float width = 220f;
        float height = 20f;
        float x = (Screen.width / ui - width) * 0.5f;   // 화면 아래 가운데
        float y = 1080f - 44f;
        float ratio = maxHp > 0f ? currentHp / maxHp : 0f;

        GUI.Box(new Rect(x - 2, y - 2, width + 4, height + 4), "");
        Color prev = GUI.color;
        GUI.color = new Color(0.2f, 0.78f, 0.35f);
        GUI.DrawTexture(new Rect(x, y, width * ratio, height), Texture2D.whiteTexture);
        GUI.color = prev;

        GUIStyle labelStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold
        };
        GUI.Label(new Rect(x, y, width, height), $"HP  {Mathf.CeilToInt(currentHp)} / {Mathf.CeilToInt(maxHp)}", labelStyle);
    }
}
