using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameProgressionManager : MonoBehaviour
{
    private const string CoinsKey = "BallVsBall_Coins";
    private const string UnlockedBallsKey = "BallVsBall_UnlockedBalls";
    private const string DefeatedMastersKey = "BallVsBall_DefeatedMasters";
    private const string VictoryBadgeKey = "BallVsBall_VictoryBadge";

    public static GameProgressionManager Instance { get; private set; }

    [SerializeField] private string hubSceneName = "HubScene";
    [SerializeField] private string arenaSceneName = "SampleScene";

    public string HubSceneName => hubSceneName;
    public string ArenaSceneName => arenaSceneName;
    public int Coins => coins;
    public bool HasVictoryBadge => hasVictoryBadge;
    public int DefeatedMasterCount => defeatedMasters.Count;
    public MasterChallengeData ActiveChallenge => activeChallenge;
    public bool HasActiveChallenge => activeChallenge != null;
    public bool HasSavedHubTransform => hasSavedHubTransform;
    public Vector3 SavedHubPosition => savedHubPosition;
    public float SavedHubYaw => savedHubYaw;
    public string LastRewardSummary => lastRewardSummary;

    public int UnlockedCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < BallCatalog.All.Length; i++)
            {
                if (IsBallUnlocked(i))
                {
                    count++;
                }
            }

            return count;
        }
    }

    public event Action OnProgressionChanged;

    private readonly HashSet<string> unlockedBallIds = new HashSet<string>();
    private readonly HashSet<string> defeatedMasters = new HashSet<string>();
    private int coins;
    private bool hasVictoryBadge;
    private MasterChallengeData activeChallenge;
    private bool hasSavedHubTransform;
    private Vector3 savedHubPosition;
    private float savedHubYaw;
    private string lastRewardSummary = string.Empty;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        LoadProgress();
    }

    public bool IsBallUnlocked(int index)
    {
        BallCatalogEntry entry = BallCatalog.GetByIndex(index);
        if (entry == null)
        {
            return false;
        }

        return entry.IsStarter || unlockedBallIds.Contains(entry.Id);
    }

    public bool IsBallUnlocked(string id)
    {
        BallCatalogEntry entry = BallCatalog.GetById(id);
        if (entry == null)
        {
            return false;
        }

        return entry.IsStarter || unlockedBallIds.Contains(entry.Id);
    }

    public int GetFirstUnlockedBallIndex()
    {
        for (int i = 0; i < BallCatalog.All.Length; i++)
        {
            if (IsBallUnlocked(i))
            {
                return i;
            }
        }

        return 0;
    }

    public bool CanAfford(int price)
    {
        return coins >= price;
    }

    public void AddCoins(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        coins += amount;
        SaveProgress();
        OnProgressionChanged?.Invoke();
    }

    public bool TryPurchaseBall(int index, out string feedback)
    {
        BallCatalogEntry entry = BallCatalog.GetByIndex(index);
        if (entry == null)
        {
            feedback = "Ball not found.";
            return false;
        }

        if (IsBallUnlocked(index))
        {
            feedback = $"{entry.DisplayName} is already unlocked.";
            return false;
        }

        if (coins < entry.Price)
        {
            int needed = entry.Price - coins;
            feedback = $"Need {needed} more Coins to unlock {entry.DisplayName}.";
            return false;
        }

        coins -= entry.Price;
        unlockedBallIds.Add(entry.Id);
        SaveProgress();
        feedback = $"Unlocked {entry.DisplayName}!";
        OnProgressionChanged?.Invoke();
        return true;
    }

    public bool IsMasterDefeated(string masterId)
    {
        return !string.IsNullOrEmpty(masterId) && defeatedMasters.Contains(masterId);
    }

    public string RecordChallengeVictory(MasterChallengeData challenge)
    {
        if (challenge == null)
        {
            return string.Empty;
        }

        if (!string.IsNullOrEmpty(challenge.MasterId))
        {
            defeatedMasters.Add(challenge.MasterId);
        }

        bool earnedNewBadge = false;
        if (challenge.GrantsVictoryBadge && !hasVictoryBadge)
        {
            hasVictoryBadge = true;
            earnedNewBadge = true;
        }

        if (challenge.CoinReward > 0)
        {
            coins += challenge.CoinReward;
        }

        SaveProgress();

        if (earnedNewBadge && challenge.CoinReward > 0)
        {
            lastRewardSummary = $"REWARD: +{challenge.CoinReward} COINS & VICTORY BADGE!";
        }
        else if (earnedNewBadge)
        {
            lastRewardSummary = "REWARD: VICTORY BADGE EARNED!";
        }
        else if (challenge.GrantsVictoryBadge && challenge.CoinReward <= 0)
        {
            lastRewardSummary = "BOSS REMATCH CLEARED - VICTORY BADGE HELD";
        }
        else if (challenge.CoinReward > 0)
        {
            lastRewardSummary = $"REWARD: +{challenge.CoinReward} COINS  (TOTAL: {coins})";
        }
        else
        {
            lastRewardSummary = "VICTORY!";
        }

        OnProgressionChanged?.Invoke();
        return lastRewardSummary;
    }

    public void SaveHubTransform(Vector3 position, float yaw)
    {
        savedHubPosition = position;
        savedHubYaw = yaw;
        hasSavedHubTransform = true;
    }

    public void StartChallenge(MasterChallengeData challenge, Vector3 returnPosition, float returnYaw)
    {
        if (challenge == null)
        {
            return;
        }

        SaveHubTransform(returnPosition, returnYaw);
        activeChallenge = challenge.Clone();
        lastRewardSummary = string.Empty;
        Time.timeScale = 1f;
        SceneManager.LoadScene(arenaSceneName);
    }

    public void ReturnToHub()
    {
        activeChallenge = null;
        Time.timeScale = 1f;
        SceneManager.LoadScene(hubSceneName);
    }

    public void ResetProgress()
    {
        ClearSavedPrefs(false);
        coins = 0;
        hasVictoryBadge = false;
        unlockedBallIds.Clear();
        defeatedMasters.Clear();
        activeChallenge = null;
        hasSavedHubTransform = false;
        lastRewardSummary = string.Empty;
        EnsureStarterBallsUnlocked();
        SaveProgress();
        OnProgressionChanged?.Invoke();
    }

    public static void ClearSavedPrefs(bool saveImmediately = true)
    {
        PlayerPrefs.DeleteKey(CoinsKey);
        PlayerPrefs.DeleteKey(UnlockedBallsKey);
        PlayerPrefs.DeleteKey(DefeatedMastersKey);
        PlayerPrefs.DeleteKey(VictoryBadgeKey);
        if (saveImmediately)
        {
            PlayerPrefs.Save();
        }
    }

    private void LoadProgress()
    {
        coins = Mathf.Max(0, PlayerPrefs.GetInt(CoinsKey, 0));
        hasVictoryBadge = PlayerPrefs.GetInt(VictoryBadgeKey, 0) == 1;
        ReadCsvIntoSet(PlayerPrefs.GetString(UnlockedBallsKey, string.Empty), unlockedBallIds);
        ReadCsvIntoSet(PlayerPrefs.GetString(DefeatedMastersKey, string.Empty), defeatedMasters);
        EnsureStarterBallsUnlocked();
    }

    private void SaveProgress()
    {
        PlayerPrefs.SetInt(CoinsKey, coins);
        PlayerPrefs.SetInt(VictoryBadgeKey, hasVictoryBadge ? 1 : 0);
        PlayerPrefs.SetString(UnlockedBallsKey, string.Join(",", unlockedBallIds));
        PlayerPrefs.SetString(DefeatedMastersKey, string.Join(",", defeatedMasters));
        PlayerPrefs.Save();
    }

    private void EnsureStarterBallsUnlocked()
    {
        for (int i = 0; i < BallCatalog.All.Length; i++)
        {
            if (BallCatalog.All[i].IsStarter)
            {
                unlockedBallIds.Add(BallCatalog.All[i].Id);
            }
        }
    }

    private static void ReadCsvIntoSet(string raw, HashSet<string> target)
    {
        target.Clear();
        if (string.IsNullOrEmpty(raw))
        {
            return;
        }

        string[] parts = raw.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            string trimmed = parts[i].Trim();
            if (!string.IsNullOrEmpty(trimmed))
            {
                target.Add(trimmed);
            }
        }
    }
}
