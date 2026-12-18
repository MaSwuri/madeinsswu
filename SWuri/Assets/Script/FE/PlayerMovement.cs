using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("이동 및 점프 설정")]
    public float walkSpeed = 5f;
    public float sprintSpeed = 9f;
    public float jumpHeight = 1.5f;
    public float gravity = -19.6f;

    [Header("가속 및 감속 설정")]
    public float doubleTapWindow = 0.3f; // 앞으로 두 번 누르기 인정 시간(초)
    public float acceleration = 10f;     // 속도가 올라가는 빠르기
    public float deceleration = 14f;     // 속도가 줄어드는 빠르기
    [Range(0f, 1f)]
    public float airControl = 0.5f;      // 공중 제어 비율 (0~1)

    [Header("카메라 참조")]
    public Transform cameraTransform;

    private CharacterController controller;
    private Vector3 currentHorizontalVelocity;
    private Vector3 velocity;
    private float groundedBufferTimer;

    private float lastForwardTapTime = float.NegativeInfinity;
    private bool isDoubleTapSprinting = false;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }
    }

    void OnDisable()
    {
        currentHorizontalVelocity = Vector3.zero;
        velocity = Vector3.zero;
        lastForwardTapTime = float.NegativeInfinity;
        isDoubleTapSprinting = false;
    }

    void Update()
    {
        if (controller.isGrounded)
        {
            groundedBufferTimer = 0.15f;
            if (velocity.y < 0f) velocity.y = -2f;
        }
        else
        {
            groundedBufferTimer -= Time.deltaTime;
        }

        float x = 0f;
        float z = 0f;
        bool jumpPressed = false;
        bool forwardPressed = false;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) x -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) x += 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) z += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) z -= 1f;

            forwardPressed = Keyboard.current.wKey.wasPressedThisFrame ||
                             Keyboard.current.upArrowKey.wasPressedThisFrame;
            jumpPressed = Keyboard.current.spaceKey.wasPressedThisFrame;
        }

        // 앞으로 가기(W / ↑) 더블탭 감지
        if (forwardPressed)
        {
            if (Time.time - lastForwardTapTime <= doubleTapWindow)
            {
                isDoubleTapSprinting = true;
                lastForwardTapTime = float.NegativeInfinity;
            }
            else
            {
                lastForwardTapTime = Time.time;
            }
        }

        // 앞으로 가는 입력을 떼거나 뒤로 누르면 가속 해제
        if (z <= 0f)
        {
            isDoubleTapSprinting = false;
        }

        Vector3 forward = cameraTransform != null ? cameraTransform.forward : transform.forward;
        Vector3 right = cameraTransform != null ? cameraTransform.right : transform.right;
        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();

        Vector3 move = (right * x + forward * z).normalized;
        float targetSpeed = isDoubleTapSprinting ? sprintSpeed : walkSpeed;
        Vector3 targetVelocity = move * targetSpeed;

        bool isAccelerating = move.sqrMagnitude > 0.01f &&
                              currentHorizontalVelocity.sqrMagnitude <= targetVelocity.sqrMagnitude;
        float rate = isAccelerating ? acceleration : deceleration;
        if (!controller.isGrounded)
        {
            rate *= airControl;
        }

        currentHorizontalVelocity = Vector3.MoveTowards(
            currentHorizontalVelocity,
            targetVelocity,
            rate * Time.deltaTime
        );

        if (jumpPressed && groundedBufferTimer > 0f)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            groundedBufferTimer = 0f;
        }

        velocity.y += gravity * Time.deltaTime;

        Vector3 finalMove = currentHorizontalVelocity + Vector3.up * velocity.y;
        controller.Move(finalMove * Time.deltaTime);
    }
}
