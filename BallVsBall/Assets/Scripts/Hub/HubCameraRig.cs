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
        transform.position = ComputeDesiredPosition(pivot);
        transform.LookAt(pivot);
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            return;
        }

        Mouse mouse = Mouse.current;
        if (!OrbitLocked && mouse != null)
        {
            if (mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                yaw += delta.x * orbitSensitivity;
                pitch = Mathf.Clamp(pitch - delta.y * orbitSensitivity, minPitch, maxPitch);
            }

            float scrollY = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.01f)
            {
                distance = Mathf.Clamp(distance - Mathf.Sign(scrollY) * zoomSensitivity, minDistance, maxDistance);
            }
        }

        Vector3 pivot = target.position + lookOffset;
        Vector3 desiredPosition = ComputeDesiredPosition(pivot);
        float blend = 1f - Mathf.Exp(-followLerp * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, desiredPosition, blend);
        transform.LookAt(pivot);
    }

    private Vector3 ComputeDesiredPosition(Vector3 pivot)
    {
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 position = pivot - rotation * Vector3.forward * distance;
        position.y = Mathf.Max(position.y, minCameraY);
        return position;
    }
}
