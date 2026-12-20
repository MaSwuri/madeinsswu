using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class Stage1AutoBoatTransition : MonoBehaviour
{
    [Header("실행 조건")]
    public bool autoStartOnSceneLoad = true; // 1_mob 시작 시 자동 실행
    public bool allowKey1Trigger = true;     // 숫자 1 키로도 실행 가능

    [Header("1단계: 배 도착 위치")]
    public Transform dockPoint;              // 플레이어 앞 정박 지점
    public float approachSpeed = 7f;         // 다가오는 속도
    public bool faceMoveDirection = false;   // 배 방향이 이미 맞다면 체크 해제

    [Header("2단계: 탑승 후 즉시 전환")]
    public Transform player;                 // Hierarchy의 Player
    public Vector3 seatOffset = new Vector3(0f, 0.8f, 0f); // 배 위 탑승 위치 보정
    public float transitionDelay = 0.4f;     // 탑승 직후 2스테이지로 넘어가기 전 짧은 대기
    public string nextSceneName = "2_boating";

    private bool isRunning = false;

    void Start()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }

        if (autoStartOnSceneLoad)
        {
            TriggerBoatSequence();
        }
    }

    void Update()
    {
        if (!allowKey1Trigger || isRunning) return;

        if (Keyboard.current != null &&
            (Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame))
        {
            TriggerBoatSequence();
        }
    }

    public void TriggerBoatSequence()
    {
        if (isRunning) return;
        StartCoroutine(BoardAndTransitionRoutine());
    }

    private IEnumerator BoardAndTransitionRoutine()
    {
        isRunning = true;

        // [변경] 1. 플레이어를 먼저 배에 고정 (원래는 배 도착 후였음)
        // - 플레이어는 이미 배 위에 서 있으므로 지금 위치 그대로 배의 자식으로 만듦
        // - seatOffset으로 순간이동하지 않음 (worldPositionStays = true)
        // - 이동·충돌을 꺼서 배가 움직이는 동안 미끄러지거나 떨어지지 않게 함
        if (player != null)
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;

            PlayerMovement pm = player.GetComponent<PlayerMovement>();
            if (pm != null) pm.enabled = false;

            player.SetParent(transform, true);
        }

        // [변경] 2. 플레이어를 태운 채 배가 dockPoint(출발 목적지)로 떠남
        if (dockPoint != null)
        {
            while (Vector3.Distance(transform.position, dockPoint.position) > 0.08f)
            {
                if (faceMoveDirection)
                {
                    Vector3 dir = dockPoint.position - transform.position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.001f)
                    {
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 8f * Time.deltaTime);
                    }
                }

                transform.position = Vector3.MoveTowards(transform.position, dockPoint.position, approachSpeed * Time.deltaTime);
                yield return null;
            }
            transform.position = dockPoint.position;
        }

        // 떠나는 모습을 잠깐 보여준 뒤 다음 스테이지로
        yield return new WaitForSeconds(transitionDelay);

        GameEvents.RaiseStageCleared();   // 1_mob 끝 → GameManager가 2_boating으로
    }
}