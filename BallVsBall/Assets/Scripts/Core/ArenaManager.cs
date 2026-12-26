using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ArenaManager : MonoBehaviour
{
    public enum MatchState
    {
        Selecting,
        Aiming,
        Battling,
        RoundEnd,
        MatchEnd
    }

    [SerializeField] private BallBase[] availableBalls;
    [SerializeField] private BallBase playerBallPrefab;
    [SerializeField] private BallBase enemyBallPrefab;
    [SerializeField] private Transform playerSpawnPoint;
    [SerializeField] private Transform enemySpawnPoint;
    [SerializeField] private AimLauncher aimLauncher;
    [SerializeField] private CameraController cameraController;
    [SerializeField] private CombatFeedbackSpawner feedbackSpawner;
    [SerializeField] private bool selectBeforeFirstRound = true;
    [SerializeField] private int winsToWin = 2;
    [SerializeField] private int maxRounds = 3;
    [SerializeField] private float roundDuration = 60f;
    [SerializeField] private float roundEndDelay = 1.6f;
    [SerializeField] private float fastForwardScale = 2f;
    [SerializeField] private bool enemyUsesSpecial = true;
    [SerializeField] private float enemyInitialSpecialDelayMin = 1.6f;
    [SerializeField] private float enemyInitialSpecialDelayMax = 3.8f;
    [SerializeField] private float enemySpecialDelayMin = 1.0f;
    [SerializeField] private float enemySpecialDelayMax = 3.6f;

    public MatchState CurrentState => currentState;
    public BallBase[] AvailableBalls => availableBalls;
    public int SelectedPlayerIndex => selectedPlayerIndex;
    public int SelectedEnemyIndex => selectedEnemyIndex;
    public int PlayerWins => playerWins;
    public int EnemyWins => enemyWins;
    public int PlayerHearts => Mathf.Max(0, winsToWin - enemyWins);
    public int EnemyHearts => Mathf.Max(0, winsToWin - playerWins);
    public int MaxHearts => winsToWin;
    public int CurrentRound => currentRound;
    public int MaxRounds => maxRounds;
    public float RemainingTime => remainingTime;
    public bool PlayerWonMatch => playerWins >= winsToWin;
    public string StatusMessage => statusMessage;
    public string LastRoundSummary => lastRoundSummary;
    public string LastRewardMessage => lastRewardMessage;
    public bool IsChallengeMode => activeChallenge != null;
    public MasterChallengeData ActiveChallenge => activeChallenge;
    public BallBase ActivePlayerBall => playerBall;
    public BallBase ActiveEnemyBall => enemyBall;
    public bool IsDoubleSpeed => isDoubleSpeed;
    public float CurrentTimeScale => isDoubleSpeed ? fastForwardScale : 1f;

    public event Action<MatchState> OnStateChanged;
    public event Action<int, int, int, int, int> OnScoreChanged;
    public event Action<float> OnTimerChanged;
    public event Action<string> OnStatusMessageChanged;
    public event Action<bool, int, int> OnMatchEnded;
    public event Action<float> OnSpeedChanged;
    public event Action<int, int> OnSelectionChanged;

    private readonly List<int> scheduledEnemyBalls = new List<int>();
    private MatchState currentState;
    private BallBase playerBall;
    private BallBase enemyBall;
    private MasterChallengeData activeChallenge;
    private int defaultWinsToWin;
    private int defaultMaxRounds;
    private int selectedPlayerIndex;
    private int selectedEnemyIndex;
    private int playerWins;
    private int enemyWins;
    private int currentRound = 1;
    private float remainingTime;
    private float roundEndTimer;
    private float enemySpecialWaitTimer;
    private bool roundResolutionPending;
    private bool lastRoundWasDraw;
    private bool matchRewardGranted;
    private bool isDoubleSpeed;
    private string statusMessage = string.Empty;
    private string lastRoundSummary = string.Empty;
    private string lastRewardMessage = string.Empty;

    private void Awake()
    {
        defaultWinsToWin = winsToWin;
        defaultMaxRounds = maxRounds;
        SyncSelectionIndicesFromPrefabs();
    }

    private void OnEnable()
    {
        if (aimLauncher != null)
        {
            aimLauncher.OnBallLaunched += HandlePlayerBallLaunched;
        }
    }

    private void OnDisable()
    {
        Time.timeScale = 1f;

        if (aimLauncher != null)
        {
            aimLauncher.OnBallLaunched -= HandlePlayerBallLaunched;
        }

        UnsubscribeBalls();
    }

    public bool IsBallUnlockedForPlayer(int index)
    {
        if (!IsChallengeMode || GameProgressionManager.Instance == null)
        {
            return true;
        }

        return GameProgressionManager.Instance.IsBallUnlocked(index);
    }

    public void ToggleSpeed()
    {
        SetDoubleSpeed(!isDoubleSpeed);
    }

    public void SetDoubleSpeed(bool enabled)
    {
        isDoubleSpeed = enabled;
        float scale = CurrentTimeScale;
        Time.timeScale = scale;
        OnSpeedChanged?.Invoke(scale);
    }

    public void SelectPlayerBall(int index)
    {
        if (!IsValidBallIndex(index) || !IsBallUnlockedForPlayer(index))
        {
            return;
        }

        selectedPlayerIndex = index;
        playerBallPrefab = availableBalls[index];
        OnSelectionChanged?.Invoke(selectedPlayerIndex, selectedEnemyIndex);
    }

    public void SelectEnemyBall(int index)
    {
        if (IsChallengeMode || !IsValidBallIndex(index))
        {
            return;
        }

        selectedEnemyIndex = index;
        enemyBallPrefab = availableBalls[index];
        OnSelectionChanged?.Invoke(selectedPlayerIndex, selectedEnemyIndex);
    }

    public void ConfirmBallSelection()
    {
        if (currentState != MatchState.Selecting)
        {
            return;
        }

        StartRound();
    }

    public bool TriggerPlayerSpecial()
    {
        if (currentState != MatchState.Battling || playerBall == null)
        {
            return false;
        }

        return playerBall.TryActivateSpecial();
    }

    public void ReturnToHub()
    {
        Time.timeScale = 1f;
        if (GameProgressionManager.Instance != null)
        {
            GameProgressionManager.Instance.ReturnToHub();
            return;
        }

        if (Application.CanStreamedLevelBeLoaded("HubScene"))
        {
            SceneManager.LoadScene("HubScene");
        }
    }

    private void Start()
    {
        RestartMatch();
    }

    public void RestartMatch()
    {
        ConfigureChallengeRules();

        playerWins = 0;
        enemyWins = 0;
        currentRound = 1;
        roundResolutionPending = false;
        lastRoundWasDraw = false;
        matchRewardGranted = false;
        lastRoundSummary = string.Empty;
        lastRewardMessage = string.Empty;

        EnsureValidChallengeSelections();

        Time.timeScale = CurrentTimeScale;
        OnSpeedChanged?.Invoke(CurrentTimeScale);

        if (cameraController != null)
        {
            cameraController.SetPanoramic();
        }

        if (selectBeforeFirstRound && HasAvailableBalls())
        {
            EnterBallSelection();
        }
        else
        {
            StartRound();
        }
    }

    private void Update()
    {
        if (currentState == MatchState.Battling)
        {
            remainingTime = Mathf.Max(0f, remainingTime - Time.deltaTime);
            OnTimerChanged?.Invoke(remainingTime);

            if (remainingTime <= 0f)
            {
                ResolveRoundByTimeout();
            }
            else
            {
                UpdateEnemySpecialAi();
            }
        }
        else if (currentState == MatchState.RoundEnd)
        {
            roundEndTimer -= Time.deltaTime;
            if (roundEndTimer <= 0f)
            {
                AdvanceAfterRoundEnd();
            }
        }
    }

    private void LateUpdate()
    {
        if (roundResolutionPending && currentState == MatchState.Battling)
        {
            roundResolutionPending = false;
            ResolveRoundByKnockout();
        }
    }

    private void ConfigureChallengeRules()
    {
        scheduledEnemyBalls.Clear();
        activeChallenge = GameProgressionManager.Instance != null
            ? GameProgressionManager.Instance.ActiveChallenge
            : null;

        if (activeChallenge == null)
        {
            winsToWin = defaultWinsToWin;
            maxRounds = defaultMaxRounds;
            return;
        }

        winsToWin = Mathf.Max(1, activeChallenge.WinsToWin);
        maxRounds = Mathf.Max(winsToWin, activeChallenge.MaxRounds);

        int[] roster = activeChallenge.EnemyBallIndices;
        if (roster != null)
        {
            for (int i = 0; i < roster.Length; i++)
            {
                int idx = roster[i];
                if (IsValidBallIndex(idx) && !scheduledEnemyBalls.Contains(idx))
                {
                    scheduledEnemyBalls.Add(idx);
                }
            }
        }

        if (scheduledEnemyBalls.Count == 0 && HasAvailableBalls())
        {
            scheduledEnemyBalls.Add(0);
        }

        for (int i = scheduledEnemyBalls.Count - 1; i > 0; i--)
        {
            int swap = UnityEngine.Random.Range(0, i + 1);
            int temp = scheduledEnemyBalls[i];
            scheduledEnemyBalls[i] = scheduledEnemyBalls[swap];
            scheduledEnemyBalls[swap] = temp;
        }
    }

    private void EnsureValidChallengeSelections()
    {
        if (!HasAvailableBalls())
        {
            return;
        }

        SyncSelectionIndicesFromPrefabs();

        if (!IsChallengeMode)
        {
            return;
        }

        if (!IsBallUnlockedForPlayer(selectedPlayerIndex))
        {
            int fallback = GameProgressionManager.Instance != null
                ? GameProgressionManager.Instance.GetFirstUnlockedBallIndex()
                : 0;
            selectedPlayerIndex = IsValidBallIndex(fallback) ? fallback : 0;
            playerBallPrefab = availableBalls[selectedPlayerIndex];
        }

        if (scheduledEnemyBalls.Count > 0)
        {
            int enemyIdx = scheduledEnemyBalls[(currentRound - 1) % scheduledEnemyBalls.Count];
            selectedEnemyIndex = enemyIdx;
            enemyBallPrefab = availableBalls[enemyIdx];
        }
    }

    private void EnterBallSelection()
    {
        CleanupBalls();
        if (feedbackSpawner != null)
        {
            feedbackSpawner.ClearHealthBars();
        }

        if (aimLauncher != null)
        {
            aimLauncher.SetAimingEnabled(false);
        }

        if (cameraController != null)
        {
            cameraController.SetPanoramic();
        }

        remainingTime = roundDuration;
        EnsureValidChallengeSelections();
        EmitScore();
        OnTimerChanged?.Invoke(remainingTime);
        OnSelectionChanged?.Invoke(selectedPlayerIndex, selectedEnemyIndex);
        SetStatus(string.Empty);
        SetState(MatchState.Selecting);
    }

    private void StartRound()
    {
        CleanupBalls();
        if (feedbackSpawner != null)
        {
            feedbackSpawner.ClearHealthBars();
        }

        EnsureValidChallengeSelections();
        remainingTime = roundDuration;
        roundResolutionPending = false;

        Vector3 playerPos = playerSpawnPoint != null ? playerSpawnPoint.position : new Vector3(-5f, 0.9f, 0f);
        Vector3 enemyPos = enemySpawnPoint != null ? enemySpawnPoint.position : new Vector3(5f, 0.9f, 0f);

        if (playerBallPrefab != null)
        {
            playerBall = Instantiate(playerBallPrefab, playerPos, Quaternion.identity);
            playerBall.name = $"Player_{playerBallPrefab.name}";
            playerBall.SetTeam(0);
            playerBall.SetLaunchOnStart(false);
            playerBall.ResetForRound(playerPos);
            playerBall.OnBallDefeated += HandleBallDefeated;
            if (feedbackSpawner != null)
            {
                feedbackSpawner.AttachToBall(playerBall);
            }
        }

        if (enemyBallPrefab != null)
        {
            enemyBall = Instantiate(enemyBallPrefab, enemyPos, Quaternion.identity);
            enemyBall.name = $"Enemy_{enemyBallPrefab.name}";
            enemyBall.SetTeam(1);
            enemyBall.SetLaunchOnStart(false);
            enemyBall.ResetForRound(enemyPos);
            enemyBall.OnBallDefeated += HandleBallDefeated;
            if (feedbackSpawner != null)
            {
                feedbackSpawner.AttachToBall(enemyBall);
            }
        }

        if (cameraController != null && playerBall != null)
        {
            cameraController.SetFollowTarget(playerBall.transform);
        }

        if (aimLauncher != null && playerBall != null)
        {
            aimLauncher.BeginAiming(playerBall);
        }

        EmitScore();
        OnTimerChanged?.Invoke(remainingTime);
        string status = IsChallengeMode
            ? $"{activeChallenge.StageLabel} - ROUND {currentRound} - AIM & LAUNCH"
            : $"ROUND {currentRound} - AIM & LAUNCH";
        SetStatus(status);
        SetState(MatchState.Aiming);
    }

    private void HandlePlayerBallLaunched(BallBase launchedBall, Vector3 direction)
    {
        if (currentState != MatchState.Aiming)
        {
            return;
        }

        if (enemyBall != null && !enemyBall.IsDefeated)
        {
            Vector3 toPlayer = playerBall != null
                ? playerBall.transform.position - enemyBall.transform.position
                : Vector3.left;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude < 0.0001f)
            {
                toPlayer = Vector3.left;
            }

            float spread = UnityEngine.Random.Range(-38f, 38f);
            Vector3 enemyDir = Quaternion.AngleAxis(spread, Vector3.up) * toPlayer.normalized;
            enemyBall.Launch(enemyDir);
        }

        enemySpecialWaitTimer = RollRandomDelay(enemyInitialSpecialDelayMin, enemyInitialSpecialDelayMax);
        SetStatus(string.Empty);
        SetState(MatchState.Battling);
    }

    private void UpdateEnemySpecialAi()
    {
        if (!enemyUsesSpecial || enemyBall == null || !enemyBall.CanActivateSpecial())
        {
            return;
        }

        enemySpecialWaitTimer -= Time.deltaTime;
        if (enemySpecialWaitTimer > 0f)
        {
            return;
        }

        bool activated = enemyBall.TryActivateSpecial();
        enemySpecialWaitTimer = activated
            ? RollRandomDelay(enemySpecialDelayMin, enemySpecialDelayMax)
            : RollRandomDelay(0.5f, 1.2f);
    }

    private static float RollRandomDelay(float minSeconds, float maxSeconds)
    {
        float low = Mathf.Max(0f, Mathf.Min(minSeconds, maxSeconds));
        float high = Mathf.Max(low, maxSeconds);
        return UnityEngine.Random.Range(low, high);
    }

    private void HandleBallDefeated(BallBase defeatedBall)
    {
        if (currentState == MatchState.Battling)
        {
            roundResolutionPending = true;
        }
    }

    private void ResolveRoundByKnockout()
    {
        bool playerDead = playerBall == null || playerBall.IsDefeated;
        bool enemyDead = enemyBall == null || enemyBall.IsDefeated;

        if (playerDead && enemyDead)
        {
            EndRound(0, "DRAW - REPLAY");
        }
        else if (enemyDead)
        {
            EndRound(1, "PLAYER WINS ROUND");
        }
        else if (playerDead)
        {
            EndRound(-1, "ENEMY WINS ROUND");
        }
    }

    private void ResolveRoundByTimeout()
    {
        float playerRatio = playerBall != null && playerBall.MaxHP > 0f ? playerBall.CurrentHP / playerBall.MaxHP : 0f;
        float enemyRatio = enemyBall != null && enemyBall.MaxHP > 0f ? enemyBall.CurrentHP / enemyBall.MaxHP : 0f;

        if (Mathf.Approximately(playerRatio, enemyRatio))
        {
            EndRound(0, "TIME UP - DRAW");
        }
        else if (playerRatio > enemyRatio)
        {
            EndRound(1, "TIME UP - PLAYER WINS");
        }
        else
        {
            EndRound(-1, "TIME UP - ENEMY WINS");
        }
    }

    private void EndRound(int outcome, string message)
    {
        if (aimLauncher != null)
        {
            aimLauncher.SetAimingEnabled(false);
        }

        if (playerBall != null)
        {
            playerBall.StopMovement();
        }

        if (enemyBall != null)
        {
            enemyBall.StopMovement();
        }

        lastRoundWasDraw = outcome == 0;
        if (outcome > 0)
        {
            playerWins++;
        }
        else if (outcome < 0)
        {
            enemyWins++;
        }

        lastRoundSummary = $"{message}  ({playerWins} : {enemyWins})";
        EmitScore();
        SetStatus(message);
        roundEndTimer = roundEndDelay;
        SetState(MatchState.RoundEnd);
    }

    private void AdvanceAfterRoundEnd()
    {
        if (playerWins >= winsToWin || enemyWins >= winsToWin)
        {
            bool playerWon = playerWins >= winsToWin;
            if (IsChallengeMode)
            {
                if (playerWon && !matchRewardGranted && GameProgressionManager.Instance != null)
                {
                    matchRewardGranted = true;
                    lastRewardMessage = GameProgressionManager.Instance.RecordChallengeVictory(activeChallenge);
                }
                else if (!playerWon)
                {
                    lastRewardMessage = "No reward earned. Rematch or unlock more balls!";
                }
            }

            SetStatus(string.Empty);
            SetState(MatchState.MatchEnd);
            OnMatchEnded?.Invoke(playerWon, playerWins, enemyWins);
            return;
        }

        if (!lastRoundWasDraw)
        {
            currentRound = Mathf.Min(currentRound + 1, maxRounds);
        }

        if (HasAvailableBalls())
        {
            EnterBallSelection();
        }
        else
        {
            StartRound();
        }
    }

    private bool HasAvailableBalls()
    {
        return availableBalls != null && availableBalls.Length > 0;
    }

    private bool IsValidBallIndex(int index)
    {
        return availableBalls != null && index >= 0 && index < availableBalls.Length && availableBalls[index] != null;
    }

    private void SyncSelectionIndicesFromPrefabs()
    {
        if (!HasAvailableBalls())
        {
            return;
        }

        int pIdx = Array.IndexOf(availableBalls, playerBallPrefab);
        selectedPlayerIndex = pIdx >= 0 ? pIdx : 0;
        if (playerBallPrefab == null)
        {
            playerBallPrefab = availableBalls[selectedPlayerIndex];
        }

        int eIdx = Array.IndexOf(availableBalls, enemyBallPrefab);
        selectedEnemyIndex = eIdx >= 0 ? eIdx : Mathf.Min(1, availableBalls.Length - 1);
        if (enemyBallPrefab == null)
        {
            enemyBallPrefab = availableBalls[selectedEnemyIndex];
        }
    }

    private void CleanupBalls()
    {
        UnsubscribeBalls();

        if (playerBall != null)
        {
            Destroy(playerBall.gameObject);
            playerBall = null;
        }

        if (enemyBall != null)
        {
            Destroy(enemyBall.gameObject);
            enemyBall = null;
        }
    }

    private void UnsubscribeBalls()
    {
        if (playerBall != null)
        {
            playerBall.OnBallDefeated -= HandleBallDefeated;
        }

        if (enemyBall != null)
        {
            enemyBall.OnBallDefeated -= HandleBallDefeated;
        }
    }

    private void EmitScore()
    {
        OnScoreChanged?.Invoke(playerWins, enemyWins, PlayerHearts, EnemyHearts, currentRound);
    }

    private void SetStatus(string message)
    {
        statusMessage = message;
        OnStatusMessageChanged?.Invoke(statusMessage);
    }

    private void SetState(MatchState next)
    {
        currentState = next;
        OnStateChanged?.Invoke(currentState);
    }
}
