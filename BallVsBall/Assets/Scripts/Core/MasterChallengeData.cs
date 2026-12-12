using System;
using UnityEngine;

[Serializable]
public class MasterChallengeData
{
    [SerializeField] private string masterId;
    [SerializeField] private string displayName;
    [SerializeField] private string stageLabel;
    [TextArea(2, 4)]
    [SerializeField] private string greeting;
    [TextArea(2, 4)]
    [SerializeField] private string victoryDialogue;
    [SerializeField] private int winsToWin = 1;
    [SerializeField] private int maxRounds = 1;
    [SerializeField] private int coinReward = 100;
    [SerializeField] private bool grantsVictoryBadge;
    [SerializeField] private int[] enemyBallIndices;

    public string MasterId => masterId;
    public string DisplayName => displayName;
    public string StageLabel => stageLabel;
    public string Greeting => greeting;
    public string VictoryDialogue => victoryDialogue;
    public int WinsToWin => winsToWin;
    public int MaxRounds => maxRounds;
    public int CoinReward => coinReward;
    public bool GrantsVictoryBadge => grantsVictoryBadge;
    public int[] EnemyBallIndices => enemyBallIndices;

    public string FormatMatchRule()
    {
        if (winsToWin <= 1)
        {
            return "Single Duel (Defeat 1 Ball)";
        }

        return $"Best of {maxRounds} (First to {winsToWin})";
    }

    public string FormatRewardLabel()
    {
        if (grantsVictoryBadge && coinReward > 0)
        {
            return $"{coinReward} Coins + Victory Badge";
        }

        if (grantsVictoryBadge)
        {
            return "Victory Badge";
        }

        return $"{coinReward} Coins";
    }

    public MasterChallengeData Clone()
    {
        int[] copyIndices = enemyBallIndices != null ? (int[])enemyBallIndices.Clone() : Array.Empty<int>();
        return new MasterChallengeData
        {
            masterId = masterId,
            displayName = displayName,
            stageLabel = stageLabel,
            greeting = greeting,
            victoryDialogue = victoryDialogue,
            winsToWin = winsToWin,
            maxRounds = maxRounds,
            coinReward = coinReward,
            grantsVictoryBadge = grantsVictoryBadge,
            enemyBallIndices = copyIndices
        };
    }
}
