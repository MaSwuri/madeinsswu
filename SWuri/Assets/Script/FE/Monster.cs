using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// 몬스터: NavMesh(길찾기)로 나무·집·바위를 피해서 플레이어에게 다가오고,
// 가까워지면 공격, 체력이 0이 되면 사라지며 드랍
public class Monster : MonoBehaviour
{
    [Header("능력치")]
    public int maxHp = 3;
    public float moveSpeed = 1.5f;
    public float attackRange = 1.5f;
    public float attackCooldown = 1.5f;
    public int attackDamage = 1;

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
    public float approachSpread = 25f; // 플레이어 앞쪽 몇 도 범위로 흩어져서 다가올지 (0이면 정면 한 점으로 모임)
    public bool avoidOthers = false; // 체크하면 몬스터끼리 비켜감 (여럿이 몰리면 덜덜 떨 수 있음)

    [Header("처치 시 드랍 (낱말 두루마리 프리팹, 없으면 비워두기)")]
    public GameObject dropPrefab;

    Transform target;
    Animator anim;
    NavMeshAgent agent;
    int hp;
    float lastAttackTime = -99f;
    float nextRepath;
    string currentState;
    bool dead;
    Vector3 baseScale;
    Quaternion facing;
    float bobOffset;
    float lastSway;
    bool inAttackMode;
    float approachAngle;
    Vector3 approachDir = Vector3.forward;

    void Start()
    {
        hp = maxHp;
        bobOffset = Random.Range(0f, 10f); // 여러 마리가 똑같이 움직이지 않게
        facing = transform.rotation;
        baseScale = transform.localScale;

        // 몬스터 콜라이더는 전부 트리거로: 플레이어나 다른 몬스터를 밀지 않게
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.isTrigger = true;

        anim = GetComponentInChildren<Animator>();
        if (anim != null) anim.applyRootMotion = false;

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) target = player.transform;
        else Debug.LogWarning("[Monster] Tag가 'Player'인 오브젝트가 없어요.");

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
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
            transform.position = hit.position;
        else
            Debug.LogWarning($"[Monster] {name} 근처에 NavMesh가 없어요. NavMesh를 Bake했는지, 소환 위치가 길 위인지 확인하세요.");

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
        if (dead || target == null || agent == null || !agent.isOnNavMesh) return;

        // 날아다니는 몬스터는 높이를 둥실둥실
        if (flying)
            agent.baseOffset = flyHeight + Mathf.Sin(Time.time * bobSpeed + bobOffset) * bobAmount;

        Vector3 toPlayer = target.position - transform.position;
        toPlayer.y = 0f;
        float dist = toPlayer.magnitude;
        float reach = attackRange + bodyRadius; // 큰 몬스터는 몸집만큼 멀리서 공격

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
                agent.SetDestination(ApproachPoint());
                nextRepath = Time.time + 0.25f;
            }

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
                // 플레이어 스크립트에 TakeDamage(int) 함수가 있으면 호출됨 (없어도 에러 안 남)
                target.SendMessage("TakeDamage", attackDamage, SendMessageOptions.DontRequireReceiver);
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
        Vector3 p = target.position + dir * (attackRange + bodyRadius) * 0.8f;
        if (NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas)) return hit.position;
        return target.position;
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
        transform.rotation = facing * Quaternion.Euler(0f, w, 0f);
    }

    // 마법 스크립트에서 monster.TakeDamage(1) 처럼 호출
    public void TakeDamage(int damage)
    {
        if (dead) return;
        hp -= damage;
        if (hp <= 0) StartCoroutine(Die());
        else StartCoroutine(HitSquash());
    }

    IEnumerator HitSquash()
    {
        // 맞으면 납작하게 찌그러졌다가 돌아오기
        Vector3 squash = new Vector3(baseScale.x * 1.25f, baseScale.y * 0.7f, baseScale.z * 1.25f);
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
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, bodyRadius);
    }
}
