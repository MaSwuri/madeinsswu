using UnityEngine;
using UnityEngine.InputSystem;

public class CameraLook : MonoBehaviour
{
    [Header("시점 연결")]
    public Transform cameraPivot;          // Player 자식의 CameraPivot 연결

    [Header("멀미 방지 & 감도 설정")]
    public float mouseSensitivity = 0.15f; // macOS 기준 편안한 감도 (빠르면 0.08~0.1로 낮춤)
    public float smoothTime = 0.04f;       // 화면 회전 부드러움
    public float minPitch = -65f;
    public float maxPitch = 75f;

    private float targetYaw;
    private float targetPitch;
    private float currentYaw;
    private float currentPitch;
    private float yawVelocity;
    private float pitchVelocity;

    void Start()
    {
        targetYaw = currentYaw = transform.eulerAngles.y;
        if (cameraPivot != null)
        {
            targetPitch = currentPitch = cameraPivot.localEulerAngles.x;
            if (targetPitch > 180f) targetPitch -= 360f;
        }

        LockCursor(true);
    }

    void Update()
    {
        if (Mouse.current == null) return;

        // ESC로 커서 잠금 해제 / Game 창 클릭 시 다시 고정
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            LockCursor(false);
        }
        else if (Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            LockCursor(true);
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked) return;

        Vector2 delta = Mouse.current.delta.ReadValue();
        targetYaw += delta.x * mouseSensitivity;
        targetPitch -= delta.y * mouseSensitivity;
        targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);

        currentYaw = Mathf.SmoothDamp(currentYaw, targetYaw, ref yawVelocity, smoothTime);
        currentPitch = Mathf.SmoothDamp(currentPitch, targetPitch, ref pitchVelocity, smoothTime);

        transform.rotation = Quaternion.Euler(0f, currentYaw, 0f);
        if (cameraPivot != null)
        {
            cameraPivot.localRotation = Quaternion.Euler(currentPitch, 0f, 0f);
        }
    }

    private void LockCursor(bool isLocked)
    {
        Cursor.lockState = isLocked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !isLocked;
    }
}