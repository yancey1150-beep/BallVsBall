using System;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class HubUiController : MonoBehaviour
{
    [Serializable]
    public class ShopSlotRefs
    {
        public Image cardBackground;
        public Image swatchImage;
        public GameObject swatchBadge;
        public Text nameText;
        public Text statsText;
        public Text passiveText;
        public Button actionButton;
        public Image actionButtonImage;
        public Text actionButtonText;
    }

    [SerializeField] private HubPlayerController playerController;
    [SerializeField] private HubCameraRig cameraRig;
    [SerializeField] private Text coinsText;
    [SerializeField] private Text unlockedText;
    [SerializeField] private Image badgeBackground;
    [SerializeField] private Text badgeText;
    [SerializeField] private Text objectiveText;
    [SerializeField] private GameObject promptRoot;
    [SerializeField] private Text promptText;
    [SerializeField] private GameObject dialogueRoot;
    [SerializeField] private Text dialogueSpeakerText;
    [SerializeField] private Text dialogueSubtitleText;
    [SerializeField] private Text dialogueBodyText;
    [SerializeField] private Text dialogueMetaText;
    [SerializeField] private Button dialoguePrimaryButton;
    [SerializeField] private Text dialoguePrimaryLabel;
    [SerializeField] private Button dialogueCloseButton;
    [SerializeField] private GameObject shopRoot;
    [SerializeField] private Text shopCoinsText;
    [SerializeField] private Text shopFeedbackText;
    [SerializeField] private Button shopCloseButton;
    [SerializeField] private ShopSlotRefs[] shopSlots;
    [SerializeField] private Color ownedCardColor = new Color(0.14f, 0.25f, 0.20f, 0.96f);
    [SerializeField] private Color availableCardColor = new Color(0.16f, 0.20f, 0.28f, 0.96f);
    [SerializeField] private Color lockedCardColor = new Color(0.12f, 0.14f, 0.19f, 0.92f);
    [SerializeField] private Color ownedButtonColor = new Color(0.20f, 0.56f, 0.36f, 0.90f);
    [SerializeField] private Color buyButtonColor = new Color(0.90f, 0.64f, 0.14f, 1f);
    [SerializeField] private Color disabledButtonColor = new Color(0.28f, 0.30f, 0.36f, 0.85f);
    [SerializeField] private Color badgeEarnedBg = new Color(0.84f, 0.62f, 0.12f, 0.96f);
    [SerializeField] private Color badgePendingBg = new Color(0.14f, 0.17f, 0.24f, 0.90f);
    [SerializeField] private Color feedbackSuccessColor = new Color(0.38f, 0.92f, 0.58f, 1f);
    [SerializeField] private Color feedbackErrorColor = new Color(0.96f, 0.56f, 0.32f, 1f);

    public bool IsModalOpen => (dialogueRoot != null && dialogueRoot.activeSelf) || (shopRoot != null && shopRoot.activeSelf);

    private Action pendingPrimaryAction;

    private void Awake()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (dialoguePrimaryButton != null)
        {
            dialoguePrimaryButton.onClick.AddListener(HandleDialoguePrimaryClicked);
        }

        if (dialogueCloseButton != null)
        {
            dialogueCloseButton.onClick.AddListener(CloseAllModals);
        }

        if (shopCloseButton != null)
        {
            shopCloseButton.onClick.AddListener(CloseAllModals);
        }

        if (shopSlots != null)
        {
            for (int i = 0; i < shopSlots.Length; i++)
            {
                int ballIndex = i;
                if (shopSlots[i] != null && shopSlots[i].actionButton != null)
                {
                    shopSlots[i].actionButton.onClick.AddListener(() => HandleBuyBallClicked(ballIndex));
                }
            }
        }
    }

    private void Start()
    {
        if (GameProgressionManager.Instance != null)
        {
            GameProgressionManager.Instance.OnProgressionChanged += RefreshAll;
        }

        CloseAllModals();
        SetInteractPrompt(null);
        RefreshAll();
    }

    private void OnDestroy()
    {
        if (GameProgressionManager.Instance != null)
        {
            GameProgressionManager.Instance.OnProgressionChanged -= RefreshAll;
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (IsModalOpen && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            CloseAllModals();
        }
    }

    public void SetInteractPrompt(string text)
    {
        bool show = !IsModalOpen && !string.IsNullOrEmpty(text);
        if (promptRoot != null)
        {
            promptRoot.SetActive(show);
        }

        if (show && promptText != null)
        {
            promptText.text = text;
        }
    }

    public void OpenMerchantDialogue(MerchantNpc merchant)
    {
        if (merchant == null)
        {
            return;
        }

        int unlocked = GameProgressionManager.Instance != null ? GameProgressionManager.Instance.UnlockedCount : 1;
        int coins = GameProgressionManager.Instance != null ? GameProgressionManager.Instance.Coins : 0;

        ShowDialogue(
            merchant.SpeakerName,
            merchant.SpeakerTitle,
            merchant.Greeting,
            $"Your Coins: {coins}   |   Balls Owned: {unlocked}/{BallCatalog.All.Length}",
            "OPEN SHOP",
            OpenShop);
    }

    public void OpenMasterDialogue(GymMasterNpc master, Transform playerTransform)
    {
        if (master == null || master.Challenge == null)
        {
            return;
        }

        MasterChallengeData data = master.Challenge;
        bool cleared = master.IsDefeated();
        string body = cleared && !string.IsNullOrEmpty(data.VictoryDialogue) ? data.VictoryDialogue : data.Greeting;
        string lineup = FormatLineup(data.EnemyBallIndices);
        string statusTag = cleared ? "  [CLEARED]" : string.Empty;
        string meta = $"Rule: {data.FormatMatchRule()}   |   Reward: {data.FormatRewardLabel()}   |   Pool: {lineup}";

        Vector3 returnPos = playerTransform != null ? playerTransform.position : Vector3.zero;
        float returnYaw = playerTransform != null ? playerTransform.eulerAngles.y : 0f;

        ShowDialogue(
            data.DisplayName,
            $"{data.StageLabel}{statusTag}",
            body,
            meta,
            cleared ? "REMATCH" : "CHALLENGE",
            () => LaunchChallenge(data, returnPos, returnYaw));
    }

    public void OpenShop()
    {
        if (dialogueRoot != null)
        {
            dialogueRoot.SetActive(false);
        }

        if (shopRoot != null)
        {
            shopRoot.SetActive(true);
        }

        if (shopFeedbackText != null)
        {
            shopFeedbackText.text = "Purchase balls with Coins won from Gym Masters.";
            shopFeedbackText.color = new Color(0.80f, 0.85f, 0.92f, 1f);
        }

        SetInteractPrompt(null);
        SetInputLocked(true);
        RefreshShop();
    }

    public void CloseAllModals()
    {
        pendingPrimaryAction = null;

        if (dialogueRoot != null)
        {
            dialogueRoot.SetActive(false);
        }

        if (shopRoot != null)
        {
            shopRoot.SetActive(false);
        }

        SetInputLocked(false);
    }

    private void ShowDialogue(
        string speaker,
        string subtitle,
        string body,
        string meta,
        string primaryLabel,
        Action primaryAction)
    {
        if (shopRoot != null)
        {
            shopRoot.SetActive(false);
        }

        if (dialogueSpeakerText != null)
        {
            dialogueSpeakerText.text = speaker;
        }

        if (dialogueSubtitleText != null)
        {
            dialogueSubtitleText.text = subtitle;
        }

        if (dialogueBodyText != null)
        {
            dialogueBodyText.text = body;
        }

        if (dialogueMetaText != null)
        {
            dialogueMetaText.text = meta;
        }

        if (dialoguePrimaryLabel != null)
        {
            dialoguePrimaryLabel.text = primaryLabel;
        }

        pendingPrimaryAction = primaryAction;

        if (dialogueRoot != null)
        {
            dialogueRoot.SetActive(true);
        }

        SetInteractPrompt(null);
        SetInputLocked(true);
    }

    private void HandleDialoguePrimaryClicked()
    {
        Action action = pendingPrimaryAction;
        pendingPrimaryAction = null;
        action?.Invoke();
    }

    private void HandleBuyBallClicked(int ballIndex)
    {
        if (GameProgressionManager.Instance == null)
        {
            return;
        }

        bool purchased = GameProgressionManager.Instance.TryPurchaseBall(ballIndex, out string feedback);
        if (shopFeedbackText != null)
        {
            shopFeedbackText.text = feedback;
            shopFeedbackText.color = purchased ? feedbackSuccessColor : feedbackErrorColor;
        }

        RefreshAll();
    }

    private void LaunchChallenge(MasterChallengeData data, Vector3 returnPos, float returnYaw)
    {
        CloseAllModals();
        if (GameProgressionManager.Instance != null)
        {
            GameProgressionManager.Instance.StartChallenge(data, returnPos, returnYaw);
        }
    }

    private void RefreshAll()
    {
        RefreshHud();
        if (shopRoot != null && shopRoot.activeSelf)
        {
            RefreshShop();
        }
    }

    private void RefreshHud()
    {
        GameProgressionManager progression = GameProgressionManager.Instance;
        int coins = progression != null ? progression.Coins : 0;
        int unlocked = progression != null ? progression.UnlockedCount : 1;
        bool hasBadge = progression != null && progression.HasVictoryBadge;

        if (coinsText != null)
        {
            coinsText.text = $"COINS: {coins}";
        }

        if (unlockedText != null)
        {
            unlockedText.text = $"BALLS: {unlocked}/{BallCatalog.All.Length}";
        }

        if (badgeBackground != null)
        {
            badgeBackground.color = hasBadge ? badgeEarnedBg : badgePendingBg;
        }

        if (badgeText != null)
        {
            badgeText.text = hasBadge ? "BADGE: EARNED" : "BADGE: LOCKED";
        }

        if (objectiveText != null)
        {
            objectiveText.text = BuildObjectiveText(progression, coins, unlocked, hasBadge);
        }
    }

    private void RefreshShop()
    {
        GameProgressionManager progression = GameProgressionManager.Instance;
        int coins = progression != null ? progression.Coins : 0;

        if (shopCoinsText != null)
        {
            shopCoinsText.text = $"COINS: {coins}";
        }

        if (shopSlots == null)
        {
            return;
        }

        for (int i = 0; i < shopSlots.Length && i < BallCatalog.All.Length; i++)
        {
            ShopSlotRefs slot = shopSlots[i];
            BallCatalogEntry entry = BallCatalog.All[i];
            if (slot == null)
            {
                continue;
            }

            bool owned = progression != null ? progression.IsBallUnlocked(i) : entry.IsStarter;
            bool affordable = !owned && coins >= entry.Price;

            if (slot.cardBackground != null)
            {
                slot.cardBackground.color = owned
                    ? ownedCardColor
                    : (affordable ? availableCardColor : lockedCardColor);
            }

            if (slot.swatchBadge != null)
            {
                slot.swatchBadge.SetActive(entry.HasWhiteBadge);
            }

            if (slot.nameText != null)
            {
                slot.nameText.text = entry.IsStarter ? $"{entry.DisplayName} (Starter)" : entry.DisplayName;
            }

            if (slot.statsText != null)
            {
                slot.statsText.text = entry.StatsSummary;
            }

            if (slot.passiveText != null)
            {
                slot.passiveText.text = entry.PassiveSummary;
            }

            if (slot.actionButton != null)
            {
                slot.actionButton.interactable = affordable;
            }

            if (slot.actionButtonImage != null)
            {
                slot.actionButtonImage.color = owned
                    ? ownedButtonColor
                    : (affordable ? buyButtonColor : disabledButtonColor);
            }

            if (slot.actionButtonText != null)
            {
                slot.actionButtonText.text = owned ? "OWNED" : $"BUY - {entry.Price} COINS";
            }
        }
    }

    private void SetInputLocked(bool locked)
    {
        if (playerController != null)
        {
            playerController.MovementLocked = locked;
        }

        if (cameraRig != null)
        {
            cameraRig.OrbitLocked = locked;
        }
    }

    private static string BuildObjectiveText(GameProgressionManager progression, int coins, int unlocked, bool hasBadge)
    {
        if (progression == null)
        {
            return "Explore the plaza: visit the Player Shop or challenge a Gym Master.";
        }

        if (!progression.IsMasterDefeated("master_beginner"))
        {
            return "Next: Challenge Master 1 (Beginner) on the right for 100 Coins.";
        }

        if (unlocked <= 1 && coins >= 100)
        {
            return "Next: Visit the PLAYER SHOP on the left to unlock a new ball.";
        }

        if (!progression.IsMasterDefeated("master_normal"))
        {
            return "Next: Defeat Master 2 (Normal, Best of 3) for 200 Coins.";
        }

        if (!hasBadge)
        {
            return "Next: Defeat Master 3 (Boss, Best of 3) to win the Victory Badge.";
        }

        if (unlocked < BallCatalog.All.Length)
        {
            return "Victory Badge earned! Rematch masters to unlock all 8 balls.";
        }

        return "Champion! Victory Badge earned and all 8 balls unlocked.";
    }

    private static string FormatLineup(int[] indices)
    {
        if (indices == null || indices.Length == 0)
        {
            return "Random";
        }

        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < indices.Length; i++)
        {
            BallCatalogEntry entry = BallCatalog.GetByIndex(indices[i]);
            if (entry == null)
            {
                continue;
            }

            if (sb.Length > 0)
            {
                sb.Append(", ");
            }

            sb.Append(entry.DisplayName);
        }

        return sb.Length > 0 ? sb.ToString() : "Random";
    }
}
