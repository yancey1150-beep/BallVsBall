using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class ArenaHudController : MonoBehaviour
{
    [SerializeField] private ArenaManager arenaManager;
    [SerializeField] private CameraController cameraController;
    [SerializeField] private Text timerText;
    [SerializeField] private Text scoreText;
    [SerializeField] private Text roundText;
    [SerializeField] private Text statusText;
    [SerializeField] private Image[] playerHeartIcons;
    [SerializeField] private Image[] enemyHeartIcons;
    [SerializeField] private GameObject matchEndPanel;
    [SerializeField] private Text winnerText;
    [SerializeField] private Text finalScoreText;
    [SerializeField] private Text rewardText;
    [SerializeField] private Button restartButton;
    [SerializeField] private Text restartButtonText;
    [SerializeField] private Button returnToHubButton;
    [SerializeField] private Button topDownButton;
    [SerializeField] private Button followBallButton;
    [SerializeField] private Button panoramicButton;
    [SerializeField] private Button speedToggleButton;
    [SerializeField] private Text speedToggleText;
    [SerializeField] private Color activeHeartColor = new Color(0.93f, 0.26f, 0.30f, 1f);
    [SerializeField] private Color lostHeartColor = new Color(0.28f, 0.30f, 0.36f, 0.55f);
    [SerializeField] private Color activeButtonColor = new Color(0.24f, 0.58f, 0.96f, 1f);
    [SerializeField] private Color doubleSpeedButtonColor = new Color(0.92f, 0.56f, 0.14f, 1f);
    [SerializeField] private Color inactiveButtonColor = new Color(0.16f, 0.19f, 0.25f, 0.88f);
    [SerializeField] private Color rewardWinColor = new Color(0.98f, 0.82f, 0.28f, 1f);
    [SerializeField] private Color rewardLossColor = new Color(0.76f, 0.80f, 0.88f, 1f);

    private int lastDisplayedSeconds = -1;

    private void Awake()
    {
        if (restartButtonText == null && restartButton != null)
        {
            restartButtonText = restartButton.GetComponentInChildren<Text>(true);
        }
    }

    private void OnEnable()
    {
        lastDisplayedSeconds = -1;
        if (arenaManager != null)
        {
            arenaManager.OnStateChanged += HandleStateChanged;
            arenaManager.OnScoreChanged += HandleScoreChanged;
            arenaManager.OnTimerChanged += HandleTimerChanged;
            arenaManager.OnStatusMessageChanged += HandleStatusChanged;
            arenaManager.OnMatchEnded += HandleMatchEnded;
            arenaManager.OnSpeedChanged += HandleSpeedChanged;
        }

        if (cameraController != null)
        {
            cameraController.OnCameraModeChanged += HandleCameraModeChanged;
        }
    }

    private void OnDisable()
    {
        if (arenaManager != null)
        {
            arenaManager.OnStateChanged -= HandleStateChanged;
            arenaManager.OnScoreChanged -= HandleScoreChanged;
            arenaManager.OnTimerChanged -= HandleTimerChanged;
            arenaManager.OnStatusMessageChanged -= HandleStatusChanged;
            arenaManager.OnMatchEnded -= HandleMatchEnded;
            arenaManager.OnSpeedChanged -= HandleSpeedChanged;
        }

        if (cameraController != null)
        {
            cameraController.OnCameraModeChanged -= HandleCameraModeChanged;
        }
    }

    private void Start()
    {
        if (arenaManager != null)
        {
            HandleScoreChanged(
                arenaManager.PlayerWins,
                arenaManager.EnemyWins,
                arenaManager.PlayerHearts,
                arenaManager.EnemyHearts,
                arenaManager.CurrentRound);
            HandleTimerChanged(arenaManager.RemainingTime);
            HandleStatusChanged(arenaManager.StatusMessage);
            HandleStateChanged(arenaManager.CurrentState);
            HandleSpeedChanged(arenaManager.CurrentTimeScale);
        }

        if (cameraController != null)
        {
            HandleCameraModeChanged(cameraController.CurrentMode);
        }

        EnsureSpecialAbilityHud();
        EnsureCornerHealthBarsHud();
        EnsureBallRoleIndicatorsHud();
        OptimizeArenaScene();
    }

    private void OptimizeArenaScene()
    {
        GetHudContainer(out RectTransform canvasRoot, out _);
        if (canvasRoot != null)
        {
            HashSet<Graphic> interactiveGraphics = new();
            Selectable[] selectables = canvasRoot.GetComponentsInChildren<Selectable>(true);
            for (int i = 0; i < selectables.Length; i++)
            {
                if (selectables[i].targetGraphic != null)
                {
                    interactiveGraphics.Add(selectables[i].targetGraphic);
                }

                if (selectables[i].TryGetComponent(out Graphic ownGraphic))
                {
                    interactiveGraphics.Add(ownGraphic);
                }
            }

            Graphic[] graphics = canvasRoot.GetComponentsInChildren<Graphic>(true);
            for (int i = 0; i < graphics.Length; i++)
            {
                Graphic g = graphics[i];
                if (!g.raycastTarget || interactiveGraphics.Contains(g))
                {
                    continue;
                }

                string objName = g.gameObject.name;
                if (objName == "BallSelectPanel" || objName == "MatchEndPanel" || objName == "Card")
                {
                    continue;
                }

                g.raycastTarget = false;
            }
        }

        GameObject arenaRoot = GameObject.Find("Arena");
        if (arenaRoot != null)
        {
            MeshRenderer[] renderers = arenaRoot.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer r = renderers[i];
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                if (r.gameObject.name.IndexOf("Floor", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            mainCamera.useOcclusionCulling = false;
        }
    }

    private void EnsureSpecialAbilityHud()
    {
        if (arenaManager == null)
        {
            return;
        }

        SpecialAbilityHud existing = GetComponent<SpecialAbilityHud>()
            ?? FindAnyObjectByType<SpecialAbilityHud>(FindObjectsInactive.Include);
        if (existing != null)
        {
            return;
        }

        GetHudContainer(out RectTransform canvasRoot, out Sprite spriteTemplate);
        SpecialAbilityHud specialHud = gameObject.AddComponent<SpecialAbilityHud>();
        specialHud.Initialize(arenaManager, canvasRoot, spriteTemplate);
    }

    private void EnsureCornerHealthBarsHud()
    {
        if (arenaManager == null)
        {
            return;
        }

        CornerHealthBarsHud existing = GetComponent<CornerHealthBarsHud>()
            ?? FindAnyObjectByType<CornerHealthBarsHud>(FindObjectsInactive.Include);
        if (existing != null)
        {
            return;
        }

        GetHudContainer(out RectTransform canvasRoot, out Sprite spriteTemplate);
        CornerHealthBarsHud cornerHud = gameObject.AddComponent<CornerHealthBarsHud>();
        cornerHud.Initialize(arenaManager, canvasRoot, spriteTemplate);
    }

    private void EnsureBallRoleIndicatorsHud()
    {
        if (arenaManager == null)
        {
            return;
        }

        BallRoleIndicatorsHud existing = GetComponent<BallRoleIndicatorsHud>()
            ?? FindAnyObjectByType<BallRoleIndicatorsHud>(FindObjectsInactive.Include);
        if (existing != null)
        {
            return;
        }

        GetHudContainer(out RectTransform canvasRoot, out Sprite spriteTemplate);
        BallRoleIndicatorsHud indicatorHud = gameObject.AddComponent<BallRoleIndicatorsHud>();
        indicatorHud.Initialize(arenaManager, canvasRoot, spriteTemplate);
    }

    private void GetHudContainer(out RectTransform canvasRoot, out Sprite spriteTemplate)
    {
        Canvas canvas = GetComponentInParent<Canvas>() ?? GetComponent<Canvas>();
        canvasRoot = canvas != null ? canvas.GetComponent<RectTransform>() : transform as RectTransform;
        spriteTemplate = speedToggleButton != null && speedToggleButton.image != null
            ? speedToggleButton.image.sprite
            : null;
    }

    private void HandleStateChanged(ArenaManager.MatchState state)
    {
        if (matchEndPanel != null)
        {
            matchEndPanel.SetActive(state == ArenaManager.MatchState.MatchEnd);
        }
    }

    private void HandleScoreChanged(int playerWins, int enemyWins, int playerHearts, int enemyHearts, int round)
    {
        if (scoreText != null)
        {
            scoreText.text = $"{playerWins} : {enemyWins}";
        }

        if (roundText != null && arenaManager != null)
        {
            roundText.text = $"Round {round}/{arenaManager.MaxRounds}";
        }

        UpdateHearts(playerHeartIcons, playerHearts);
        UpdateHearts(enemyHeartIcons, enemyHearts);
    }

    private void HandleTimerChanged(float seconds)
    {
        if (timerText == null)
        {
            return;
        }

        int totalSeconds = Mathf.CeilToInt(Mathf.Max(0f, seconds));
        if (totalSeconds == lastDisplayedSeconds)
        {
            return;
        }

        lastDisplayedSeconds = totalSeconds;
        int minutes = totalSeconds / 60;
        int remainder = totalSeconds % 60;
        timerText.text = $"{minutes:00}:{remainder:00}";
    }

    private void HandleStatusChanged(string message)
    {
        if (statusText == null)
        {
            return;
        }

        statusText.text = message;
        statusText.gameObject.SetActive(!string.IsNullOrEmpty(message));
    }

    private void HandleMatchEnded(bool playerWon, int playerWins, int enemyWins)
    {
        if (matchEndPanel != null)
        {
            matchEndPanel.SetActive(true);
        }

        bool isChallenge = arenaManager != null && arenaManager.IsChallengeMode;

        if (winnerText != null)
        {
            winnerText.text = isChallenge
                ? (playerWon ? "STAGE CLEARED" : "DEFEAT")
                : (playerWon ? "VICTORY" : "DEFEAT");
        }

        if (finalScoreText != null)
        {
            finalScoreText.text = isChallenge
                ? $"{arenaManager.ActiveChallenge.DisplayName}  ({playerWins} : {enemyWins})"
                : $"Final Score  {playerWins} : {enemyWins}";
        }

        if (rewardText != null)
        {
            rewardText.gameObject.SetActive(isChallenge);
            if (isChallenge)
            {
                rewardText.text = arenaManager.LastRewardMessage;
                rewardText.color = playerWon ? rewardWinColor : rewardLossColor;
            }
        }

        if (restartButtonText != null)
        {
            restartButtonText.text = isChallenge ? "REMATCH" : "RESTART";
        }

        if (returnToHubButton != null)
        {
            string hubScene = GameProgressionManager.Instance != null
                ? GameProgressionManager.Instance.HubSceneName
                : "HubScene";
            bool canReturn = isChallenge || Application.CanStreamedLevelBeLoaded(hubScene);
            returnToHubButton.gameObject.SetActive(canReturn);
        }
    }

    private void HandleCameraModeChanged(CameraController.CameraMode mode)
    {
        SetButtonHighlight(topDownButton, mode == CameraController.CameraMode.TopDown);
        SetButtonHighlight(followBallButton, mode == CameraController.CameraMode.FollowBall);
        SetButtonHighlight(panoramicButton, mode == CameraController.CameraMode.Panoramic);
    }

    private void HandleSpeedChanged(float scale)
    {
        bool isFast = scale > 1.01f;
        if (speedToggleText != null)
        {
            speedToggleText.text = isFast ? $"Speed x{scale:0.#}" : "Speed x1";
        }

        if (speedToggleButton != null && speedToggleButton.targetGraphic != null)
        {
            speedToggleButton.targetGraphic.color = isFast ? doubleSpeedButtonColor : inactiveButtonColor;
        }
    }

    private void UpdateHearts(Image[] icons, int remaining)
    {
        if (icons == null)
        {
            return;
        }

        int maxHearts = arenaManager != null ? arenaManager.MaxHearts : icons.Length;
        for (int i = 0; i < icons.Length; i++)
        {
            if (icons[i] == null)
            {
                continue;
            }

            bool visible = i < maxHearts;
            icons[i].gameObject.SetActive(visible);
            if (visible)
            {
                icons[i].color = i < remaining ? activeHeartColor : lostHeartColor;
            }
        }
    }

    private void SetButtonHighlight(Button button, bool active)
    {
        if (button == null || button.targetGraphic == null)
        {
            return;
        }

        button.targetGraphic.color = active ? activeButtonColor : inactiveButtonColor;
    }
}
