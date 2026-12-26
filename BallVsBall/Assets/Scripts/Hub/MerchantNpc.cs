using UnityEngine;

public class MerchantNpc : MonoBehaviour, IHubInteractable
{
    [SerializeField] private string speakerName = "Merchant";
    [SerializeField] private string speakerTitle = "PLAYER SHOP";
    [TextArea(2, 4)]
    [SerializeField] private string greeting = "Welcome to the Player Shop! Beat Gym Masters around the plaza to earn Coins, then unlock new balls with unique passives.";
    [SerializeField] private Transform promptPoint;

    public string SpeakerName => speakerName;
    public string SpeakerTitle => speakerTitle;
    public string Greeting => greeting;

    public string GetPromptText()
    {
        return "[□ / E] Talk to Merchant (Player Shop)";
    }

    public Vector3 GetInteractionPoint()
    {
        return promptPoint != null ? promptPoint.position : transform.position;
    }

    public void Interact(HubUiController ui, Transform playerTransform)
    {
        if (ui != null)
        {
            ui.OpenMerchantDialogue(this);
        }
    }
}
