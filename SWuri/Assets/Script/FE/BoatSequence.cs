using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class BoatSequence : MonoBehaviour
{
    [Header("1. 강가 도착 설정")]
    public Transform dockPoint;          // 보트가 와서 멈출 강가 위치
    public float arriveSpeed = 5f;       // 다가오는 속도
    public float alignSpeed = 90f;       // 방향 정렬 속도

    [Header("2. 탑승 모션 & 씬 전환")]
    public Transform seatPoint;          // 배 안쪽 탑승 위치 (Wood_Boat 자식)
    public float boardDuration = 0.7f;   // 배에 올라타는 모션 시간(초)
    public float jumpHeight = 0.6f;      // 올라탈 때 살짝 뛰는 높이
    public string nextSceneName = "2_boating";

    private bool isArriving = false;
    private bool canBoard = false;
    private bool isBoarding = false;

    void Update()
    {
#if UNITY_EDITOR
        // 테스트용: B 키를 누르면 즉시 배 호출 (에디터에서만, 빌드에는 안 들어감)
        if (Input.GetKeyDown(KeyCode.B))
        {
            CallBoatToShore();
        }
#endif

        if (isArriving && dockPoint != null)
        {
            transform.position = Vector3.MoveTowards(
                transform.position, dockPoint.position, arriveSpeed * Time.deltaTime);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, dockPoint.rotation, alignSpeed * Time.deltaTime);

            if (Vector3.Distance(transform.position, dockPoint.position) < 0.05f)
            {
                isArriving = false;
                canBoard = true;
            }
        }
    }

    // 몹 클리어 시 MobStageManager에서 호출
    public void CallBoatToShore()
    {
        if (!isArriving && !canBoard && !isBoarding)
        {
            isArriving = true;
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (!canBoard || isBoarding) return;
        if (!other.CompareTag("Player")) return;

        StartCoroutine(BoardAndTransition(other.transform));
    }

    private IEnumerator BoardAndTransition(Transform player)
    {
        isBoarding = true;

        // 이동 충돌 방지
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        player.SetParent(transform);

        Vector3 startPos = player.position;
        Vector3 targetPos = seatPoint != null
            ? seatPoint.position
            : transform.position + Vector3.up * 0.5f;

        // 0.7초 동안 포물선을 그리며 배 안으로 올라타는 모션
        float elapsed = 0f;
        while (elapsed < boardDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / boardDuration);

            Vector3 currentPos = Vector3.Lerp(startPos, targetPos, t);
            currentPos.y += Mathf.Sin(t * Mathf.PI) * jumpHeight;
            player.position = currentPos;

            yield return null;
        }

        player.position = targetPos;
        yield return new WaitForSeconds(0.25f); // 탑승 완료 후 잠깐 여운

        GameEvents.RaiseStageCleared();
    }
}