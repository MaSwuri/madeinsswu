using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// 몬스터 스포너: 정해둔 위치들에서 일정 간격으로 몬스터를 소환
public class MonsterSpawner : MonoBehaviour
{
    [Header("소환할 몬스터 프리팹들 (랜덤으로 골라 소환)")]
    public GameObject[] monsterPrefabs;

    [Header("소환 위치들 (빈 오브젝트를 맵 가장자리에 배치)")]
    public Transform[] spawnPoints;

    [Header("플레이어 앞쪽 부채꼴에서 소환 (체크하면 Spawn Points 대신 사용)")]
    public bool spawnAroundPlayer = true;
    public float arcAngle = 140f;      // 플레이어 정면 기준 부채꼴 전체 각도 (뒤는 제외)
    public float minDistance = 10f;    // 플레이어에서 최소 거리
    public float maxDistance = 16f;    // 플레이어에서 최대 거리

    [Header("소환 설정")]
    public float spawnInterval = 3f;   // 몇 초마다 소환할지
    public int maxAlive = 10;          // 동시에 살아있을 수 있는 최대 수
    public int totalToSpawn = 0;       // 총 소환 수 (0이면 무한)
    public float spawnRadius = 1.5f;   // 소환 위치 주변으로 흩뿌리는 범위
    public float firstDelay = 1f;      // 시작 후 첫 소환까지 대기

    Transform player;
    readonly List<GameObject> alive = new List<GameObject>();
    int spawnedCount;
    float timer;

    public int AliveCount => alive.Count;
    public bool AllSpawnedAndCleared =>
        totalToSpawn > 0 && spawnedCount >= totalToSpawn && alive.Count == 0;

    void Start()
    {
        timer = spawnInterval - firstDelay;
    }

    void Update()
    {
        alive.RemoveAll(m => m == null); // 죽은 몬스터 정리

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

        lastPrefab = PickDifferent(monsterPrefabs.Length, lastPrefab);
        GameObject prefab = monsterPrefabs[lastPrefab];

        Vector3 pos;
        Quaternion rot;
        if (!(spawnAroundPlayer ? TryArcPosition(out pos, out rot) : TryPointPosition(out pos, out rot)))
            return;

        GameObject m = Instantiate(prefab, pos, rot);
        alive.Add(m);
        spawnedCount++;
    }

    // 플레이어 앞쪽 부채꼴 안에서, 직전과 다른 방향으로 고르기
    float lastSide = 0f;
    bool TryArcPosition(out Vector3 pos, out Quaternion rot)
    {
        pos = Vector3.zero; rot = Quaternion.identity;
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) { Debug.LogWarning("[MonsterSpawner] Tag가 'Player'인 오브젝트가 없어요."); return false; }
            player = p.transform;
        }

        Vector3 fwd = ViewForward(player);

        for (int tries = 0; tries < 15; tries++)
        {
            // 부채꼴을 왼쪽/가운데/오른쪽으로 나눠서 직전과 다른 구역에서 뽑기
            float half = arcAngle * 0.5f;
            float angle = Random.Range(-half, half);
            if (Mathf.Abs(angle - lastSide) < arcAngle / 4f && tries < 10) continue;

            float dist = Random.Range(minDistance, maxDistance);
            Vector3 guess = player.position + Quaternion.Euler(0f, angle, 0f) * fwd * dist;

            // 길(NavMesh) 위로 맞추기, 길이 없는 곳(산, 집 안)이면 다시 뽑기
            if (NavMesh.SamplePosition(guess, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                lastSide = angle;
                pos = hit.position;
                Vector3 look = player.position - pos; look.y = 0f;
                rot = look.sqrMagnitude > 0.001f ? Quaternion.LookRotation(look) : Quaternion.identity;
                return true;
            }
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
        pos = point.position + new Vector3(r.x, 0f, r.y);
        rot = point.rotation;
        return true;
    }

    // '정면' = 실제 화면(메인 카메라)이 보는 방향. 카메라가 없으면 플레이어 방향
    public static Vector3 ViewForward(Transform fallback)
    {
        Vector3 f = Camera.main != null ? Camera.main.transform.forward : fallback.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.001f) f = Vector3.forward;
        return f.normalized;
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
            if (p != null)
            {
                Vector3 fwd = ViewForward(p.transform);
                Gizmos.color = Color.magenta;
                for (int i = 0; i <= 20; i++)
                {
                    float a = -arcAngle * 0.5f + arcAngle * i / 20f;
                    Vector3 d = Quaternion.Euler(0f, a, 0f) * fwd;
                    Gizmos.DrawLine(p.transform.position + d * minDistance, p.transform.position + d * maxDistance);
                }
            }
            return;
        }
        if (spawnPoints == null) return;
        Gizmos.color = Color.magenta;
        foreach (Transform p in spawnPoints)
            if (p != null) Gizmos.DrawWireSphere(p.position, spawnRadius);
    }
}
