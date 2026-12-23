using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// 몬스터: NavMesh(길찾기)로 나무·집·바위를 피해서 플레이어에게 다가오고,
// 가까워지면 공격, 체력이 0이 되면 사라지며 드랍
// [변경] IDamageable 구현: 스펠·투사체가 Monster인지 Boss인지 몰라도 IDamageable로 데미지를 줄 수 있음
public class Monster : MonoBehaviour, ITargetable, IAimBounds
{
    [Header("능력치")]
    public int maxHp = 3;
    public float moveSpeed = 1.5f;
    public float attackRange = 1.5f;
    public float attackCooldown = 1.5f;
    public int attackDamage = 1;

    [Header("속성 (스펠 상성: 물 → 불 → 풀 → 물)")]
    public MagicElement element = MagicElement.Normal;

    [Header("공격 대상: 플레이어")]
    public float targetRadius = 0.5f;     // 플레이어 몸 반지름 (몬스터가 너무 파고들면 키우기)
    public string stopAtObject = "Boat";  // 이 이름의 오브젝트(보트) 앞에서 멈춤. 비우면 플레이어 앞에서 멈춤
    public float stopGap = 0.5f;          // 보트 가장자리에서 얼마나 떨어져서 멈출지

    [Header("애니메이션 상태 이름 (Animator 창의 상태 이름과 똑같이)")]
    public string idleState = "idle";
    public string walkState = "walk";
    public string attackState = "gesture-negative";
    public float attackAnimTime = 0.8f; // 공격 동작이 보이는 시간

    [Header("날아다니는 몬스터 (벌 등은 체크)")]
    public bool flying = false;
    public float flyHeight = 1.5f;   // 바닥에서 얼마나 떠서 날지
    public float bobAmount = 0.25f;  // 위아래로 둥실거리는 폭
    public float bobSpeed = 3f;      // 둥실거리는 속도

    [Header("살랑살랑 (물고기처럼 좌우로 흔들며 다가오기)")]
    public bool wiggle = false;
    public float wiggleAngle = 20f;   // 몸을 좌우로 트는 각도
    public float wiggleSpeed = 6f;    // 흔드는 속도
    public float swayAmount = 0.3f;   // 경로 자체를 S자로 움직이는 폭 (0이면 몸만 흔듦)

    [Header("길찾기 몸 크기 (공룡처럼 큰 몬스터는 키우기)")]
    public float bodyRadius = 0.5f;
    public float wander = 0.6f;       // 직진 모드에서 좌우로 살짝 흔들리며 걷는 폭 (0이면 일직선)
    public bool useNavMesh = false;  // 끄면(기본) 길찾기 없이 플레이어 앞으로 곧장 걸어옴
    public float approachSpread = 45f; // 플레이어 앞쪽 몇 도 범위로 흩어져서 다가올지 (0이면 정면 한 점으로 모임)
    public bool avoidOthers = false; // 체크하면 몬스터끼리 비켜감 (여럿이 몰리면 덜덜 떨 수 있음)

    [Header("걷는 느낌 (애니메이션이 없거나 약해도 뒤뚱뒤뚱 걷게)")]
    public float stepBounce = 0.08f;  // 걸을 때 위아래로 통통 튀는 높이 (0이면 끔)
    public float stepTilt = 6f;       // 걸을 때 좌우로 뒤뚱거리는 각도 (0이면 끔)
    public float stepSpeed = 9f;      // 걸음 빠르기

    [Header("눈사람처럼 맵에 붙어 있는 물체 피하기")]
    public float maxStepUp = 0.6f;    // 이보다 갑자기 높아지는 곳(눈사람 등)은 밟고 올라가지 않음
    public float avoidRadius = 1.5f;  // 태그가 'Avoid'인 빈 오브젝트 주변 이 반경은 돌아서 지나감

    [Header("조준 히트박스 (몸 모델 전체 크기 기준)")]
    [Tooltip("몸 모델 크기 대비 히트박스 배율. 1 = 몸 크기 그대로, 키울수록 조준이 쉬워짐")]
    [Min(0.1f)] public float hitboxScale = 1.2f;

    [Header("피격 반응 (맞고 살아 있을 때)")]
    [Min(0f)] public float hitStunTime = 0.3f;        // 맞으면 이동·공격을 멈추는 시간(초). 0이면 안 멈춤
    [Min(0f)] public float knockbackDistance = 0.5f;  // 플레이어 반대쪽으로 밀려나는 거리(m). 0이면 안 밀림
    [Range(0f, 0.5f)] public float squashAmount = 0.15f; // 찌그러지는 정도 (0.15 = 옆으로 15% 넓어지고 위아래로 15% 납작)

    [Header("처치 시 드랍 (낱말 두루마리 프리팹, 없으면 비워두기)")]
    public GameObject dropPrefab;

    // 튜토리얼 몬스터: 플레이어에게 데미지를 주지 않고, 처치해도 점수·드랍이 없음 (TutorialDirector가 켬)
    [HideInInspector] public bool isTutorial;

    Transform target;
    Animator anim;
    NavMeshAgent agent;
    int hp;
    float lastAttackTime = -99f;
    float nextRepath;
    string currentState;
    bool dead;

    // [추가] IDamageable의 '죽었는지' 확인용.
    // StageDirector가 남은 몬스터를 정리할 때, 이미 쓰러지는 중인 몬스터를 건너뛰는 데 씀
    public bool IsDead => dead;
    // [추가] 마지막 일격을 넣은 스펠 (점수 계산용). 스펠 없이 죽으면(정리·디버그 즉사) null
    public SpellData KilledBy { get; private set; }
    // [추가] 조준점·스펠이 노릴 몸 중심
    // - 콜라이더 중심을 써서 벌(공중)·공룡(대형)처럼 크기가 달라도 몸 가운데를 노림
    // - 시작 전이거나 죽어서 콜라이더가 꺼졌으면 발밑에서 0.5 위
    // [변경] 콜라이더 중심이 발밑에 있는 프리팹이 많아서, 몸 모델(Renderer) 전체 상자의 중심을 노림
    Collider bodyCollider;
    Renderer[] bodyRenderers;
    public Vector3 AimPoint => AimBounds.center;

    // [추가] 조준 히트박스: 몸 모델 전체를 감싸는 상자 × hitboxScale
    // - Renderer가 없으면 콜라이더, 그것도 없으면 발밑 0.5 위의 1m 상자
    public Bounds AimBounds
    {
        get
        {
            if (bodyRenderers == null) CollectRenderers();   // 에디터(플레이 전) 기즈모에서도 쓰려고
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
                b = (bodyCollider != null && bodyCollider.enabled)
                    ? bodyCollider.bounds
                    : new Bounds(transform.position + Vector3.up * 0.5f, Vector3.one);
            }
            b.extents *= hitboxScale;
            return b;
        }
    }

    // 몸 모델 Renderer 모으기 (파티클 등은 빼고 메시만). Start 전에도 조준될 수 있어서 Awake에서
    void Awake() => CollectRenderers();
    void CollectRenderers()
    {
        var list = new System.Collections.Generic.List<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            if (r is MeshRenderer || r is SkinnedMeshRenderer) list.Add(r);
        bodyRenderers = list.ToArray();
    }

    // [추가] 켜질 때 조준 대상 목록에 등록, 꺼질 때(Destroy 포함) 해제
    void OnEnable() => Targets.Register(this);
    void OnDisable() => Targets.Unregister(this);

    Vector3 baseScale;
    Quaternion facing;
    float bobOffset;
    float lastSway;
    bool inAttackMode;
    float stuckTime;
    float approachAngle;
    Vector3 approachDir = Vector3.forward;
    float stepPhase;
    float stepWeight; // 걷는 중이면 1, 멈추면 0으로 부드럽게
    float lastBounce;
    float stunTimer;            // 남은 경직 시간
    Vector3 knockDir;           // 밀려나는 방향
    float knockMoved;           // 이번 피격으로 지금까지 밀려난 거리
    Coroutine squashRoutine;

    void Start()
    {
        hp = maxHp;
        bobOffset = Random.Range(0f, 10f); // 여러 마리가 똑같이 움직이지 않게
        facing = transform.rotation;
        baseScale = transform.localScale;

        // 몬스터 콜라이더는 전부 트리거로: 플레이어나 다른 몬스터를 밀지 않게
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.isTrigger = true;
        // [추가] 조준용 몸 콜라이더 저장 (몬스터 프리팹마다 콜라이더 1개)
        bodyCollider = GetComponentInChildren<Collider>();

        anim = GetComponentInChildren<Animator>();
        if (anim != null) anim.applyRootMotion = false;

        FindTarget();

        approachAngle = Random.Range(-approachSpread, approachSpread); // 각자 다른 자리로 다가오기
        if (target != null)
        {
            Vector3 d = transform.position - target.position; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) approachDir = d.normalized;
        }
        SetupAgent();
        Play(walkState);
    }

    void SetupAgent()
    {
        // 소환된 자리에서 가장 가까운 NavMesh 위로 옮기기
        Rigidbody rb0 = GetComponent<Rigidbody>();
        if (rb0 != null) { rb0.isKinematic = true; rb0.useGravity = false; }

        // 길찾기를 안 쓰면 그냥 직진 모드
        if (!useNavMesh)
        {
            NavMeshAgent a0 = GetComponent<NavMeshAgent>();
            if (a0 != null) a0.enabled = false;
            agent = null;
            SnapToGround();
            return;
        }

        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
        {
            transform.position = hit.position;
        }
        else
        {
            // NavMesh가 없으면 길찾기 없이 직진 모드로 (제자리에 멈추지 않게)
            Debug.LogWarning($"[Monster] {name} 근처에 NavMesh가 없어서 직진 모드로 움직여요. NavMesh를 다시 Bake하면 길찾기를 써요.");
            NavMeshAgent a = GetComponent<NavMeshAgent>();
            if (a != null) a.enabled = false;
            agent = null;
            return;
        }

        // Rigidbody가 있으면 NavMesh와 서로 위치를 당겨서 떨림 → 물리 끄기
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }

        agent = GetComponent<NavMeshAgent>();
        if (agent == null) agent = gameObject.AddComponent<NavMeshAgent>();

        agent.speed = moveSpeed;
        agent.acceleration = 12f;
        agent.angularSpeed = 0f;
        agent.radius = bodyRadius;
        agent.stoppingDistance = attackRange + bodyRadius;
        agent.updateRotation = false; // 회전은 이 스크립트가 직접 (살랑살랑 때문에)
        agent.autoBraking = true;
        agent.baseOffset = flying ? flyHeight : 0f;
        agent.avoidancePriority = Random.Range(30, 70); // 몬스터끼리 서로 비켜가기
        agent.obstacleAvoidanceType = avoidOthers ? ObstacleAvoidanceType.HighQualityObstacleAvoidance : ObstacleAvoidanceType.NoObstacleAvoidance;
    }

    void Update()
    {
        if (dead) return;
        if (stunTimer > 0f) { StunUpdate(); return; }   // 맞은 직후: 밀려나며 멈춤
        if (target == null) { FindTarget(); if (target == null) return; }
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) { FallbackUpdate(); return; }

        // 날아다니는 몬스터는 높이를 둥실둥실
        if (flying)
            agent.baseOffset = flyHeight + Mathf.Sin(Time.time * bobSpeed + bobOffset) * bobAmount;

        Vector3 toPlayer = target.position - transform.position;
        toPlayer.y = 0f;
        float dist = toPlayer.magnitude;
        float reach = attackRange + bodyRadius + targetRadius; // 내 몸집 + 대상 몸집만큼 떨어져서 공격

        // 공격 상태 전환에 여유를 둬서 '멈췄다 갔다'를 반복하며 떨지 않게
        if (!inAttackMode && dist <= reach) inAttackMode = true;
        else if (inAttackMode && dist > reach + 0.8f) inAttackMode = false;

        bool attacking = Time.time - lastAttackTime < attackAnimTime;

        if (!inAttackMode)
        {
            // 추적
            agent.isStopped = attacking;
            if (!attacking && Time.time >= nextRepath)
            {
                bool ok = agent.SetDestination(ApproachPoint());
                nextRepath = Time.time + 0.25f;
                if (!ok) { SwitchToDirectMode("플레이어까지 가는 길이 없어요"); return; }
            }

            // 길찾기로 못 움직이고 2초 넘게 제자리면 직진 모드로 전환
            if (!attacking && !agent.pathPending && agent.velocity.sqrMagnitude < 0.01f)
            {
                stuckTime += Time.deltaTime;
                if (stuckTime > 2f) { SwitchToDirectMode("길찾기로 움직이지 못해요"); return; }
            }
            else stuckTime = 0f;

            // S자로 좌우 흔들며 이동
            if (wiggle && swayAmount > 0f && agent.velocity.sqrMagnitude > 0.1f)
            {
                float sway = Mathf.Sin(Time.time * wiggleSpeed * 0.5f + bobOffset) * swayAmount;
                Vector3 side = Vector3.Cross(Vector3.up, agent.velocity.normalized);
                agent.Move(side * (sway - lastSway));
                lastSway = sway;
            }

            // 바라보는 방향: 충분히 움직일 때만 이동 방향을 따라감 (작은 흔들림 무시)
            Vector3 v = agent.desiredVelocity; v.y = 0f;
            if (v.sqrMagnitude > 0.2f) TurnTowards(v, 5f);

            // 애니메이션: 실제 속도로 판단 (깜빡임 방지 여유값)
            float speed = agent.velocity.magnitude;
            if (!attacking)
            {
                if (speed > 0.25f) Play(walkState);
                else if (speed < 0.1f) Play(idleState);
            }
        }
        else
        {
            // 공격: 제자리에 서서 플레이어 바라보기
            agent.isStopped = true;
            agent.ResetPath();
            TurnTowards(toPlayer, 6f);

            if (Time.time - lastAttackTime >= attackCooldown)
            {
                lastAttackTime = Time.time;
                Play(attackState, true);
                // [변경] SendMessage 대신 PlayerHealth.Current로 직접 데미지
                // - 문자열로 함수를 찾지 않아서 오타·이름 변경 시 컴파일 에러로 바로 알 수 있음
                // - 플레이어가 없거나(테스트 씬) 꺼져 있으면 Current가 null이라 아무 일도 안 함
                if (!isTutorial && PlayerHealth.Current != null) PlayerHealth.Current.TakeDamage(attackDamage);
            }
            else if (!attacking)
            {
                Play(idleState);
            }
        }
    }

    // 플레이어 앞쪽, 몬스터마다 다른 각도의 자리 (벽에 붙어 한 줄로 오지 않게)
    Vector3 ApproachPoint()
    {
        // 기준: 플레이어에서 '이 몬스터가 처음 나타난 쪽' 방향 (정면 계산에 의존하지 않음)
        Vector3 dir = Quaternion.Euler(0f, approachAngle, 0f) * approachDir;
        Vector3 p = target.position + dir * (attackRange + bodyRadius + targetRadius) * 0.8f;
        if (NavMesh.SamplePosition(p, out NavMeshHit hit, 8f, NavMesh.AllAreas)) return hit.position;
        // 플레이어가 보트/물 위처럼 NavMesh 밖에 있으면, 가장 가까운 길 위 지점으로
        if (NavMesh.SamplePosition(target.position, out NavMeshHit hit2, 20f, NavMesh.AllAreas)) return hit2.position;
        return target.position;
    }

    // 보트(stopAtObject) 콜라이더 가장자리까지의 수평 거리. 보트가 없으면 -1
    Collider[] boatColliders;
    bool boatSearched;
    float DistanceToBoat()
    {
        if (!boatSearched)
        {
            boatSearched = true;
            if (!string.IsNullOrEmpty(stopAtObject))
            {
                GameObject b = GameObject.Find(stopAtObject);
                if (b == null) Debug.LogWarning($"[Monster] '{stopAtObject}' 오브젝트를 못 찾아서 플레이어 앞에서 멈춰요.");
                else
                {
                    boatColliders = b.GetComponentsInChildren<Collider>();
                    if (boatColliders.Length == 0)
                        Debug.LogWarning($"[Monster] '{stopAtObject}'에 Collider가 없어서 플레이어 앞에서 멈춰요. 보트에 Box Collider를 붙여주세요.");
                }
            }
        }
        if (boatColliders == null || boatColliders.Length == 0) return -1f;

        // 보트 콜라이더들을 감싸는 상자(bounds)로 계산 (가볍고 경고가 안 남)
        bool has = false;
        Bounds bb = new Bounds();
        foreach (Collider c in boatColliders)
        {
            if (c == null || !c.enabled || c is CharacterController) continue;
            if (!has) { bb = c.bounds; has = true; }
            else bb.Encapsulate(c.bounds);
        }
        if (!has) return -1f;

        Vector3 me = transform.position;
        Vector3 cp = bb.ClosestPoint(new Vector3(me.x, bb.center.y, me.z));
        Vector3 d = cp - me; d.y = 0f;
        float best = d.magnitude;
        return best == float.MaxValue ? -1f : best;
    }

    // 길찾기를 끄고 플레이어에게 직진하는 모드로 전환
    void SwitchToDirectMode(string reason)
    {
        Debug.Log($"[Monster] {name}: {reason} → 직진 모드로 전환");
        if (agent != null) agent.enabled = false;
        agent = null;
        stuckTime = 0f;
    }

    // 공격 대상 찾기: Player 태그 → 이름이 Player인 오브젝트 → 메인 카메라
    void FindTarget()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) p = GameObject.Find("Player");
        if (p != null) { target = p.transform; return; }
        if (Camera.main != null) { target = Camera.main.transform; return; }
        if (!warnedNoTarget)
        {
            Debug.LogWarning("[Monster] 공격할 Player를 못 찾았어요. Player 오브젝트의 Tag를 'Player'로 해주세요.");
            warnedNoTarget = true;
        }
    }
    bool warnedNoTarget;

    // NavMesh가 없을 때: 플레이어 쪽으로 직진 + 지형 높이 따라가기
    bool walkingThisFrame;
    void FallbackUpdate()
    {
        walkingThisFrame = false;
        Vector3 toT = target.position - transform.position; toT.y = 0f;
        float dist = toT.magnitude;
        float reach = attackRange + bodyRadius + targetRadius;
        bool attacking = Time.time - lastAttackTime < attackAnimTime;

        // 보트가 있으면: 보트 가장자리까지의 거리로 판단해서 보트 앞에서 멈춤
        float boatDist = DistanceToBoat();
        if (boatDist >= 0f)
        {
            dist = boatDist;
            reach = bodyRadius + stopGap;
        }

        if (dist > reach)
        {
            // 플레이어 정면 한 점이 아니라, 몬스터마다 다른 각도의 자리를 향해 퍼져서 다가오기
            Vector3 goal = target.position + Quaternion.Euler(0f, approachAngle, 0f) * approachDir * reach * 0.9f;
            Vector3 toGoal = goal - transform.position; toGoal.y = 0f;
            Vector3 dir = toGoal.sqrMagnitude > 0.01f ? toGoal.normalized : toT.normalized;
            dir = AvoidMarkers(dir);

            TurnTowards(dir, 5f);
            if (!attacking)
            {
                transform.position += dir * moveSpeed * Time.deltaTime;

                // 좌우로 살짝 흔들리며 걷기 (멀리 있을수록 크게, 가까워지면 줄어듦)
                float w = wander + (wiggle ? swayAmount : 0f);
                if (w > 0f)
                {
                    float near = Mathf.Clamp01((dist - reach) / 4f);
                    float sway = Mathf.Sin(Time.time * 1.5f + bobOffset) * w * near;
                    Vector3 side = Vector3.Cross(Vector3.up, dir);
                    transform.position += side * (sway - lastSway);
                    lastSway = sway;
                }

                SnapToGround();
                lastBounce = 0f; // 바닥에 다시 붙었으니 튀는 높이 초기화
                Play(walkState);
                walkingThisFrame = true;
            }
        }
        else
        {
            TurnTowards(toT, 6f);
            if (Time.time - lastAttackTime >= attackCooldown)
            {
                lastAttackTime = Time.time;
                Play(attackState, true);
                // [변경] SendMessage 대신 PlayerHealth.Current로 직접 데미지 (위 Update와 같은 이유)
                if (!isTutorial && PlayerHealth.Current != null) PlayerHealth.Current.TakeDamage(attackDamage);
            }
            else if (!attacking)
            {
                Play(idleState);
            }
        }
        if (flying) SnapToGround();

        // 걸음에 맞춰 통통 튀기 (멈추면 부드럽게 가라앉음)
        stepWeight = Mathf.MoveTowards(stepWeight, walkingThisFrame ? 1f : 0f, Time.deltaTime * 4f);
        if (walkingThisFrame) stepPhase += Time.deltaTime * stepSpeed * Mathf.Max(0.5f, moveSpeed / 1.5f);
        if (!flying && stepBounce > 0f)
        {
            float b = Mathf.Abs(Mathf.Sin(stepPhase)) * stepBounce * stepWeight;
            transform.position += Vector3.up * (b - lastBounce); // 바뀐 만큼만 더해서 위로 쌓이지 않게
            lastBounce = b;
        }
    }

    float lastGroundY = float.NaN;
    const float MaxStepDown = 3f;   // 한 번에 이보다 깊이 떨어지는 바닥은 무시 (지형 밑 Plane으로 빠지는 것 방지)

    // 발밑 바닥에 붙기
    // - 맵 전체가 콜라이더 하나라 RaycastAll로는 맨 위 한 곳만 잡힘 → 나뭇가지·바위 윗면이면 그 아래에서 다시 쏴서 진짜 땅을 찾음
    void SnapToGround()
    {
        Vector3 origin = transform.position + Vector3.up * 3f;
        for (int i = 0; i < 12; i++)
        {
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit h, 30f, ~0, QueryTriggerInteraction.Ignore)) return;
            origin = h.point + Vector3.down * 0.02f;   // 건너뛸 때는 이 지점 바로 아래에서 다시

            if (h.collider.GetComponentInParent<Monster>() != null) continue;
            if (target != null && h.collider.transform.IsChildOf(target.root)) continue;
            // 맵에 붙어 있는 눈사람처럼 갑자기 높아지는 곳은 밟지 않음
            if (!float.IsNaN(lastGroundY) && h.point.y > lastGroundY + maxStepUp) continue;
            // 너무 깊으면 땅 밑이므로 지금 높이를 유지
            if (!float.IsNaN(lastGroundY) && h.point.y < lastGroundY - MaxStepDown) return;

            lastGroundY = h.point.y;
            Vector3 p = transform.position;
            p.y = h.point.y + (flying ? flyHeight + Mathf.Sin(Time.time * bobSpeed + bobOffset) * bobAmount : 0f);
            transform.position = p;
            return;
        }
    }

    // 태그가 'Avoid'인 빈 오브젝트(눈사람 위치 표시) 근처면 옆으로 돌아가기
    Transform[] avoidList;
    Vector3 AvoidMarkers(Vector3 dir)
    {
        if (avoidList == null)
        {
            try
            {
                GameObject[] objs = GameObject.FindGameObjectsWithTag("Avoid");
                avoidList = new Transform[objs.Length];
                for (int i = 0; i < objs.Length; i++) avoidList[i] = objs[i].transform;
            }
            catch (UnityException) { avoidList = new Transform[0]; } // Avoid 태그가 없으면 무시
        }

        foreach (Transform o in avoidList)
        {
            if (o == null) continue;
            Vector3 toO = o.position - transform.position; toO.y = 0f;
            float d = toO.magnitude;
            float r = avoidRadius + bodyRadius;
            if (d < 0.01f || d > r + 2f) continue;
            if (Vector3.Dot(dir, toO) <= 0f && d > r) continue; // 이미 지나쳤으면 무시

            Vector3 side = Vector3.Cross(Vector3.up, toO / d);
            if (Vector3.Dot(side, dir) < 0f) side = -side;     // 가까운 쪽으로 돌기
            float w = Mathf.Clamp01((r + 2f - d) / 2f);
            dir += side * w * 2f;
            if (d < r) dir -= (toO / d) * 2f;                    // 너무 가까우면 밀려나기
        }
        dir.y = 0f;
        return dir.sqrMagnitude > 0.0001f ? dir.normalized : transform.forward;
    }

    void TurnTowards(Vector3 dir, float speed)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        facing = Quaternion.Slerp(facing, Quaternion.LookRotation(dir), speed * Time.deltaTime);
    }

    void LateUpdate()
    {
        if (dead) return;
        float w = wiggle ? Mathf.Sin(Time.time * wiggleSpeed + bobOffset) * wiggleAngle : 0f;
        float tilt = Mathf.Sin(stepPhase) * stepTilt * stepWeight; // 좌우 뒤뚱
        transform.rotation = facing * Quaternion.Euler(0f, w, tilt);
    }

    // 피격: SpellCaster가 TakeDamage(spell.baseDamage, spell)로 호출
    // - 스펠에 맞으면 baseDamage는 무시하고 '속성 상성에 따른 타수'로 데미지 결정
    //   (ElementChart: 유리 1대 / 보통 2대 / 불리 2대) → 한 대에 maxHp를 타수로 나눈 만큼(올림) 깎음
    //   예) maxHp 3: 유리 3, 보통·불리 2 → 1대·2대·2대에 처치. 다른 속성 스펠을 섞어 맞아도 HP로 자연스럽게 합산
    // - spell이 없으면(디버그 즉사 9999, 스테이지 정리 등) 기존처럼 데미지를 반올림해서 뺌 (최소 1)
    // - HP를 int로 둔 이유: 테스트 씬(SpellPreviewTester)이 maxHp를 int로 읽고 있어서
    public void TakeDamage(float damage, SpellData spell = null)
    {
        if (dead) return;
        int dmg;
        if (spell != null)
        {
            int hits = Mathf.Max(1, ElementChart.HitsToKill(spell.elementType, element));
            dmg = Mathf.CeilToInt((float)maxHp / hits);
        }
        else
        {
            dmg = Mathf.RoundToInt(damage);
        }
        hp -= Mathf.Max(1, dmg);
        if (hp <= 0) { KilledBy = spell; StartCoroutine(Die()); }
        else
        {
            StartStun();
            if (squashRoutine != null) StopCoroutine(squashRoutine);
            squashRoutine = StartCoroutine(HitSquash());
        }
    }

    // 피격 경직 시작: 플레이어 반대쪽으로 밀려날 방향을 정함
    void StartStun()
    {
        if (hitStunTime <= 0f) return;
        stunTimer = hitStunTime;
        knockMoved = 0f;
        Vector3 away = target != null ? transform.position - target.position : -transform.forward;
        away.y = 0f;
        knockDir = away.sqrMagnitude > 0.001f ? away.normalized : Vector3.zero;
        Play(idleState);
    }

    // 경직 중: 처음 절반 동안 빠르게 밀려나고 나머지는 제자리 (이동·공격 안 함)
    void StunUpdate()
    {
        stunTimer -= Time.deltaTime;
        bobOffset -= Time.deltaTime * 1.5f;   // 좌우 흔들림(wander) 박자도 멈춤 → 다시 걸을 때 옆으로 튀지 않게

        float k = Mathf.Clamp01((1f - stunTimer / hitStunTime) * 2f);
        float moved = knockbackDistance * (1f - (1f - k) * (1f - k));   // 처음엔 빠르게, 끝엔 천천히
        Vector3 step = knockDir * (moved - knockMoved);
        knockMoved = moved;

        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;   // 추적이 다시 시작되면 Update에서 풀림
            agent.Move(step);
            return;
        }
        transform.position += step;
        SnapToGround();
        lastBounce = 0f;
    }

    IEnumerator HitSquash()
    {
        // 맞으면 납작하게 찌그러졌다가 돌아오기
        Vector3 squash = new Vector3(baseScale.x * (1f + squashAmount), baseScale.y * (1f - squashAmount), baseScale.z * (1f + squashAmount));
        float t = 0f;
        while (t < 0.2f)
        {
            t += Time.deltaTime;
            transform.localScale = Vector3.Lerp(squash, baseScale, t / 0.2f);
            yield return null;
        }
        transform.localScale = baseScale;
    }

    IEnumerator Die()
    {
        dead = true;
        if (squashRoutine != null) StopCoroutine(squashRoutine);   // 찌그러짐과 사라지는 연출이 겹쳐 깜빡이지 않게

        // [추가] 처치 이벤트 발행: 게임 전체에 "몬스터 한 마리 죽음"을 알림
        // - GameManager: 처치 수·점수 기록 (RunState), 점수 팝업
        // - DropSystem: 스펠 두루마리 드랍 (클리어 판정은 MobStageDirector가 점수로 따로 확인)
        // - 사라지는 연출(0.4초)보다 먼저 보내서, 카운트가 즉시 올라가게 함
        // - dead = true 다음에 있어서 한 마리당 딱 한 번만 발행됨
        GameEvents.RaiseEnemyKilled(this);
        // [추가] 죽는 순간 조준 대상에서 제외 (사라지는 연출 중에 다시 조준되지 않게)
        Targets.Unregister(this);

        if (agent != null) agent.enabled = false;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

        // 작아지면서 사라지기
        float t = 0f;
        while (t < 0.4f)
        {
            t += Time.deltaTime;
            transform.localScale = Vector3.Lerp(baseScale, Vector3.zero, t / 0.4f);
            yield return null;
        }

        if (dropPrefab != null)
            Instantiate(dropPrefab, transform.position + Vector3.up * 0.5f, Quaternion.identity);

        Destroy(gameObject);
    }

    void Play(string state, bool restart = false)
    {
        if (anim == null || string.IsNullOrEmpty(state)) return;
        if (!restart && currentState == state) return;

        if (!anim.HasState(0, Animator.StringToHash(state)))
        {
            Debug.LogWarning($"[Monster] Animator에 '{state}' 상태가 없어요. 상태 이름을 확인하세요.");
            currentState = state;
            return;
        }

        if (restart) anim.Play(state, 0, 0f);
        else anim.CrossFadeInFixedTime(state, 0.15f, 0);
        currentState = state;
    }

    void OnDrawGizmosSelected()
    {
        // [추가] 조준 히트박스(초록 상자)와 스펠이 노리는 지점(초록 점)
        Bounds hb = AimBounds;
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(hb.center, hb.size);
        Gizmos.DrawSphere(hb.center, 0.08f);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, bodyRadius);
    }
}