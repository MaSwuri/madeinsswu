using UnityEngine;
using UnityEngine.SceneManagement;

public class AutoBoatSail : MonoBehaviour
{
    [Header("강물 이동 경로 (순서대로 등록)")]
    public Transform[] wayPoints;
    public float sailSpeed = 6f;         // 배 이동 속도
    public float turnSpeed = 6f;         // 뱃머리 회전 속도 (기존 2.5 -> 6으로 상향)
    public float yawOffset = 90f;        // 뱃머리 방향 보정 (-X가 앞일 때 90)

    [Header("울퉁불퉁한 수면 자동 보정")]
    public bool followWaterHeight = true;
    public float waterOffset = 0.0f;

    [Header("도착 후 전환할 보스 씬")]
    public string bossSceneName = "3_boss";

    private int currentIndex = 0;
    private bool isFinished = false;

    void Update()
    {
        if (isFinished || wayPoints == null || wayPoints.Length == 0) return;

        Transform target = wayPoints[currentIndex];

        // 1. 다음 웨이포인트 방향으로 뱃머리(-X축) 회전
        Vector3 dir = target.position - transform.position;
        dir.y = 0f;

        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir.normalized) * Quaternion.Euler(0f, yawOffset, 0f);
            transform.rotation = Quaternion.Slerp(
                transform.rotation, targetRot, turnSpeed * Time.deltaTime);
        }

        // 2. 목표 지점으로 이동
        Vector3 nextPos = Vector3.MoveTowards(
            transform.position, target.position, sailSpeed * Time.deltaTime);

        // 3. 수면 높이 자동 보정
        if (followWaterHeight)
        {
            Vector3 rayOrigin = new Vector3(nextPos.x, nextPos.y + 3f, nextPos.z);
            RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, 10f);

            foreach (var hit in hits)
            {
                if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;

                float targetY = hit.point.y + waterOffset;
                nextPos.y = Mathf.Lerp(transform.position.y, targetY, 10f * Time.deltaTime);
                break;
            }
        }

        transform.position = nextPos;

        // 4. 도착 판정
        Vector2 currentXZ = new Vector2(transform.position.x, transform.position.z);
        Vector2 targetXZ = new Vector2(target.position.x, target.position.z);

        if (Vector2.Distance(currentXZ, targetXZ) < 0.35f)
        {
            currentIndex++;

            if (currentIndex >= wayPoints.Length)
            {
                isFinished = true;
                GameEvents.RaiseStageCleared();   // 2_boating 끝 → 3_boss로
            }
        }
    }
}