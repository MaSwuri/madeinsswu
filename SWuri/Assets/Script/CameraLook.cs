using UnityEngine;
using UnityEngine.InputSystem;

// 디펜스용: 캐릭터는 제자리, 마우스로 화면(시점)만 돌리기
// Player 오브젝트에 붙이고, Camera Pivot 칸에 CameraPivot을 넣으세요.
public class CameraLook : MonoBehaviour
{
    [Tooltip("카메라의 부모 오브젝트 (CameraPivot)")]
    public Transform cameraPivot;
    public float mouseSensitivity = 0.1f;

    [Header("위아래 각도 제한")]
    public float minPitch = -30f;
    public float maxPitch = 40f;

    [Header("좌우 각도 제한 (시작 방향 기준)")]
    public bool limitYaw = true;
    public float maxYaw = 90f;   // 시작 방향에서 좌우로 90도까지만

    float pitch;
    float yaw;
    float startYaw;

    void Start()
    {
        startYaw = transform.eulerAngles.y;
        LockCursor(true);
    }

    void Update()
    {
        // ESC: 커서 풀기 / 화면 클릭: 다시 잠그기
        if (Keyboard.current.escapeKey.wasPressedThisFrame) LockCursor(false);
        if (Mouse.current.leftButton.wasPressedThisFrame) LockCursor(true);
        if (Cursor.lockState != CursorLockMode.Locked) return;

        Vector2 delta = Mouse.current.delta.ReadValue() * mouseSensitivity;

        // 좌우: 캐릭터(Player)가 제자리에서 몸을 돌림
        yaw += delta.x;
        if (limitYaw) yaw = Mathf.Clamp(yaw, -maxYaw, maxYaw);
        transform.rotation = Quaternion.Euler(0f, startYaw + yaw, 0f);

        // 위아래: 카메라만 기울임
        pitch = Mathf.Clamp(pitch - delta.y, minPitch, maxPitch);
        cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}