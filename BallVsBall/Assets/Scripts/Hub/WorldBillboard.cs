using UnityEngine;

public class WorldBillboard : MonoBehaviour
{
    [SerializeField] private bool yAxisOnly = true;

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }

        Vector3 direction = transform.position - cam.transform.position;
        if (yAxisOnly)
        {
            direction.y = 0f;
        }

        if (direction.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        }
    }
}
