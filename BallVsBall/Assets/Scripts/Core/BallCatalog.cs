using UnityEngine;

public sealed class BallCatalogEntry
{
    public int Index { get; }
    public string Id { get; }
    public string DisplayName { get; }
    public string StatsSummary { get; }
    public string PassiveSummary { get; }
    public int Price { get; }
    public Color SwatchColor { get; }
    public bool HasWhiteBadge { get; }
    public string MaterialName { get; }
    public bool IsStarter => Price <= 0;

    public BallCatalogEntry(
        int index,
        string id,
        string displayName,
        string statsSummary,
        string passiveSummary,
        int price,
        Color swatchColor,
        bool hasWhiteBadge,
        string materialName)
    {
        Index = index;
        Id = id;
        DisplayName = displayName;
        StatsSummary = statsSummary;
        PassiveSummary = passiveSummary;
        Price = price;
        SwatchColor = swatchColor;
        HasWhiteBadge = hasWhiteBadge;
        MaterialName = materialName;
    }
}

public static class BallCatalog
{
    public static readonly BallCatalogEntry[] All =
    {
        new BallCatalogEntry(
            0,
            "berserker",
            "Berserker",
            "HP 150 | DMG 16 | SPD 12",
            "Bonus DMG/SPD low HP. [Space 6s] Rage Blast wave + frenzy.",
            0,
            new Color(0.88f, 0.24f, 0.24f, 1f),
            false,
            "BerserkerBall"),
        new BallCatalogEntry(
            1,
            "vampire",
            "Vampire",
            "HP 145 | DMG 15 | SPD 12",
            "Heals on hit. [Space 7s] Blood Tether drain beam + pull.",
            100,
            new Color(0.60f, 0.22f, 0.74f, 1f),
            false,
            "VampireBall"),
        new BallCatalogEntry(
            2,
            "spike",
            "Spike",
            "HP 205 | DMG 12 | SPD 11",
            "Reflects DMG. [Space 5s] 8-way Quill Volley + 75% reflect.",
            100,
            new Color(0.88f, 0.56f, 0.16f, 1f),
            false,
            "SpikeBall"),
        new BallCatalogEntry(
            3,
            "verity",
            "Verity",
            "HP 150 | DMG 5 | SPD 12",
            "30% hit grow. [Space 6s] Phase Shift flank blink + evolve.",
            150,
            new Color(0.24f, 0.78f, 0.52f, 1f),
            false,
            "VerityBall"),
        new BallCatalogEntry(
            4,
            "eight_ball",
            "8-Ball",
            "HP 150 | DMG 5 | SPD 12",
            "3s cue strike. [Space 5.5s] Power Break sniper cue + dash.",
            200,
            new Color(0.12f, 0.13f, 0.16f, 1f),
            true,
            "EightBall"),
        new BallCatalogEntry(
            5,
            "mine_ball",
            "Mine Ball",
            "HP 150 | DMG 6 | SPD 12",
            "1.2s mine drop (max 14). [Space 4s] Detonate all mines.",
            150,
            new Color(0.48f, 0.56f, 0.22f, 1f),
            false,
            "MineBall"),
        new BallCatalogEntry(
            6,
            "froze_ball",
            "Froze Ball",
            "HP 150 | DMG 6 | SPD 14",
            "Ice trail slows foes. [Space 6.5s] Ice Prison cage (root + DoT) + Frost Lance.",
            200,
            new Color(0.28f, 0.78f, 0.96f, 1f),
            false,
            "FrozeBall"),
        new BallCatalogEntry(
            7,
            "axe_ball",
            "Axe Ball",
            "HP 180 | DMG 4 | SPD 12",
            "Spinning axe. [Space 5.5s] Titan Spin giant 2.8x blade.",
            250,
            new Color(0.74f, 0.40f, 0.22f, 1f),
            false,
            "AxeBall")
    };

    public static BallCatalogEntry GetByIndex(int index)
    {
        if (index < 0 || index >= All.Length)
        {
            return null;
        }

        return All[index];
    }

    public static BallCatalogEntry GetById(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < All.Length; i++)
        {
            if (All[i].Id == id)
            {
                return All[i];
            }
        }

        return null;
    }
}
