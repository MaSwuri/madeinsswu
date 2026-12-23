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
        // [커서] LockCursor(true) 삭제 — 커서 잠금은 GameManager가 정한다
    }

    void Update()
    {
        if (Mouse.current == null) return;

        // [커서] 플레이 중이 아니면(일시정지·게임 오버·타이틀·테스트 씬) 시점도 커서도 건드리지 않음
        GameManager gm = GameManager.Instance;
        if (gm != null && !gm.ShouldLockCursor) return;

        // [커서] ESC 처리 삭제. 에디터에서 ESC 등으로 잠금이 풀린 경우에만 클릭으로 다시 잠금
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (Mouse.current.leftButton.wasPressedThisFrame) LockCursor(true);
            return;
        }

        Vector2 delta = Mouse.current.delta.ReadValue();
        float sensitivity = mouseSensitivity * SettingsMenu.MouseSensitivity;   // 씬 기본값 × 설정창 배율
        targetYaw += delta.x * sensitivity;
        targetPitch -= delta.y * sensitivity;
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