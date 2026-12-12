using System;
using UnityEngine;

public class CameraController : MonoBehaviour
{
    public enum CameraMode
    {
        TopDown,
        FollowBall,
        Panoramic
    }

    [SerializeField] private CameraMode currentMode = CameraMode.Panoramic;
    [SerializeField] private Vector3 panoramicPosition = new Vector3(0f, 19f, -17f);
    [SerializeField] private Vector3 panoramicEuler = new Vector3(49f, 0f, 0f);
    [SerializeField] private Vector3 topDownPosition = new Vector3(0f, 26f, -0.01f);
    [SerializeField] private Vector3 topDownEuler = new Vector3(90f, 0f, 0f);
    [SerializeField] private Vector3 followOffset = new Vector3(0f, 8.5f, -9.5f);
    [SerializeField] private float followLookHeight = 0.25f;
    [SerializeField] private float transitionSpeed = 7f;
    [SerializeField] private Transform followTarget;

    public CameraMode CurrentMode => currentMode;
    public event Action<CameraMode> OnCameraModeChanged;

    public void SetFollowTarget(Transform target)
    {
        followTarget = target;
    }

    public void SetMode(CameraMode mode)
    {
        currentMode = mode;
        OnCameraModeChanged?.Invoke(currentMode);
    }

    public void SetTopDown()
    {
        SetMode(CameraMode.TopDown);
    }

    public void SetFollowBall()
    {
        SetMode(CameraMode.FollowBall);
    }

    public void SetPanoramic()
    {
        SetMode(CameraMode.Panoramic);
    }

    private void LateUpdate()
    {
        GetTargetPose(out Vector3 targetPosition, out Quaternion targetRotation);
        float t = 1f - Mathf.Exp(-transitionSpeed * Time.unscaledDeltaTime);
        transform.position = Vector3.Lerp(transform.position, targetPosition, t);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, t);
    }

    private void GetTargetPose(out Vector3 targetPosition, out Quaternion targetRotation)
    {
        if (currentMode == CameraMode.TopDown)
        {
            targetPosition = topDownPosition;
            targetRotation = Quaternion.Euler(topDownEuler);
            return;
        }

        if (currentMode == CameraMode.FollowBall && followTarget != null && followTarget.gameObject.activeInHierarchy)
        {
            targetPosition = followTarget.position + followOffset;
            Vector3 lookPoint = followTarget.position + Vector3.up * followLookHeight;
            targetRotation = Quaternion.LookRotation((lookPoint - targetPosition).normalized, Vector3.up);
            return;
        }

        targetPosition = panoramicPosition;
        targetRotation = Quaternion.Euler(panoramicEuler);
    }
}
