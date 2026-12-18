using System.Collections;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 스킬 테스트용 샌드백 더미
/// - 이동 없음, 공격 없음, 높은 체력, 피격 반응 및 데미지 확인용
/// - Capsule/Cube 등 Collider가 붙은 오브젝트에 추가해서 사용하세요.
/// </summary>
public class TestDummy : MonoBehaviour
{
    [Header("체력 설정")]
    [SerializeField] private float maxHp = 10000f;
    [SerializeField] private float currentHp;
    [SerializeField] private bool autoRefillOnZero = true; // 0 되면 자동 회복 (계속 테스트)
    [SerializeField] private bool enableRKeyReset = true;  // R 키로 체력·기록 초기화

    [Header("UI 및 로그 표시")]
    [SerializeField] private bool showHpBar = true;
    [SerializeField] private float hpBarHeightOffset = 2.5f;
    [SerializeField] private Vector2 hpBarSize = new Vector2(140f, 16f);
    [SerializeField] private bool showDebugLog = true;

    [Header("피격 깜빡임")]
    [SerializeField] private Color hitColor = Color.red;
    [SerializeField] private float hitFlashDuration = 0.1f;

    public float MaxHp => maxHp;
    public float CurrentHp => currentHp;

    private Renderer[] cachedRenderers;
    private MaterialPropertyBlock propBlock;
    private Coroutine flashCoroutine;
    private GUIStyle labelStyle;

    private float lastDamage;
    private float totalDamage;
    private int hitCount;
    private float lastHitTime = -999f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        currentHp = maxHp;
        cachedRenderers = GetComponentsInChildren<Renderer>();
        propBlock = new MaterialPropertyBlock();
    }

    private void Update()
    {
        if (!enableRKeyReset) return;

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            ResetDummy();
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.R))
            ResetDummy();
#endif
    }

    /// <summary>
    /// 투사체/스킬 충돌 시 호출하는 데미지 함수 (int, float 모두 전달 가능)
    /// </summary>
    public void TakeDamage(float damage)
    {
        if (damage <= 0f) return;

        currentHp = Mathf.Max(0f, currentHp - damage);
        lastDamage = damage;
        totalDamage += damage;
        hitCount++;
        lastHitTime = Time.time;

        if (showDebugLog)
            Debug.Log($"[TestDummy] {name} 피격! DMG: {damage} | 남은 HP: {currentHp}/{maxHp} | 누적: {totalDamage} ({hitCount}타)");

        if (cachedRenderers != null && cachedRenderers.Length > 0)
        {
            if (flashCoroutine != null) StopCoroutine(flashCoroutine);
            flashCoroutine = StartCoroutine(FlashRoutine());
        }

        if (currentHp <= 0f && autoRefillOnZero)
        {
            if (showDebugLog)
                Debug.Log($"[TestDummy] {name} 체력 0 도달 → 자동 회복 ({maxHp})");
            currentHp = maxHp;
        }
    }

    [ContextMenu("체력 및 데미지 기록 초기화")]
    public void ResetDummy()
    {
        currentHp = maxHp;
        lastDamage = 0f;
        totalDamage = 0f;
        hitCount = 0;
        lastHitTime = -999f;

        if (showDebugLog)
            Debug.Log($"[TestDummy] {name} 초기화 완료 (HP: {currentHp}/{maxHp})");
    }

    private IEnumerator FlashRoutine()
    {
        foreach (Renderer r in cachedRenderers)
        {
            if (r == null || r.sharedMaterial == null) continue;
            propBlock.Clear();
            if (r.sharedMaterial.HasProperty(BaseColorId))
                propBlock.SetColor(BaseColorId, hitColor);
            else if (r.sharedMaterial.HasProperty(ColorId))
                propBlock.SetColor(ColorId, hitColor);
            r.SetPropertyBlock(propBlock);
        }

        yield return new WaitForSeconds(hitFlashDuration);

        foreach (Renderer r in cachedRenderers)
        {
            if (r != null) r.SetPropertyBlock(null);
        }

        flashCoroutine = null;
    }

    private void OnDisable()
    {
        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }

        if (cachedRenderers == null) return;
        foreach (Renderer r in cachedRenderers)
        {
            if (r != null) r.SetPropertyBlock(null);
        }
    }

    private void OnGUI()
    {
        if (!showHpBar) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 worldPos = transform.position + Vector3.up * hpBarHeightOffset;
        Vector3 screenPos = cam.WorldToScreenPoint(worldPos);
        if (screenPos.z <= 0f) return;

        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                fontStyle = FontStyle.Bold
            };
            labelStyle.normal.textColor = Color.white;
        }

        float x = screenPos.x - hpBarSize.x * 0.5f;
        float y = Screen.height - screenPos.y - hpBarSize.y * 0.5f;

        Color prevColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.75f);
        GUI.DrawTexture(new Rect(x - 2f, y - 2f, hpBarSize.x + 4f, hpBarSize.y + 4f), Texture2D.whiteTexture);

        float ratio = maxHp > 0f ? Mathf.Clamp01(currentHp / maxHp) : 0f;
        GUI.color = new Color(0.95f, 0.25f, 0.25f, 1f);
        GUI.DrawTexture(new Rect(x, y, hpBarSize.x * ratio, hpBarSize.y), Texture2D.whiteTexture);
        GUI.color = prevColor;

        GUI.Label(new Rect(x, y - 1f, hpBarSize.x, hpBarSize.y + 2f), $"{currentHp:0} / {maxHp:0}", labelStyle);

        // 피격 후 2초 동안 마지막/누적 데미지 표시
        if (Time.time - lastHitTime <= 2f)
        {
            GUI.Label(
                new Rect(x - 40f, y - 20f, hpBarSize.x + 80f, 18f),
                $"DMG: {lastDamage:0.#}  (누적: {totalDamage:0.#} / {hitCount}타)",
                labelStyle
            );
        }
    }
}
