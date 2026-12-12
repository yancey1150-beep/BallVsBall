using UnityEngine;
using UnityEngine.InputSystem;

public class HubInteractor : MonoBehaviour
{
    [SerializeField] private float interactRadius = 2.6f;
    [SerializeField] private LayerMask interactMask = ~0;
    [SerializeField] private HubUiController uiController;

    private readonly Collider[] overlapBuffer = new Collider[24];
    private IHubInteractable currentTarget;

    private void Update()
    {
        if (uiController == null)
        {
            return;
        }

        if (uiController.IsModalOpen)
        {
            currentTarget = null;
            uiController.SetInteractPrompt(null);
            return;
        }

        currentTarget = FindNearestInteractable();
        uiController.SetInteractPrompt(currentTarget != null ? currentTarget.GetPromptText() : null);

        Keyboard keyboard = Keyboard.current;
        if (currentTarget != null && keyboard != null && keyboard.eKey.wasPressedThisFrame)
        {
            currentTarget.Interact(uiController, transform);
        }
    }

    private IHubInteractable FindNearestInteractable()
    {
        Vector3 origin = transform.position + Vector3.up;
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
