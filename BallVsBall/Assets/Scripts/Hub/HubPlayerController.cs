using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class HubPlayerController : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 8f;
    [SerializeField] private float rotationSpeed = 12f;
    [SerializeField] private float jumpHeight = 1.6f;
    [SerializeField] private float gravity = -22f;
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private Transform visualRoot;
    [SerializeField] private float bobAmplitude = 0.06f;
    [SerializeField] private float bobFrequency = 11f;
    [SerializeField] private float fallResetY = -5f;

    public bool MovementLocked { get; set; }

    private CharacterController controller;
    private Vector3 spawnPosition;
    private float spawnYaw;
    private Vector3 visualBaseLocalPos;
    private float verticalVelocity;
    private float bobTimer;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        spawnPosition = transform.position;
        spawnYaw = transform.eulerAngles.y;
        if (visualRoot != null)
        {
            visualBaseLocalPos = visualRoot.localPosition;
        }
    }

    private void Start()
    {
        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (GameProgressionManager.Instance != null && GameProgressionManager.Instance.HasSavedHubTransform)
        {
            Teleport(GameProgressionManager.Instance.SavedHubPosition, GameProgressionManager.Instance.SavedHubYaw);
            if (cameraTransform != null && cameraTransform.TryGetComponent(out HubCameraRig rig))
            {
                rig.SnapBehindTarget();
            }
        }
    }

    private void Update()
    {
        Vector2 input = Vector2.zero;
        bool jumpPressed = false;
        bool canControl = !MovementLocked && !StartScreenOverlay.IsActive && !Ps4InputHelper.IsInputConsumedThisFrame;

        if (canControl)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)
                {
                    input.y += 1f;
                }

                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
                {
                    input.y -= 1f;
                }

                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed)
                {
                    input.x += 1f;
                }

                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)
                {
                    input.x -= 1f;
                }

                jumpPressed = keyboard.spaceKey.wasPressedThisFrame;
            }

            Vector2 padMove = Ps4InputHelper.GetMoveVector();
            if (padMove.sqrMagnitude > input.sqrMagnitude)
            {
                input = padMove;
            }

            if (Ps4InputHelper.WasCrossPressed())
            {
                jumpPressed = true;
            }
        }

        if (input.sqrMagnitude > 1f)
        {
            input.Normalize();
        }

        Vector3 forward = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
        Vector3 right = cameraTransform != null ? cameraTransform.right : Vector3.right;
        forward.y = 0f;
        right.y = 0f;
        forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
        right = right.sqrMagnitude > 0.0001f ? right.normalized : Vector3.right;

        Vector3 moveDirection = forward * input.y + right * input.x;

        if (controller.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        if (controller.isGrounded && jumpPressed)
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        verticalVelocity += gravity * Time.deltaTime;
        Vector3 velocity = moveDirection * moveSpeed + Vector3.up * verticalVelocity;
        controller.Move(velocity * Time.deltaTime);

        if (moveDirection.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(moveDirection, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
        }

        UpdateVisualBob(moveDirection.magnitude, controller.isGrounded);

        if (transform.position.y < fallResetY)
        {
            Teleport(spawnPosition, spawnYaw);
        }
    }

    private void Teleport(Vector3 position, float yaw)
    {
        controller.enabled = false;
        transform.position = position;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        verticalVelocity = 0f;
        controller.enabled = true;
    }

    private void UpdateVisualBob(float moveAmount, bool grounded)
    {
        if (visualRoot == null)
        {
            return;
        }

        Vector3 targetLocalPos = visualBaseLocalPos;
        if (grounded && moveAmount > 0.1f)
        {
            bobTimer += Time.deltaTime * bobFrequency * moveAmount;
            targetLocalPos.y += Mathf.Abs(Mathf.Sin(bobTimer)) * bobAmplitude;
        }
        else
        {
            bobTimer = 0f;
        }

        visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, targetLocalPos, 14f * Time.deltaTime);
    }
}
