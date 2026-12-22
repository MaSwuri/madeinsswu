using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(CharacterController))]
// [변경] ITargetable 구현: 몬스터처럼 조준점에 들어오면 타겟이 되고, SpellCaster의 스펠을 맞음
public class BossController : MonoBehaviour, ITargetable, IAimBounds
{
    [Header("보스 체력")]
    public float maxHp = 200f;
    public float currentHp;
    public bool showHpBar = true;

    [Header("점수 (데미지 비례)")]
    [Min(0f)] public float scorePerDamage = 5f; // 깎은 체력 1당 점수. 체력 200이면 처치까지 총 1000점 (0이면 점수 없음)

    [Header("HP바 UI")]
    public RectTransform hpFill;        // 줄어들 주황 바 (Image가 붙은 오브젝트)
    public GameObject hpBarRoot;        // HP바 전체 (보스가 죽으면 숨김, 비워도 됨)
    public TMP_Text hpText;             // "200 / 200" 글자 (비워도 됨)
    public float hpBarSmooth = 8f;      // 바가 줄어드는 부드러움 (클수록 빠름)

    [Header("추적 및 이동 (경사/중력 지원)")]
    public Transform player;
    public float chaseRange = 35f;      // 추적 시작 거리
    public float stopDistance = 4f;     // 플레이어와 유지할 최소 거리
    public float moveSpeed = 3.5f;
    public float turnSpeed = 6f;
    public float gravity = -19.6f;      // 경사면 밀착 및 낙하 중력

    [Header("맵 범위 제한 (Scene 뷰에서 테두리 확인)")]
    public bool useBoundary = true;
    public Transform boundaryCenter;                // 비워두면 보스 시작 위치를 중심으로 사용
    public Vector2 boundarySize = new Vector2(20f, 20f); // X(가로), Z(세로) 전체 폭

    [Header("공격 설정")]
    public bool useRangedAttack = true; // 체크: 원거리 탄 발사 / 해제: 근접 공격
    public float attackRange = 14f;     // 공격 사거리 (근접이면 4~5 추천)
    public float attackCooldown = 2.0f;
    public float attackDamage = 15f;

    [Header("원거리 투사체 (비워두면 빨간 구체 자동 생성)")]
    public GameObject projectilePrefab;
    public Transform firePoint;         // 비워두면 보스 앞쪽에서 발사
    public float projectileSpeed = 12f;
    public float projectileLifeTime = 4f;
    [Tooltip("투사체 이펙트 크기 배율 (판정에는 영향 없음). 1 = 프리팹 원본 크기")]
    [Min(0.01f)] public float projectileScale = 1f;
    [Tooltip("플레이어가 맞는 판정 반경(m). 땅·벽 충돌은 따로 작은 크기로 검사함")]
    [Min(0.05f)] public float projectileHitRadius = 5f;

    [Header("공격 사운드 (비워두면 소리 없음)")]
    public AudioClip fireSfx;           // 발사할 때
    public AudioClip hitSfx;            // 플레이어가 맞을 때
    [Range(0f, 1f)] public float attackSfxVolume = 1f; // 설정창 SFX 음량과 곱해짐

    [Header("피격 시 카메라 흔들림 (0이면 끔)")]
    [Min(0f)] public float hitShakeStrength = 0.12f;
    [Min(0f)] public float hitShakeDuration = 0.25f;

    // [추가] 스펠이 노릴 지점
    [Header("조준 (선택)")]
    [Tooltip("스펠이 노릴 지점 (가슴 등). 비우면 몸 충돌체(CharacterController)의 중심")]
    public Transform aimPointOverride;  // 보스 모델이 커서 충돌체 중심이 어색하면 빈 오브젝트를 넣음
    // [추가] 몬스터와 같은 몸 전체 상자 히트박스
    [Tooltip("몸 모델 크기 대비 조준 히트박스 배율. 1 = 몸 크기 그대로, 키울수록 조준이 쉬워짐")]
    [Min(0.1f)] public float hitboxScale = 1.2f;

    [Header("피격 연출 (선택)")]
    public Transform visualModel;       // 보스 3D 메시 자식을 연결하면 충돌체 크기를 건드리지 않음

    [Header("사망 처리")]
    public string nextSceneOnDeath = ""; // 예: "4_credit" (비워두면 제자리에서 삭제)
    public float deathDelay = 1.5f;

    private CharacterController controller;
    private Vector3 startPosition;
    private float verticalVelocity;
    private float attackTimer;
    private bool isDead;
    private Transform punchTarget;
    private Vector3 originalScale;
    private Coroutine hitFlashCoroutine;
    private AudioSource sfxSource;
    private int scoreGiven;             // 이 보스에게서 지금까지 준 점수
    private const float ProjectileWallRadius = 0.35f; // 투사체가 땅·벽에 부딪히는 반경 (크면 땅에 먼저 닿아 사라짐)

    private Image hpFillImage;
    private float hpFillFullWidth;
    private Vector2 hpFillStartPos;
    private float shownRatio = 1f;

    // [추가] ITargetable: 죽었는지 (AimTargeter·SpellCaster가 죽은 보스를 노리지 않게)
    public bool IsDead => isDead;

    // [추가] ITargetable: 조준·스펠이 노릴 몸 중심
    // - aimPointOverride가 있으면 그 위치
    // - 없으면 CharacterController(몸 충돌체)의 중심
    // - 죽어서 충돌체가 꺼졌으면 발밑에서 1.5 위
    public Vector3 AimPoint
    {
        get
        {
            if (aimPointOverride != null) return aimPointOverride.position;
            if (controller != null && controller.enabled) return controller.bounds.center;
            return transform.position + Vector3.up * 1.5f;
        }
    }

    // [추가] 조준 히트박스: 몸 모델(visualModel, 없으면 보스 전체)의 메시를 감싸는 상자 × hitboxScale
    // - 메시가 없으면 CharacterController, 그것도 꺼졌으면 AimPoint 주변 2m 상자
    // - 스펠이 날아가는 지점은 그대로 AimPoint (aimPointOverride → 충돌체 중심)
    private Renderer[] bodyRenderers;
    public Bounds AimBounds
    {
        get
        {
            if (bodyRenderers == null) CollectRenderers();
            bool has = false;
            Bounds b = default;
            foreach (Renderer r in bodyRenderers)
            {
                if (r == null || !r.enabled) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            if (!has)
            {
                b = (controller != null && controller.enabled)
                    ? controller.bounds
                    : new Bounds(AimPoint, Vector3.one * 2f);
            }
            b.extents *= hitboxScale;
            return b;
        }
    }

    // 몸 메시만 모으기 (파티클·HP바 UI 등은 제외)
    private void CollectRenderers()
    {
        Transform root = visualModel != null ? visualModel : transform;
        var list = new System.Collections.Generic.List<Renderer>();
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            if (r is MeshRenderer || r is SkinnedMeshRenderer) list.Add(r);
        bodyRenderers = list.ToArray();
    }

    // [추가] 켜질 때 조준 대상 목록에 등록, 꺼질 때(Destroy 포함) 해제 (Monster와 같은 방식)
    void OnEnable() => Targets.Register(this);
    void OnDisable() => Targets.Unregister(this);

    void Start()
    {
        controller = GetComponent<CharacterController>();
        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        startPosition = transform.position;
        currentHp = maxHp;
        attackTimer = attackCooldown;

        punchTarget = visualModel != null ? visualModel : transform;
        originalScale = punchTarget.localScale;

        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }

        if (hpFill != null)
        {
            hpFillImage = hpFill.GetComponent<Image>();
            hpFillFullWidth = hpFill.sizeDelta.x;
            hpFillStartPos = hpFill.anchoredPosition;
            if (hpBarRoot != null) hpBarRoot.SetActive(showHpBar);
        }
        UpdateHpBar(true);
    }

    // HP바 갱신: Image Type이 Filled면 Fill Amount로, 아니면 폭을 줄여서 (둥근 끝 유지, 왼쪽 끝 고정)
    void UpdateHpBar(bool instant)
    {
        float target = maxHp > 0f ? currentHp / maxHp : 0f;
        shownRatio = instant ? target : Mathf.Lerp(shownRatio, target, hpBarSmooth * Time.deltaTime);

        if (hpFill != null)
        {
            if (hpFillImage != null && hpFillImage.type == Image.Type.Filled)
            {
                hpFillImage.fillAmount = shownRatio;
            }
            else
            {
                float w = hpFillFullWidth * shownRatio;
                hpFill.sizeDelta = new Vector2(w, hpFill.sizeDelta.y);
                // 피벗 위치와 상관없이 왼쪽 끝이 제자리에 있도록 보정
                float shift = (hpFillFullWidth - w) * hpFill.pivot.x;
                hpFill.anchoredPosition = new Vector2(hpFillStartPos.x - shift, hpFillStartPos.y);
                hpFill.gameObject.SetActive(w > 0.5f);
            }
        }

        if (hpText != null)
            hpText.text = $"{Mathf.CeilToInt(currentHp)} / {Mathf.CeilToInt(maxHp)}";
    }

    void Update()
    {
        if (isDead) return;
        UpdateHpBar(false);

        // 경사면·바닥 밀착 중력 처리 (내리막에서 통통 튀는 현상 방지)
        if (controller.isGrounded)
        {
            if (verticalVelocity < 0f) verticalVelocity = -5f;
        }
        else
        {
            verticalVelocity += gravity * Time.deltaTime;
        }

        Vector3 desiredHorizontalMove = Vector3.zero;

        if (player != null)
        {
            Vector3 toPlayer = player.position - transform.position;
            Vector3 flatDir = new Vector3(toPlayer.x, 0f, toPlayer.z);
            float distance = flatDir.magnitude;

            if (distance <= chaseRange && flatDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(flatDir.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * Time.deltaTime);
            }

            if (distance <= chaseRange && distance > stopDistance)
            {
                desiredHorizontalMove = flatDir.normalized * moveSpeed * Time.deltaTime;
            }

            attackTimer -= Time.deltaTime;
            if (distance <= attackRange && attackTimer <= 0f)
            {
                PerformAttack();
                attackTimer = attackCooldown;
            }
        }

        // 지정된 맵 범위(X, Z) 안으로 수평 이동 제한
        if (useBoundary)
        {
            Vector3 center = boundaryCenter != null ? boundaryCenter.position : startPosition;
            float halfX = Mathf.Max(0.5f, boundarySize.x * 0.5f);
            float halfZ = Mathf.Max(0.5f, boundarySize.y * 0.5f);

            float targetX = Mathf.Clamp(transform.position.x + desiredHorizontalMove.x, center.x - halfX, center.x + halfX);
            float targetZ = Mathf.Clamp(transform.position.z + desiredHorizontalMove.z, center.z - halfZ, center.z + halfZ);

            desiredHorizontalMove.x = targetX - transform.position.x;
            desiredHorizontalMove.z = targetZ - transform.position.z;
        }

        Vector3 finalMove = desiredHorizontalMove + Vector3.up * verticalVelocity * Time.deltaTime;
        controller.Move(finalMove);
    }

    void PerformAttack()
    {
        if (useRangedAttack)
        {
            Vector3 spawnPos = firePoint != null
                ? firePoint.position
                : transform.position + Vector3.up * 1.5f + transform.forward * 1.2f;

            Vector3 targetPos = player.position + Vector3.up * 1.0f;
            Vector3 shootDir = (targetPos - spawnPos).normalized;

            GameObject proj;
            if (projectilePrefab != null)
            {
                proj = Instantiate(projectilePrefab, spawnPos, Quaternion.LookRotation(shootDir));
                EffectUtil.Scale(proj, projectileScale);
            }
            else
            {
                proj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                proj.transform.position = spawnPos;
                proj.transform.localScale = Vector3.one * 0.6f;
                Destroy(proj.GetComponent<Collider>());

                Renderer r = proj.GetComponent<Renderer>();
                if (r != null)
                {
                    if (r.material.HasProperty("_BaseColor"))
                        r.material.SetColor("_BaseColor", Color.red);
                    else
                        r.material.color = Color.red;
                }
            }

            SpellProjectile sp = proj.GetComponent<SpellProjectile>();
            if (sp == null) sp = proj.AddComponent<SpellProjectile>();

            sp.Init(shootDir, projectileSpeed, attackDamage, false, projectileLifeTime, transform, projectileHitRadius, ProjectileWallRadius);
            sp.SetHitFeedback(hitSfx, attackSfxVolume, hitShakeStrength, hitShakeDuration);

            if (fireSfx != null) sfxSource.PlayOneShot(fireSfx, attackSfxVolume * SettingsMenu.SfxVolume);
        }
        else
        {
            PlayerHealth hp = player.GetComponentInParent<PlayerHealth>();
            if (hp != null)
            {
                float hpBefore = hp.currentHp;
                hp.TakeDamage(Mathf.RoundToInt(attackDamage));
                if (hp.currentHp < hpBefore) PlayerCameraShake.Shake(hitShakeStrength, hitShakeDuration);
            }
        }
    }

    // [변경] IDamageable 형식: (데미지, 맞힌 스펠)
    // - SpellCaster가 TakeDamage(spell.baseDamage, spell)로 호출
    // - 기존 SpellProjectile의 TakeDamage(damage) 호출도 spell = null로 그대로 동작
    // - 보스는 속성이 없어서 spell은 쓰지 않음 (얻은 스펠의 데미지만 그대로 받음)
    public void TakeDamage(float damage, SpellData spell = null)
    {
        if (isDead) return;

        currentHp = Mathf.Max(0f, currentHp - damage);
        AddDamageScore();
        Debug.Log($"보스 피격! 남은 체력: {currentHp} / {maxHp}");

        if (hitFlashCoroutine != null) StopCoroutine(hitFlashCoroutine);
        hitFlashCoroutine = StartCoroutine(HitPunchRoutine());

        if (currentHp <= 0f)
        {
            StartCoroutine(DieRoutine());
        }
    }

    // 지금까지 깎은 체력에 비례해 점수를 더하고 "+점수" 팝업을 띄움
    // - 남은 체력보다 큰 데미지는 실제로 깎인 만큼만 점수가 됨
    // - 누적 점수와의 차이만 더해서, 소수점 데미지여도 총점이 어긋나지 않음
    private void AddDamageScore()
    {
        int gained = Mathf.RoundToInt((maxHp - currentHp) * scorePerDamage) - scoreGiven;
        if (gained <= 0) return;

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Run == null) return;

        scoreGiven += gained;
        gm.Run.AddScore(gained);
        ScorePopup.Spawn(GetScorePopupPosition(), gained, MagicElement.Normal);   // 보스는 속성이 없어 흰색
    }

    // 보스가 커서 머리 위는 화면 밖일 수 있음 → 카메라에서 본 몸 앞쪽, 조준 지점보다 살짝 위
    private Vector3 GetScorePopupPosition()
    {
        Camera cam = Camera.main;
        if (cam == null) return AimPoint;

        Vector3 camPos = cam.transform.position;
        Ray ray = new Ray(camPos, AimPoint - camPos);
        float dist = Vector3.Distance(camPos, AimPoint);
        if (AimBounds.IntersectRay(ray, out float front)) dist = front;
        dist = Mathf.Max(2f, dist);
        return ray.GetPoint(dist) + Vector3.up * dist * 0.1f;
    }

    private IEnumerator HitPunchRoutine()
    {
        punchTarget.localScale = originalScale * 1.06f;
        yield return new WaitForSeconds(0.08f);
        punchTarget.localScale = originalScale;
    }

    private IEnumerator DieRoutine()
    {
        isDead = true;

        // [추가] 죽는 순간 조준 대상에서 제외 (쓰러지는 동안 다시 조준되지 않게)
        Targets.Unregister(this);

        Debug.Log("보스 처치!");
        UpdateHpBar(true);
        if (hpBarRoot != null) hpBarRoot.SetActive(false);

        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;

        yield return new WaitForSeconds(deathDelay);
        GameEvents.RaiseStageCleared();   // 3_boss 끝 → 4_credit으로
    }

    void OnDrawGizmosSelected()
    {
        // [추가] 조준 히트박스(초록 상자)와 스펠이 노리는 지점(초록 점)
        Bounds hb = AimBounds;
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(hb.center, hb.size);
        Gizmos.DrawSphere(AimPoint, 0.2f);

        if (!useBoundary) return;

        Vector3 center = boundaryCenter != null
            ? boundaryCenter.position
            : (Application.isPlaying ? startPosition : transform.position);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(center, new Vector3(boundarySize.x, 6f, boundarySize.y));
    }

    // UI HP바(hpFill)를 연결하지 않았을 때만 예전 기본 HP바를 그림
    void OnGUI()
    {
        if (!showHpBar || isDead || hpFill != null) return;

        float width = 360f;
        float height = 22f;
        float x = (Screen.width - width) * 0.5f;
        float y = 24f;
        float ratio = maxHp > 0f ? currentHp / maxHp : 0f;

        GUI.Box(new Rect(x - 2, y - 2, width + 4, height + 4), "");
        Color prev = GUI.color;
        GUI.color = new Color(0.85f, 0.2f, 0.2f);
        GUI.DrawTexture(new Rect(x, y, width * ratio, height), Texture2D.whiteTexture);
        GUI.color = prev;

        GUIStyle labelStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold
        };
        GUI.Label(new Rect(x, y, width, height), $"BOSS  {Mathf.CeilToInt(currentHp)} / {Mathf.CeilToInt(maxHp)}", labelStyle);
    }
}