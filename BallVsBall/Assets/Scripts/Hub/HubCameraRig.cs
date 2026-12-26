using UnityEngine;
using UnityEngine.InputSystem;

public class HubCameraRig : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 lookOffset = new Vector3(0f, 1.8f, 0f);
    [SerializeField] private float distance = 11.5f;
    [SerializeField] private float minDistance = 7f;
    [SerializeField] private float maxDistance = 17f;
    [SerializeField] private float yaw;
    [SerializeField] private float pitch = 24f;
    [SerializeField] private float minPitch = 10f;
    [SerializeField] private float maxPitch = 55f;
    [SerializeField] private float orbitSensitivity = 0.22f;
    [SerializeField] private float zoomSensitivity = 0.85f;
    [SerializeField] private float followLerp = 12f;
    [SerializeField] private float minCameraY = 1.2f;

    public bool OrbitLocked { get; set; }

    private Vector3 lastPivot;
    private bool settled;

    private void Start()
    {
        SnapBehindTarget();
    }

    public void SnapBehindTarget()
    {
        if (target == null)
        {
            return;
        }

        yaw = target.eulerAngles.y;
        Vector3 pivot = target.position + lookOffset;
        Vector3 pos = ComputeDesiredPosition(pivot);
        transform.position = pos;
        transform.LookAt(pivot);
        lastPivot = pivot;
        settled = true;
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            return;
        }

        bool inputChanged = false;
        bool canOrbit = !OrbitLocked && !StartScreenOverlay.IsActive;
        Mouse mouse = Mouse.current;
        if (canOrbit && mouse != null)
        {
            if (mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                if (delta.sqrMagnitude > 0.0001f)
                {
                    yaw += delta.x * orbitSensitivity;
                    pitch = Mathf.Clamp(pitch - delta.y * orbitSensitivity, minPitch, maxPitch);
                    inputChanged = true;
                }
            }

            float scrollY = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.01f)
            {
                float nextDistance = Mathf.Clamp(distance - Mathf.Sign(scrollY) * zoomSensitivity, minDistance, maxDistance);
                if (!Mathf.Approximately(nextDistance, distance))
                {
                    distance = nextDistance;
                    inputChanged = true;
                }
            }
        }

        if (canOrbit)
        {
            Vector2 stickOrbit = Ps4InputHelper.GetCameraOrbitVector();
            if (stickOrbit.sqrMagnitude > 0.0001f)
            {
                float stickSpeed = 135f * Time.deltaTime;
                yaw += stickOrbit.x * stickSpeed;
                pitch = Mathf.Clamp(pitch - stickOrbit.y * (stickSpeed * 0.72f), minPitch, maxPitch);
                inputChanged = true;
            }

            float zoomAxis = Ps4InputHelper.GetZoomAxis();
            if (Mathf.Abs(zoomAxis) > 0.01f)
            {
                float nextDistance = Mathf.Clamp(distance - zoomAxis * (zoomSensitivity * 8f) * Time.deltaTime, minDistance, maxDistance);
                if (!Mathf.Approximately(nextDistance, distance))
                {
                    distance = nextDistance;
                    inputChanged = true;
                }
            }
        }

        Vector3 pivot = target.position + lookOffset;
        if (!inputChanged && settled && (pivot - lastPivot).sqrMagnitude < 0.00001f)
        {
            return;
        }

        Vector3 desiredPosition = ComputeDesiredPosition(pivot);
        if ((transform.position - desiredPosition).sqrMagnitude < 0.00005f && (pivot - lastPivot).sqrMagnitude < 0.00001f)
        {
            transform.position = desiredPosition;
            transform.LookAt(pivot);
            lastPivot = pivot;
            settled = true;
            return;
        }

        float blend = 1f - Mathf.Exp(-followLerp * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, desiredPosition, blend);
        transform.LookAt(pivot);
        lastPivot = pivot;
        settled = false;
    }

    private Vector3 ComputeDesiredPosition(Vector3 pivot)
    {
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 position = pivot - rotation * Vector3.forward * distance;
        position.y = Mathf.Max(position.y, minCameraY);
        return position;
    }
}
