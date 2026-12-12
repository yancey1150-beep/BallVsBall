using UnityEngine;

public interface IHubInteractable
{
    string GetPromptText();
    Vector3 GetInteractionPoint();
    void Interact(HubUiController ui, Transform playerTransform);
}
