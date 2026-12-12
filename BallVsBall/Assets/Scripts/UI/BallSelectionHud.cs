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
            for (int i = 0; i < playerBallButtons.Length; i++)
            {
                Text nameText = FindNameLabel(playerBallButtons[i]);
                if (nameText != null)
                {
                    cachedPlayerLabels[i] = nameText.text;
                }
            }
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
        if (arenaManager != null)
        {
            HandleStateChanged(arenaManager.CurrentState);
            HandleSelectionChanged(arenaManager.SelectedPlayerIndex, arenaManager.SelectedEnemyIndex);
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

            Text nameText = FindNameLabel(button);
            if (nameText != null && cachedPlayerLabels != null && i < cachedPlayerLabels.Length && !string.IsNullOrEmpty(cachedPlayerLabels[i]))
            {
                nameText.text = unlocked ? cachedPlayerLabels[i] : $"{cachedPlayerLabels[i]} [LOCKED]";
            }

            SetChildTextAlpha(button, unlocked ? 1f : 0.42f);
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

            SetChildTextAlpha(button, !isChallenge || isSelected ? 1f : 0.34f);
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

    private static void SetChildTextAlpha(Button button, float alpha)
    {
        Text[] texts = button.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            Color color = texts[i].color;
            color.a = alpha;
            texts[i].color = color;
        }
    }
}
