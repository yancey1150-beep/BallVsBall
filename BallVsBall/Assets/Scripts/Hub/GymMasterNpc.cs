using UnityEngine;

public class GymMasterNpc : MonoBehaviour, IHubInteractable
{
    [SerializeField] private MasterChallengeData challenge = new MasterChallengeData();
    [SerializeField] private Transform promptPoint;
    [SerializeField] private TextMesh statusBannerText;
    [SerializeField] private Transform emblemRoot;
    [SerializeField] private float emblemSpinSpeed = 32f;
    [SerializeField] private float emblemBobAmplitude = 0.14f;
    [SerializeField] private float emblemBobFrequency = 2.1f;
    [SerializeField] private Color rewardBannerColor = new Color(1f, 0.87f, 0.34f, 1f);
    [SerializeField] private Color clearedBannerColor = new Color(0.36f, 0.94f, 0.58f, 1f);

    public MasterChallengeData Challenge => challenge;

    private Vector3 emblemBaseLocalPos;
    private string cachedPromptText;

    private void Awake()
    {
        if (emblemRoot != null)
        {
            emblemBaseLocalPos = emblemRoot.localPosition;
        }
    }

    private void Start()
    {
        if (GameProgressionManager.Instance != null)
        {
            GameProgressionManager.Instance.OnProgressionChanged += RefreshBanner;
        }

        RefreshBanner();
    }

    private void OnDestroy()
    {
        if (GameProgressionManager.Instance != null)
        {
            GameProgressionManager.Instance.OnProgressionChanged -= RefreshBanner;
        }
    }

    private void Update()
    {
        if (emblemRoot == null)
        {
            return;
        }

        emblemRoot.Rotate(Vector3.up, emblemSpinSpeed * Time.deltaTime, Space.Self);
        Vector3 pos = emblemBaseLocalPos;
        pos.y += Mathf.Sin(Time.time * emblemBobFrequency) * emblemBobAmplitude;
        emblemRoot.localPosition = pos;
    }

    public bool IsDefeated()
    {
        return GameProgressionManager.Instance != null
            && challenge != null
            && GameProgressionManager.Instance.IsMasterDefeated(challenge.MasterId);
    }

    public string GetPromptText()
    {
        if (cachedPromptText == null)
        {
            UpdateCachedPrompt(IsDefeated());
        }

        return cachedPromptText;
    }

    public Vector3 GetInteractionPoint()
    {
        return promptPoint != null ? promptPoint.position : transform.position;
    }

    public void Interact(HubUiController ui, Transform playerTransform)
    {
        if (ui != null)
        {
            ui.OpenMasterDialogue(this, playerTransform);
        }
    }

    public void RefreshBanner()
    {
        bool cleared = IsDefeated();
        UpdateCachedPrompt(cleared);
        if (statusBannerText == null || challenge == null)
        {
            return;
        }

        statusBannerText.text = cleared
            ? $"CLEARED | {challenge.FormatRewardLabel()}"
            : $"{challenge.FormatMatchRule()} | {challenge.FormatRewardLabel()}";
        statusBannerText.color = cleared ? clearedBannerColor : rewardBannerColor;
    }

    private void UpdateCachedPrompt(bool cleared)
    {
        if (challenge == null)
        {
            cachedPromptText = "[□ / E] Challenge Gym Master";
            return;
        }

        cachedPromptText = cleared
            ? $"[□ / E] Rematch {challenge.DisplayName}"
            : $"[□ / E] Challenge {challenge.DisplayName}";
    }
}
