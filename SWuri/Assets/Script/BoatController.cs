using UnityEngine;

public class BoatController : MonoBehaviour
{
    public Transform seatPoint;      // 보트 위 플레이어가 서거나 앉을 빈 오브젝트 위치
    public float moveSpeed = 8f;
    public float turnSpeed = 60f;

    private bool isRiding = false;
    private Transform playerTransform;

    void Update()
    {
        if (!isRiding) return;

        // W/S 전진·후진, A/D 방향 전환 (원하면 자동 전진으로 변경 가능)
        float forward = Input.GetAxis("Vertical");
        float turn = Input.GetAxis("Horizontal");

        transform.Translate(Vector3.forward * forward * moveSpeed * Time.deltaTime);
        transform.Rotate(Vector3.up * turn * turnSpeed * Time.deltaTime);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (isRiding || !other.CompareTag("Player")) return;

        MountBoat(other.transform);
    }

    private void MountBoat(Transform player)
    {
        isRiding = true;
        playerTransform = player;

        // 1. 플레이어 이동 스크립트 및 CharacterController 비활성화 (보트 이동과 충돌 방지)
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        // (기존 플레이어 이동 스크립트 이름에 맞게 비활성화)
        // player.GetComponent<PlayerMovement>().enabled = false;

        // 2. 플레이어를 보트 자식으로 부착 (1인칭 마우스 시점 회전과 지팡이 시전은 그대로 유지됨)
        player.SetParent(transform);
        player.position = seatPoint != null ? seatPoint.position : transform.position + Vector3.up * 0.5f;
    }
}