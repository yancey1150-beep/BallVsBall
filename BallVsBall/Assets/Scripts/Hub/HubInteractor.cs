using UnityEngine;
using UnityEngine.InputSystem;

public class HubInteractor : MonoBehaviour
{
    [SerializeField] private float interactRadius = 2.6f;
    [SerializeField] private LayerMask interactMask = ~0;
    [SerializeField] private HubUiController uiController;
    [SerializeField] private float pollInterval = 0.1f;

    private const float MoveRefreshThresholdSqr = 0.0225f;

    private readonly Collider[] overlapBuffer = new Collider[24];
    private IHubInteractable currentTarget;
    private Vector3 lastPollPosition;
    private float nextPollTime;
    private bool forceRefresh = true;

    private void Update()
    {
        if (uiController == null)
        {
            return;
        }

        if (uiController.IsModalOpen || StartScreenOverlay.IsActive)
        {
            if (currentTarget != null)
            {
                currentTarget = null;
                uiController.SetInteractPrompt(null);
            }

            forceRefresh = true;
            return;
        }

        Vector3 currentPos = transform.position;
        if (forceRefresh || Time.time >= nextPollTime || (currentPos - lastPollPosition).sqrMagnitude >= MoveRefreshThresholdSqr)
        {
            forceRefresh = false;
            lastPollPosition = currentPos;
            nextPollTime = Time.time + pollInterval;
            currentTarget = FindNearestInteractable(currentPos);
            uiController.SetInteractPrompt(currentTarget != null ? currentTarget.GetPromptText() : null);
        }

        Keyboard keyboard = Keyboard.current;
        bool interactPressed = (keyboard != null && keyboard.eKey.wasPressedThisFrame)
            || Ps4InputHelper.WasSquarePressed();
        if (currentTarget != null && !Ps4InputHelper.IsInputConsumedThisFrame && interactPressed)
        {
            currentTarget.Interact(uiController, transform);
            forceRefresh = true;
        }
    }

    private IHubInteractable FindNearestInteractable(Vector3 position)
    {
        Vector3 origin = position + Vector3.up;
        int hitCount = Physics.OverlapSphereNonAlloc(origin, interactRadius, overlapBuffer, interactMask, QueryTriggerInteraction.Collide);

        IHubInteractable closest = null;
        float closestSqrDist = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = overlapBuffer[i];
            if (col == null)
            {
                continue;
            }

            IHubInteractable candidate = col.GetComponentInParent<IHubInteractable>();
            if (candidate == null)
            {
                continue;
            }

            float sqrDist = (candidate.GetInteractionPoint() - origin).sqrMagnitude;
            if (sqrDist < closestSqrDist)
            {
                closestSqrDist = sqrDist;
                closest = candidate;
            }
        }

        return closest;
    }
}
