using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// 몬스터 스포너: 플레이어 앞쪽 부채꼴(또는 정해둔 위치들)에서 일정 간격으로 몬스터를 소환
public class MonsterSpawner : MonoBehaviour
{
    [Header("소환할 몬스터 프리팹들 (랜덤으로 골라 소환)")]
    public GameObject[] monsterPrefabs;

    [Header("소환 위치들 (Spawn Around Player를 끄면 사용)")]
    public Transform[] spawnPoints;

    [Header("플레이어 앞쪽 부채꼴에서 소환 (체크하면 Spawn Points 대신 사용)")]
    public bool spawnAroundPlayer = true;
    public float arcAngle = 140f;      // 정면 기준 부채꼴 전체 각도 (뒤는 제외)
    public float minDistance = 10f;    // 플레이어에서 최소 거리
    public float maxDistance = 16f;    // 플레이어에서 최대 거리
    [Tooltip("비워두면 게임 시작 순간 카메라가 보던 방향을 '정면'으로 고정")]
    public Transform frontReference;   // 정면을 직접 정하려면 빈 오브젝트를 넣고 파란 화살표(Z)를 정면으로

    [Header("소환 설정")]
    public float spawnInterval = 3f;   // 몇 초마다 소환할지
    public int maxAlive = 10;          // 동시에 살아있을 수 있는 최대 수
    public int totalToSpawn = 0;       // 총 소환 수 (0이면 무한)
    public float spawnRadius = 1.5f;   // Spawn Points 주변으로 흩뿌리는 범위
    public float firstDelay = 1f;      // 시작 후 첫 소환까지 대기

    Transform player;
    Vector3 fixedFront = Vector3.zero;
    readonly List<GameObject> alive = new List<GameObject>();
    int spawnedCount;
    float timer;

    // 켜져 있는 동안 자동 소환을 멈춤 (튜토리얼 진행 중)
    public bool Paused { get; set; }

    public int AliveCount => alive.Count;
    public bool AllSpawnedAndCleared =>
        totalToSpawn > 0 && spawnedCount >= totalToSpawn && alive.Count == 0;

    void Start()
    {
        timer = spawnInterval - firstDelay;
        FindPlayer();

        // 정면 방향을 게임 시작 시점에 고정 (마우스로 고개를 돌려도 안 바뀜)
        Vector3 f;
        if (frontReference != null) f = frontReference.forward;
        else if (Camera.main != null) f = Camera.main.transform.forward;
        else if (player != null) f = player.forward;
        else f = Vector3.forward;
        f.y = 0f;
        fixedFront = f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward;
    }

    void Update()
    {
        alive.RemoveAll(m => m == null); // 죽은 몬스터 정리
        if (Paused) return;

        if (totalToSpawn > 0 && spawnedCount >= totalToSpawn) return;

        timer += Time.deltaTime;
        if (timer >= spawnInterval && alive.Count < maxAlive)
        {
            timer = 0f;
            Spawn();
        }
    }

    void Spawn()
    {
        if (monsterPrefabs == null || monsterPrefabs.Length == 0)
        {
            Debug.LogWarning("[MonsterSpawner] 몬스터 프리팹이 비어 있어요.");
            return;
        }

        Vector3 pos;
        Quaternion rot;
        bool ok = spawnAroundPlayer ? TryArcPosition(out pos, out rot) : TryPointPosition(out pos, out rot);
        if (!ok) return;

        lastPrefab = PickDifferent(monsterPrefabs.Length, lastPrefab);
        GameObject m = Instantiate(monsterPrefabs[lastPrefab], pos, rot);
        alive.Add(m);
        spawnedCount++;
    }

    // 튜토리얼용: 정면 가까운 곳에 한 마리만 소환 (자리를 못 찾으면 null)
    public Monster SpawnTutorialMonster(float arc, float minDist, float maxDist)
    {
        if (monsterPrefabs == null || monsterPrefabs.Length == 0) return null;

        float oldArc = arcAngle, oldMin = minDistance, oldMax = maxDistance;
        arcAngle = arc; minDistance = minDist; maxDistance = maxDist;
        bool ok = TryArcPosition(out Vector3 pos, out Quaternion rot);
        arcAngle = oldArc; minDistance = oldMin; maxDistance = oldMax;
        if (!ok) return null;

        lastPrefab = PickDifferent(monsterPrefabs.Length, lastPrefab);
        GameObject go = Instantiate(monsterPrefabs[lastPrefab], pos, rot);
        alive.Add(go);
        Monster m = go.GetComponentInChildren<Monster>();
        if (m != null) m.isTutorial = true;
        return m;
    }

    void FindPlayer()
    {
        if (player != null) return;
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) p = GameObject.Find("Player");
        if (p != null) player = p.transform;
    }

    // 플레이어 앞쪽 부채꼴 안에서, 직전과 다른 방향으로 고르기
    float lastSide = 999f;
    bool TryArcPosition(out Vector3 pos, out Quaternion rot)
    {
        pos = Vector3.zero; rot = Quaternion.identity;
        FindPlayer();
        if (player == null)
        {
            Debug.LogWarning("[MonsterSpawner] Player를 못 찾았어요. Player의 Tag를 'Player'로 해주세요.");
            return false;
        }

        float half = arcAngle * 0.5f;
        for (int tries = 0; tries < 20; tries++)
        {
            float angle = Random.Range(-half, half);
            // 직전과 비슷한 방향은 피하기 (왼쪽/가운데/오른쪽 번갈아)
            if (Mathf.Abs(angle - lastSide) < arcAngle / 4f && tries < 12) continue;

            float dist = Random.Range(minDistance, maxDistance);
            Vector3 guess = player.position + Quaternion.Euler(0f, angle, 0f) * fixedFront * dist;

            if (!TryGround(guess, out Vector3 ground)) continue;

            lastSide = angle;
            pos = ground;
            Vector3 look = player.position - pos; look.y = 0f;
            rot = look.sqrMagnitude > 0.001f ? Quaternion.LookRotation(look) : Quaternion.identity;
            return true;
        }
        return false;
    }

    bool TryPointPosition(out Vector3 pos, out Quaternion rot)
    {
        pos = Vector3.zero; rot = Quaternion.identity;
        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogWarning("[MonsterSpawner] 소환 위치가 비어 있어요.");
            return false;
        }
        lastPoint = PickDifferent(spawnPoints.Length, lastPoint);
        Transform point = spawnPoints[lastPoint];
        Vector2 r = Random.insideUnitCircle * spawnRadius;
        Vector3 guess = point.position + new Vector3(r.x, 0f, r.y);
        pos = TryGround(guess, out Vector3 ground) ? ground : guess;
        rot = point.rotation;
        return true;
    }

    // 소환할 자리의 바닥 찾기: NavMesh가 있으면 그 위, 없으면 지형에 레이를 쏴서 찾기
    bool TryGround(Vector3 guess, out Vector3 ground)
    {
        if (NavMesh.SamplePosition(guess, out NavMeshHit nh, 3f, NavMesh.AllAreas))
        {
            ground = nh.position;
            return true;
        }
        Vector3 origin = guess + Vector3.up * 30f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit h in hits)
        {
            if (h.collider.GetComponentInParent<Monster>() != null) continue;
            if (player != null && h.collider.transform.IsChildOf(player.root)) continue;
            ground = h.point;
            return true;
        }
        ground = guess;
        return false;
    }

    int lastPrefab = -1;
    int lastPoint = -1;

    int PickDifferent(int count, int previous)
    {
        if (count <= 1) return 0;
        if (previous < 0 || previous >= count) return Random.Range(0, count);
        int i = Random.Range(0, count - 1);
        if (i >= previous) i++;
        return i;
    }

    void OnDrawGizmos()
    {
        if (spawnAroundPlayer)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) p = GameObject.Find("Player");
            if (p == null) return;

            Vector3 fwd;
            if (Application.isPlaying && fixedFront != Vector3.zero) fwd = fixedFront;
            else if (frontReference != null) fwd = frontReference.forward;
            else if (Camera.main != null) fwd = Camera.main.transform.forward;
            else fwd = p.transform.forward;
            fwd.y = 0f; fwd.Normalize();

            Gizmos.color = Color.magenta;
            for (int i = 0; i <= 20; i++)
            {
                float a = -arcAngle * 0.5f + arcAngle * i / 20f;
                Vector3 d = Quaternion.Euler(0f, a, 0f) * fwd;
                Gizmos.DrawLine(p.transform.position + d * minDistance, p.transform.position + d * maxDistance);
            }
            return;
        }
        if (spawnPoints == null) return;
        Gizmos.color = Color.magenta;
        foreach (Transform t in spawnPoints)
            if (t != null) Gizmos.DrawWireSphere(t.position, spawnRadius);
    }
}
