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

    public static bool HasFocusedHudIcon => activeInstance != null && activeInstance.focusedHudButton != null;

    private static ArenaHudController activeInstance;
    private static readonly Color FocusOutlineColor = new Color(0.98f, 0.80f, 0.08f, 1f);

    private int lastDisplayedSeconds = -1;
    private GameObject aimingControlStrip;
    private GameObject dpadHintStrip;
    private SpecialAbilityHud specialAbilityHudRef;
    private readonly List<Button> navigableHudButtons = new List<Button>(6);
    private Button focusedHudButton;
    private Outline focusedHudOutline;
    private int matchEndFocusIndex;

    private void Awake()
    {
        activeInstance = this;
        if (restartButtonText == null && restartButton != null)
        {
            restartButtonText = restartButton.GetComponentInChildren<Text>(true);
        }
    }

    private void OnDestroy()
    {
        if (activeInstance == this)
        {
            activeInstance = null;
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
        AttachPs4ArenaIcons();
        OptimizeArenaScene();

        GetHudContainer(out RectTransform canvasRoot, out _);
        StartScreenOverlay.ShowIfFirstLaunch(canvasRoot);
    }

    private void Update()
    {
        if (arenaManager == null || StartScreenOverlay.IsActive)
        {
            return;
        }

        ArenaManager.MatchState state = arenaManager.CurrentState;
        if (state == ArenaManager.MatchState.Aiming || state == ArenaManager.MatchState.Battling || state == ArenaManager.MatchState.RoundEnd)
        {
            HandleGameplayDPadNavigation();

            if (cameraController != null)
            {
                if (Ps4InputHelper.WasL1Pressed())
                {
                    cameraController.SetTopDown();
                }
                else if (Ps4InputHelper.WasR1Pressed())
                {
                    cameraController.SetFollowBall();
                }
                else if (Ps4InputHelper.WasL2Pressed())
                {
                    cameraController.SetPanoramic();
                }
            }

            if (Ps4InputHelper.WasTrianglePressed())
            {
                arenaManager.ToggleSpeed();
            }
        }
        else if (state == ArenaManager.MatchState.MatchEnd)
        {
            HandleMatchEndGamepadInput();
        }
        else
        {
            SetFocusedHudButton(null);
        }
    }

    private void HandleGameplayDPadNavigation()
    {
        RebuildGameplayHudList();
        if (focusedHudButton != null && !navigableHudButtons.Contains(focusedHudButton))
        {
            SetFocusedHudButton(null);
        }

        Vector2Int dpad = Ps4InputHelper.GetDPadStep();
        if (dpad != Vector2Int.zero && navigableHudButtons.Count > 0)
        {
            Button specialBtn = specialAbilityHudRef != null ? specialAbilityHudRef.AbilityButton : null;
            if (dpad.y > 0 && specialBtn != null && navigableHudButtons.Contains(specialBtn))
            {
                SetFocusedHudButton(specialBtn);
            }
            else if (dpad.y < 0 && focusedHudButton == specialBtn)
            {
                SetFocusedHudButton(navigableHudButtons[0]);
            }
            else
            {
                int currentIdx = focusedHudButton != null ? navigableHudButtons.IndexOf(focusedHudButton) : -1;
                int step = dpad.x != 0 ? dpad.x : (dpad.y < 0 ? 1 : -1);
                int nextIdx = currentIdx < 0
                    ? (step > 0 ? 0 : navigableHudButtons.Count - 1)
                    : (currentIdx + step + navigableHudButtons.Count) % navigableHudButtons.Count;
                SetFocusedHudButton(navigableHudButtons[nextIdx]);
            }
        }

        if (focusedHudButton != null)
        {
            if (Ps4InputHelper.WasCirclePressed())
            {
                SetFocusedHudButton(null);
            }
            else if (Ps4InputHelper.WasCrossPressed())
            {
                if (focusedHudButton.interactable)
                {
                    focusedHudButton.onClick.Invoke();
                }

                Ps4InputHelper.ConsumeInputForCurrentFrame();
            }
        }
    }

    private void HandleMatchEndGamepadInput()
    {
        bool canReturn = returnToHubButton != null && returnToHubButton.gameObject.activeSelf;
        Vector2Int step = Ps4InputHelper.GetMenuNavigationStep();
        if (canReturn && (step.x != 0 || step.y != 0))
        {
            matchEndFocusIndex = matchEndFocusIndex == 0 ? 1 : 0;
            SetFocusedHudButton(matchEndFocusIndex == 0 ? restartButton : returnToHubButton);
        }

        if (Ps4InputHelper.WasCrossPressed())
        {
            if (canReturn && matchEndFocusIndex == 1)
            {
                arenaManager.ReturnToHub();
            }
            else
            {
                arenaManager.RestartMatch();
            }
        }
        else if (Ps4InputHelper.WasCirclePressed() && canReturn)
        {
            arenaManager.ReturnToHub();
        }
    }

    private void RebuildGameplayHudList()
    {
        navigableHudButtons.Clear();
        AddIfVisible(topDownButton);
        AddIfVisible(followBallButton);
        AddIfVisible(panoramicButton);
        AddIfVisible(speedToggleButton);
        if (specialAbilityHudRef == null)
        {
            specialAbilityHudRef = GetComponent<SpecialAbilityHud>() ?? FindAnyObjectByType<SpecialAbilityHud>(FindObjectsInactive.Include);
        }

        if (specialAbilityHudRef != null)
        {
            AddIfVisible(specialAbilityHudRef.AbilityButton);
        }
    }

    private void AddIfVisible(Button button)
    {
        if (button != null && button.gameObject.activeInHierarchy)
        {
            navigableHudButtons.Add(button);
        }
    }

    private void SetFocusedHudButton(Button next)
    {
        if (focusedHudButton == next)
        {
            return;
        }

        if (focusedHudButton != null)
        {
            focusedHudButton.transform.localScale = Vector3.one;
        }

        if (focusedHudOutline != null)
        {
            focusedHudOutline.enabled = false;
            focusedHudOutline = null;
        }

        focusedHudButton = next;
        if (focusedHudButton == null)
        {
            return;
        }

        Graphic target = focusedHudButton.targetGraphic ?? focusedHudButton.GetComponent<Graphic>();
        if (target != null)
        {
            focusedHudOutline = target.GetComponent<Outline>() ?? target.gameObject.AddComponent<Outline>();
            focusedHudOutline.effectColor = FocusOutlineColor;
            focusedHudOutline.effectDistance = new Vector2(3.5f, -3.5f);
            focusedHudOutline.enabled = true;
        }

        focusedHudButton.transform.localScale = Vector3.one * 1.05f;
    }

    private void AttachPs4ArenaIcons()
    {
        Ps4ButtonGlyphs.AttachBadgeToButton(topDownButton, Ps4ButtonType.L1, 20f, true, 6f);
        Ps4ButtonGlyphs.AttachBadgeToButton(followBallButton, Ps4ButtonType.R1, 20f, true, 6f);
        Ps4ButtonGlyphs.AttachBadgeToButton(panoramicButton, Ps4ButtonType.L2, 20f, true, 6f);
        Ps4ButtonGlyphs.AttachBadgeToButton(speedToggleButton, Ps4ButtonType.Triangle, 22f, true, 8f);
        Ps4ButtonGlyphs.AttachBadgeToButton(restartButton, Ps4ButtonType.Cross, 24f, true, 12f);
        Ps4ButtonGlyphs.AttachBadgeToButton(returnToHubButton, Ps4ButtonType.Circle, 24f, true, 12f);

        GetHudContainer(out RectTransform canvasRoot, out _);
        if (canvasRoot == null)
        {
            return;
        }

        Transform selectPanel = canvasRoot.Find("BallSelectPanel");
        int maxOrder = selectPanel != null ? selectPanel.GetSiblingIndex() : canvasRoot.childCount - 1;

        if (aimingControlStrip == null)
        {
            // Place clearly right below the top StatusText so the arena floor & bottom HUD stay unobstructed
            aimingControlStrip = Ps4ButtonGlyphs.CreateControlLegendStrip(
                canvasRoot,
                "ArenaAimPs4Controls",
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -206f),
                new[]
                {
                    (Ps4ButtonType.LeftStick, "Aim"),
                    (Ps4ButtonType.R2, "Launch"),
                    (Ps4ButtonType.Cross, "Launch")
                },
                22f);
            aimingControlStrip.transform.SetSiblingIndex(Mathf.Min(aimingControlStrip.transform.GetSiblingIndex(), maxOrder));
            aimingControlStrip.SetActive(arenaManager != null && arenaManager.CurrentState == ArenaManager.MatchState.Aiming);
        }

        if (dpadHintStrip == null)
        {
            dpadHintStrip = Ps4ButtonGlyphs.CreateControlLegendStrip(
                canvasRoot,
                "ArenaDPadHintStrip",
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(24f, 28f),
                new[]
                {
                    (Ps4ButtonType.DPad, "Navigate Icons"),
                    (Ps4ButtonType.Cross, "Select")
                },
                20f);
            dpadHintStrip.transform.SetSiblingIndex(Mathf.Min(dpadHintStrip.transform.GetSiblingIndex(), maxOrder));
            bool showHint = arenaManager != null
                && (arenaManager.CurrentState == ArenaManager.MatchState.Aiming
                    || arenaManager.CurrentState == ArenaManager.MatchState.Battling
                    || arenaManager.CurrentState == ArenaManager.MatchState.RoundEnd);
            dpadHintStrip.SetActive(showHint);
        }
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
            specialAbilityHudRef = existing;
            return;
        }

        GetHudContainer(out RectTransform canvasRoot, out Sprite spriteTemplate);
        SpecialAbilityHud specialHud = gameObject.AddComponent<SpecialAbilityHud>();
        specialHud.Initialize(arenaManager, canvasRoot, spriteTemplate);
        specialAbilityHudRef = specialHud;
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

        if (aimingControlStrip != null)
        {
            aimingControlStrip.SetActive(state == ArenaManager.MatchState.Aiming);
        }

        if (dpadHintStrip != null)
        {
            bool showHint = state == ArenaManager.MatchState.Aiming
                || state == ArenaManager.MatchState.Battling
                || state == ArenaManager.MatchState.RoundEnd;
            dpadHintStrip.SetActive(showHint);
        }

        if (state == ArenaManager.MatchState.MatchEnd)
        {
            matchEndFocusIndex = 0;
            SetFocusedHudButton(restartButton);
        }
        else
        {
            SetFocusedHudButton(null);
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
