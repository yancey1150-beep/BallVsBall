using UnityEngine;

public class WorldBillboard : MonoBehaviour
{
    [SerializeField] private bool yAxisOnly = true;

    private Transform cachedCameraTransform;
    private Vector3 lastCameraPosition;
    private bool hasOriented;

    private void LateUpdate()
    {
        if (cachedCameraTransform == null || !cachedCameraTransform.gameObject.activeInHierarchy)
        {
            Camera cam = Camera.main;
            cachedCameraTransform = cam != null ? cam.transform : null;
            hasOriented = false;
            if (cachedCameraTransform == null)
            {
                return;
            }
        }

        Vector3 camPos = cachedCameraTransform.position;
        if (hasOriented && !transform.hasChanged && (camPos - lastCameraPosition).sqrMagnitude < 0.0001f)
        {
            return;
        }

        Vector3 direction = transform.position - camPos;
        if (yAxisOnly)
        {
            direction.y = 0f;
        }

        if (direction.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        }

        lastCameraPosition = camPos;
        transform.hasChanged = false;
        hasOriented = true;
    }
}
