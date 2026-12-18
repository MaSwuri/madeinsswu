using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(CharacterController))]
public class BossController : MonoBehaviour
{
    [Header("보스 체력")]
    public float maxHp = 200f;
    public float currentHp;
    public bool showHpBar = true;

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

    private Image hpFillImage;
    private float hpFillFullWidth;
    private Vector2 hpFillStartPos;
    private float shownRatio = 1f;

    void Start()
    {
        controller = GetComponent<CharacterController>();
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

            sp.Init(shootDir, projectileSpeed, attackDamage, false, projectileLifeTime, transform, 0.35f);
        }
        else
        {
            PlayerHealth hp = player.GetComponentInParent<PlayerHealth>();
            if (hp != null) hp.TakeDamage(Mathf.RoundToInt(attackDamage));
        }
    }

    public void TakeDamage(float damage)
    {
        if (isDead) return;

        currentHp = Mathf.Max(0f, currentHp - damage);
        Debug.Log($"보스 피격! 남은 체력: {currentHp} / {maxHp}");

        if (hitFlashCoroutine != null) StopCoroutine(hitFlashCoroutine);
        hitFlashCoroutine = StartCoroutine(HitPunchRoutine());

        if (currentHp <= 0f)
        {
            StartCoroutine(DieRoutine());
        }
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
        Debug.Log("보스 처치!");
        UpdateHpBar(true);
        if (hpBarRoot != null) hpBarRoot.SetActive(false);

        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;

        yield return new WaitForSeconds(deathDelay);

        if (!string.IsNullOrEmpty(nextSceneOnDeath))
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SceneManager.LoadScene(nextSceneOnDeath);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    void OnDrawGizmosSelected()
    {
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
