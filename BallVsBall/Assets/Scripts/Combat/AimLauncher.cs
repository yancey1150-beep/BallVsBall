using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

[RequireComponent(typeof(LineRenderer))]
public class AimLauncher : MonoBehaviour
{
    [SerializeField] private BallBase targetBall;
    [SerializeField] private Camera aimCamera;
    [SerializeField] private float minLineLength = 1.2f;
    [SerializeField] private float maxLineLength = 6f;
    [SerializeField] private float lineHeightOffset = 0.05f;
    [SerializeField] private float startWidth = 0.14f;
    [SerializeField] private float endWidth = 0.05f;
    [SerializeField] private bool enableAimingOnStart = true;

    public bool IsAiming => isAiming;
    public event Action<BallBase, Vector3> OnBallLaunched;

    private LineRenderer lineRenderer;
    private Vector3 currentDirection = Vector3.right;
    private float currentLength = 4f;
    private bool isAiming;
    private bool hasBeenInitialized;
    private int ignoreClickUntilFrame = -1;

    private void Reset()
    {
        lineRenderer = GetComponent<LineRenderer>();
        ConfigureLineRenderer();
    }

    private void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        ConfigureLineRenderer();

        if (aimCamera == null)
        {
            aimCamera = Camera.main;
        }
    }

    private void Start()
    {
        if (!hasBeenInitialized)
        {
            SetAimingEnabled(enableAimingOnStart && targetBall != null);
        }
    }

    public void BeginAiming(BallBase ball)
    {
        targetBall = ball;
        currentDirection = Vector3.right;
        currentLength = Mathf.Clamp(4f, minLineLength, maxLineLength);
        ignoreClickUntilFrame = Time.frameCount;
        SetAimingEnabled(targetBall != null && !targetBall.IsDefeated);
    }

    public void SetAimingEnabled(bool enabled)
    {
        hasBeenInitialized = true;
        isAiming = enabled && targetBall != null && !targetBall.IsDefeated;
        lineRenderer.enabled = isAiming;

        if (isAiming)
        {
            UpdateLinePositions();
        }
    }

    private void Update()
    {
        if (!isAiming || targetBall == null || targetBall.IsDefeated)
        {
            if (lineRenderer.enabled)
            {
                SetAimingEnabled(false);
            }
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null || aimCamera == null)
        {
            UpdateLinePositions();
            return;
        }

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            UpdateLinePositions();
            return;
        }

        UpdateAimFromScreenPoint(mouse.position.ReadValue());
        UpdateLinePositions();

        if (Time.frameCount > ignoreClickUntilFrame && mouse.leftButton.wasPressedThisFrame)
        {
            LaunchTarget();
        }
    }

    private void UpdateAimFromScreenPoint(Vector2 screenPoint)
    {
        Vector3 origin = targetBall.transform.position;
        Plane arenaPlane = new Plane(Vector3.up, new Vector3(0f, origin.y, 0f));
        Ray ray = aimCamera.ScreenPointToRay(screenPoint);

        if (!arenaPlane.Raycast(ray, out float enter))
        {
            return;
        }

        Vector3 hitPoint = ray.GetPoint(enter);
        Vector3 delta = hitPoint - origin;
        delta.y = 0f;

        if (delta.sqrMagnitude < 0.0001f)
        {
            return;
        }

        currentDirection = delta.normalized;
        currentLength = Mathf.Clamp(delta.magnitude, minLineLength, maxLineLength);
    }

    private void UpdateLinePositions()
    {
        Vector3 start = targetBall.transform.position + Vector3.up * lineHeightOffset;
        Vector3 end = start + currentDirection * currentLength;
        lineRenderer.SetPosition(0, start);
        lineRenderer.SetPosition(1, end);
    }

    private void LaunchTarget()
    {
        BallBase launchedBall = targetBall;
        Vector3 launchDirection = currentDirection;
        SetAimingEnabled(false);
        launchedBall.Launch(launchDirection);
        OnBallLaunched?.Invoke(launchedBall, launchDirection);
    }

    private void ConfigureLineRenderer()
    {
        if (lineRenderer == null)
        {
            return;
        }

        lineRenderer.useWorldSpace = true;
        lineRenderer.positionCount = 2;
        lineRenderer.startWidth = startWidth;
        lineRenderer.endWidth = endWidth;
        lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
        lineRenderer.receiveShadows = false;
    }
}
