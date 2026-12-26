using UnityEngine;
using UnityEngine.UI;

public class BallSelectionHud : MonoBehaviour
{
    [SerializeField] private ArenaManager arenaManager;
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private Text titleText;
    [SerializeField] private Text subtitleText;
    [SerializeField] private Text enemyHeaderText;
    [SerializeField] private Button[] playerBallButtons;
    [SerializeField] private Button[] enemyBallButtons;
    [SerializeField] private Button startRoundButton;
    [SerializeField] private Color selectedColor = new Color(0.24f, 0.58f, 0.96f, 1f);
    [SerializeField] private Color unselectedColor = new Color(0.15f, 0.18f, 0.25f, 0.94f);
    [SerializeField] private Color lockedColor = new Color(0.09f, 0.10f, 0.14f, 0.65f);
    [SerializeField] private Color lockedEnemySelectedColor = new Color(0.78f, 0.28f, 0.24f, 1f);

    private string[] cachedPlayerLabels;
    private Text[] cachedPlayerNameTexts;
    private Text[][] playerButtonTexts;
    private Text[][] enemyButtonTexts;

    private void Awake()
    {
        if (enemyHeaderText == null && panelRoot != null)
        {
            Transform header = panelRoot.transform.Find("Card/EnemyHeader");
            if (header != null)
            {
                enemyHeaderText = header.GetComponent<Text>();
            }
        }

        if (playerBallButtons != null)
        {
            cachedPlayerLabels = new string[playerBallButtons.Length];
            cachedPlayerNameTexts = new Text[playerBallButtons.Length];
            playerButtonTexts = new Text[playerBallButtons.Length][];
            for (int i = 0; i < playerBallButtons.Length; i++)
            {
                Button button = playerBallButtons[i];
                Text nameText = FindNameLabel(button);
                cachedPlayerNameTexts[i] = nameText;
                if (nameText != null)
                {
                    cachedPlayerLabels[i] = nameText.text;
                }

                if (button != null)
                {
                    playerButtonTexts[i] = button.GetComponentsInChildren<Text>(true);
                }

                ApplyCatalogSummary(button, i);
            }
        }

        if (enemyBallButtons != null)
        {
            enemyButtonTexts = new Text[enemyBallButtons.Length][];
            for (int i = 0; i < enemyBallButtons.Length; i++)
            {
                if (enemyBallButtons[i] != null)
                {
                    enemyButtonTexts[i] = enemyBallButtons[i].GetComponentsInChildren<Text>(true);
                }
            }
        }
    }

    private static void ApplyCatalogSummary(Button button, int index)
    {
        BallCatalogEntry entry = BallCatalog.GetByIndex(index);
        if (button == null || entry == null)
        {
            return;
        }

        Transform passiveTf = button.transform.Find("Passive");
        if (passiveTf != null && passiveTf.TryGetComponent(out Text passiveText))
        {
            passiveText.text = entry.PassiveSummary;
        }
    }

    private void OnEnable()
    {
        if (arenaManager != null)
        {
            arenaManager.OnStateChanged += HandleStateChanged;
            arenaManager.OnSelectionChanged += HandleSelectionChanged;
        }
    }

    private void OnDisable()
    {
        if (arenaManager != null)
        {
            arenaManager.OnStateChanged -= HandleStateChanged;
            arenaManager.OnSelectionChanged -= HandleSelectionChanged;
        }
    }

    private void Start()
    {
        AttachPs4SelectionUi();

        if (arenaManager != null)
        {
            HandleStateChanged(arenaManager.CurrentState);
            HandleSelectionChanged(arenaManager.SelectedPlayerIndex, arenaManager.SelectedEnemyIndex);
        }
    }

    private void Update()
    {
        if (arenaManager == null || panelRoot == null || !panelRoot.activeSelf || StartScreenOverlay.IsActive)
        {
            return;
        }

        HandleGamepadSelection();
    }

    private void HandleGamepadSelection()
    {
        if (playerBallButtons == null || playerBallButtons.Length == 0)
        {
            return;
        }

        int playerStep = 0;
        Vector2Int nav = Ps4InputHelper.GetMenuNavigationStep();
        if (nav.x != 0)
        {
            playerStep = nav.x;
        }
        else if (nav.y != 0)
        {
            playerStep = -nav.y * 2;
        }
        else if (Ps4InputHelper.WasL1Pressed())
        {
            playerStep = -1;
        }
        else if (Ps4InputHelper.WasR1Pressed())
        {
            playerStep = 1;
        }

        if (playerStep != 0)
        {
            SelectNextUnlockedPlayerBall(playerStep);
        }

        if (!arenaManager.IsChallengeMode && enemyBallButtons != null && enemyBallButtons.Length > 0)
        {
            int enemyStep = 0;
            if (Ps4InputHelper.WasL2Pressed())
            {
                enemyStep = -1;
            }
            else if (Ps4InputHelper.WasR2Pressed())
            {
                enemyStep = 1;
            }

            if (enemyStep != 0)
            {
                int count = enemyBallButtons.Length;
                int nextEnemy = (arenaManager.SelectedEnemyIndex + enemyStep + count) % count;
                arenaManager.SelectEnemyBall(nextEnemy);
            }
        }

        if (Ps4InputHelper.WasCrossPressed() || Ps4InputHelper.WasOptionsPressed())
        {
            arenaManager.ConfirmBallSelection();
        }
        else if (Ps4InputHelper.WasCirclePressed())
        {
            arenaManager.ReturnToHub();
        }
    }

    private void SelectNextUnlockedPlayerBall(int step)
    {
        int count = playerBallButtons.Length;
        int current = arenaManager.SelectedPlayerIndex;
        int dir = step >= 0 ? 1 : -1;
        int magnitude = Mathf.Abs(step);
        int candidate = current;
        for (int tries = 0; tries < count; tries++)
        {
            int offset = tries == 0 ? dir * magnitude : dir;
            candidate = (candidate + offset + count * 4) % count;
            if (arenaManager.IsBallUnlockedForPlayer(candidate))
            {
                arenaManager.SelectPlayerBall(candidate);
                return;
            }
        }
    }

    private void AttachPs4SelectionUi()
    {
        Ps4ButtonGlyphs.AttachBadgeToButton(startRoundButton, Ps4ButtonType.Cross, 24f, true, 12f);

        if (panelRoot == null)
        {
            return;
        }

        Transform stripParent = panelRoot.transform;
        if (stripParent.Find("Ps4SelectControlsStrip") == null)
        {
            Ps4ButtonGlyphs.CreateControlLegendStrip(
                stripParent,
                "Ps4SelectControlsStrip",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 18f),
                new[]
                {
                    (Ps4ButtonType.DPad, "Navigate Balls"),
                    (Ps4ButtonType.L1, "Prev"),
                    (Ps4ButtonType.R1, "Next"),
                    (Ps4ButtonType.Cross, "Start Round"),
                    (Ps4ButtonType.Circle, "Hub")
                },
                20f);
        }
    }

    private void HandleStateChanged(ArenaManager.MatchState state)
    {
        bool show = state == ArenaManager.MatchState.Selecting;
        if (panelRoot != null)
        {
            panelRoot.SetActive(show);
        }

        if (!show || arenaManager == null)
        {
            return;
        }

        bool isChallenge = arenaManager.IsChallengeMode;
        string summary = arenaManager.LastRoundSummary;
        bool hasSummary = !string.IsNullOrEmpty(summary);

        if (titleText != null)
        {
            titleText.text = isChallenge
                ? $"{arenaManager.ActiveChallenge.DisplayName.ToUpperInvariant()} - ROUND {arenaManager.CurrentRound}/{arenaManager.MaxRounds}"
                : $"ROUND {arenaManager.CurrentRound} - SELECT BALLS";
        }

        if (subtitleText != null)
        {
            string defaultPrompt = isChallenge
                ? $"{arenaManager.ActiveChallenge.FormatMatchRule()}  |  Choose your unlocked ball"
                : "Choose both fighters before launching";
            subtitleText.text = hasSummary ? summary : defaultPrompt;
        }

        if (enemyHeaderText != null)
        {
            enemyHeaderText.text = isChallenge ? "MASTER'S BALL (LOCKED)" : "ENEMY BALL";
        }

        HandleSelectionChanged(arenaManager.SelectedPlayerIndex, arenaManager.SelectedEnemyIndex);
    }

    private void HandleSelectionChanged(int playerIndex, int enemyIndex)
    {
        bool isChallenge = arenaManager != null && arenaManager.IsChallengeMode;
        UpdatePlayerButtons(playerIndex, isChallenge);
        UpdateEnemyButtons(enemyIndex, isChallenge);
    }

    private void UpdatePlayerButtons(int selectedIndex, bool isChallenge)
    {
        if (playerBallButtons == null)
        {
            return;
        }

        for (int i = 0; i < playerBallButtons.Length; i++)
        {
            Button button = playerBallButtons[i];
            if (button == null)
            {
                continue;
            }

            bool unlocked = !isChallenge || arenaManager == null || arenaManager.IsBallUnlockedForPlayer(i);
            button.interactable = unlocked;

            if (button.targetGraphic != null)
            {
                button.targetGraphic.color = !unlocked
                    ? lockedColor
                    : (i == selectedIndex ? selectedColor : unselectedColor);
            }

            Text nameText = cachedPlayerNameTexts != null && i < cachedPlayerNameTexts.Length ? cachedPlayerNameTexts[i] : FindNameLabel(button);
            if (nameText != null && cachedPlayerLabels != null && i < cachedPlayerLabels.Length && !string.IsNullOrEmpty(cachedPlayerLabels[i]))
            {
                nameText.text = unlocked ? cachedPlayerLabels[i] : $"{cachedPlayerLabels[i]} [LOCKED]";
            }

            Text[] texts = playerButtonTexts != null && i < playerButtonTexts.Length ? playerButtonTexts[i] : null;
            SetChildTextAlpha(texts, unlocked ? 1f : 0.42f);
        }
    }

    private void UpdateEnemyButtons(int selectedIndex, bool isChallenge)
    {
        if (enemyBallButtons == null)
        {
            return;
        }

        for (int i = 0; i < enemyBallButtons.Length; i++)
        {
            Button button = enemyBallButtons[i];
            if (button == null)
            {
                continue;
            }

            bool isSelected = i == selectedIndex;
            button.interactable = !isChallenge;

            if (button.targetGraphic != null)
            {
                if (isChallenge)
                {
                    button.targetGraphic.color = isSelected ? lockedEnemySelectedColor : lockedColor;
                }
                else
                {
                    button.targetGraphic.color = isSelected ? selectedColor : unselectedColor;
                }
            }

            Text[] texts = enemyButtonTexts != null && i < enemyButtonTexts.Length ? enemyButtonTexts[i] : null;
            SetChildTextAlpha(texts, !isChallenge || isSelected ? 1f : 0.34f);
        }
    }

    private static Text FindNameLabel(Button button)
    {
        if (button == null)
        {
            return null;
        }

        Transform nameTransform = button.transform.Find("Name");
        return nameTransform != null ? nameTransform.GetComponent<Text>() : null;
    }

    private static void SetChildTextAlpha(Text[] texts, float alpha)
    {
        if (texts == null)
        {
            return;
        }

        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] == null)
            {
                continue;
            }

            Color color = texts[i].color;
            color.a = alpha;
            texts[i].color = color;
        }
    }
}
