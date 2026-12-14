using UnityEngine;
using UnityEngine.UI;

public class CornerHealthBarsHud : MonoBehaviour
{
    private enum StatusMode
    {
        None,
        KnockedOut,
        Immune,
        Rooted,
        Frozen,
        Aiming,
        Cooldown,
        BlockedNote,
        Ready
    }

    private sealed class BarWidgets
    {
        public GameObject Root;
        public Text NameText;
        public Text HpText;
        public Text StatusText;
        public RectTransform FillRect;
        public Image FillImage;
        public RectTransform TrailRect;
        public bool RightAligned;
        public BallBase BoundBall;
        public int CachedCatalogIndex = int.MinValue;
        public bool CachedChallengeMode;
        public string CachedAbilityUpper = string.Empty;
        public float TrailRatio = 1f;
        public float AppliedFillRatio = -1f;
        public float AppliedTrailRatio = -1f;
        public Color AppliedFillColor = Color.clear;
        public int LastHpCurrent = -1;
        public int LastHpMax = -1;
        public StatusMode LastStatusMode = StatusMode.None;
        public int LastStatusTenths = int.MinValue;
        public string LastStatusNote;
    }

    private const float PanelWidth = 470f;
    private const float PanelHeight = 92f;
    private const float EdgeMarginX = 28f;
    private const float EdgeMarginY = 26f;
    private const float TrailCatchupSpeed = 1.6f;
    private const float FillEpsilon = 0.0005f;

    private static readonly Color PanelBgColor = new Color(0.09f, 0.12f, 0.18f, 0.90f);
    private static readonly Color TrackBgColor = new Color(0.05f, 0.07f, 0.11f, 0.95f);
    private static readonly Color TrailColor = new Color(1f, 0.93f, 0.72f, 0.78f);
    private static readonly Color PlayerTrimColor = new Color(0.24f, 0.58f, 0.96f, 1f);
    private static readonly Color EnemyTrimColor = new Color(0.90f, 0.27f, 0.30f, 1f);
    private static readonly Color PlayerHighColor = new Color(0.22f, 0.68f, 0.98f, 1f);
    private static readonly Color MidHealthColor = new Color(0.95f, 0.68f, 0.16f, 1f);
    private static readonly Color LowHealthColor = new Color(0.92f, 0.24f, 0.26f, 1f);
    private static readonly Color EnemyHighColor = new Color(0.90f, 0.27f, 0.30f, 1f);
    private static readonly Color EnemyLowColor = new Color(1f, 0.44f, 0.18f, 1f);
    private static readonly Color StatusMutedColor = new Color(0.76f, 0.81f, 0.89f, 0.92f);
    private static readonly Color StatusReadyColor = new Color(1f, 0.92f, 0.56f, 1f);
    private static readonly Color StatusImmuneColor = new Color(1f, 0.94f, 0.54f, 1f);
    private static readonly Color StatusRootedColor = new Color(0.32f, 0.88f, 1f, 1f);
    private static readonly Color StatusFrozenColor = new Color(0.50f, 0.92f, 1f, 1f);

    private ArenaManager arenaManager;
    private BarWidgets playerBar;
    private BarWidgets enemyBar;

    public void Initialize(ArenaManager manager, RectTransform canvasRoot, Sprite spriteTemplate)
    {
        arenaManager = manager;
        if (playerBar == null && canvasRoot != null)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            playerBar = BuildBar("PlayerHealthPanel", canvasRoot, spriteTemplate, font, PlayerTrimColor, false);
            enemyBar = BuildBar("EnemyHealthPanel", canvasRoot, spriteTemplate, font, EnemyTrimColor, true);
        }

        Refresh();
    }

    private void Update()
    {
        Refresh();
    }

    private void Refresh()
    {
        if (arenaManager == null || playerBar == null || enemyBar == null)
        {
            return;
        }

        ArenaManager.MatchState state = arenaManager.CurrentState;
        bool visible = state == ArenaManager.MatchState.Aiming
            || state == ArenaManager.MatchState.Battling
            || state == ArenaManager.MatchState.RoundEnd;
        bool isChallenge = arenaManager.IsChallengeMode;

        UpdateBar(playerBar, arenaManager.ActivePlayerBall, arenaManager.SelectedPlayerIndex, isChallenge, visible, state, false);
        UpdateBar(enemyBar, arenaManager.ActiveEnemyBall, arenaManager.SelectedEnemyIndex, isChallenge, visible, state, true);
    }

    private static void UpdateBar(
        BarWidgets bar,
        BallBase ball,
        int catalogIndex,
        bool isChallenge,
        bool visible,
        ArenaManager.MatchState state,
        bool isEnemy)
    {
        bool show = visible && ball != null;
        if (bar.Root.activeSelf != show)
        {
            bar.Root.SetActive(show);
        }

        if (!show)
        {
            bar.BoundBall = null;
            return;
        }

        float maxHp = Mathf.Max(1f, ball.MaxHP);
        float currentHp = Mathf.Clamp(ball.CurrentHP, 0f, maxHp);
        float ratio = currentHp / maxHp;

        if (bar.BoundBall != ball || bar.CachedCatalogIndex != catalogIndex || bar.CachedChallengeMode != isChallenge)
        {
            bool ballChanged = bar.BoundBall != ball;
            bar.BoundBall = ball;
            bar.CachedCatalogIndex = catalogIndex;
            bar.CachedChallengeMode = isChallenge;
            bar.CachedAbilityUpper = ball.SpecialAbilityName.ToUpperInvariant();
            string label = ResolveBallLabel(ball, catalogIndex);
            string role = isEnemy ? (isChallenge ? "MASTER" : "ENEMY") : "PLAYER";
            bar.NameText.text = isEnemy ? $"{label}  -  {role}" : $"{role}  -  {label}";
            bar.LastStatusMode = StatusMode.None;
            bar.LastStatusTenths = int.MinValue;
            bar.LastStatusNote = null;

            if (ballChanged)
            {
                bar.TrailRatio = ratio;
                bar.AppliedFillRatio = -1f;
                bar.AppliedTrailRatio = -1f;
                bar.AppliedFillColor = Color.clear;
                bar.LastHpCurrent = -1;
                bar.LastHpMax = -1;
            }
        }
        else if (bar.TrailRatio > ratio)
        {
            bar.TrailRatio = Mathf.MoveTowards(bar.TrailRatio, ratio, TrailCatchupSpeed * Time.deltaTime);
        }
        else
        {
            bar.TrailRatio = ratio;
        }

        int displayHp = Mathf.CeilToInt(currentHp);
        int displayMax = Mathf.CeilToInt(maxHp);
        if (displayHp != bar.LastHpCurrent || displayMax != bar.LastHpMax)
        {
            bar.LastHpCurrent = displayHp;
            bar.LastHpMax = displayMax;
            bar.HpText.text = $"{displayHp} / {displayMax}";
        }

        if (Mathf.Abs(ratio - bar.AppliedFillRatio) > FillEpsilon)
        {
            bar.AppliedFillRatio = ratio;
            ApplyHorizontalFill(bar.FillRect, ratio, bar.RightAligned);
        }

        if (Mathf.Abs(bar.TrailRatio - bar.AppliedTrailRatio) > FillEpsilon)
        {
            bar.AppliedTrailRatio = bar.TrailRatio;
            ApplyHorizontalFill(bar.TrailRect, bar.TrailRatio, bar.RightAligned);
        }

        Color fillColor = EvaluateBarColor(ratio, isEnemy);
        if (fillColor != bar.AppliedFillColor)
        {
            bar.AppliedFillColor = fillColor;
            bar.FillImage.color = fillColor;
        }

        UpdateStatusLine(bar, ball, state);
    }

    private static void ApplyHorizontalFill(RectTransform rect, float ratio, bool rightAligned)
    {
        float clamped = Mathf.Clamp01(ratio);
        if (rightAligned)
        {
            rect.anchorMin = new Vector2(1f - clamped, 0f);
            rect.anchorMax = Vector2.one;
        }
        else
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(clamped, 1f);
        }
    }

    private static Color EvaluateBarColor(float ratio, bool isEnemy)
    {
        if (isEnemy)
        {
            return ratio <= 0.25f ? EnemyLowColor : EnemyHighColor;
        }

        if (ratio <= 0.25f)
        {
            return LowHealthColor;
        }

        if (ratio <= 0.5f)
        {
            return MidHealthColor;
        }

        return PlayerHighColor;
    }

    private static void UpdateStatusLine(BarWidgets bar, BallBase ball, ArenaManager.MatchState state)
    {
        StatusMode mode;
        int tenths = 0;
        string note = null;

        if (ball.IsDefeated)
        {
            mode = StatusMode.KnockedOut;
        }
        else if (ball.IsAbilityImmune)
        {
            mode = StatusMode.Immune;
            tenths = ball.ImmunityDamageReductionPercent;
        }
        else if (ball.IsRooted)
        {
            mode = StatusMode.Rooted;
        }
        else if (ball.IsFrozen)
        {
            mode = StatusMode.Frozen;
        }
        else if (state == ArenaManager.MatchState.Aiming)
        {
            mode = StatusMode.Aiming;
            tenths = Mathf.RoundToInt(ball.SpecialCooldown * 10f);
        }
        else
        {
            float remaining = ball.SpecialCooldownRemaining;
            if (remaining > 0.01f)
            {
                mode = StatusMode.Cooldown;
                tenths = Mathf.RoundToInt(remaining * 10f);
            }
            else
            {
                note = ball.SpecialStatusNote;
                mode = !ball.CanActivateSpecial() && !string.IsNullOrEmpty(note)
                    ? StatusMode.BlockedNote
                    : StatusMode.Ready;
            }
        }

        if (mode == bar.LastStatusMode && tenths == bar.LastStatusTenths && string.Equals(note, bar.LastStatusNote))
        {
            return;
        }

        bar.LastStatusMode = mode;
        bar.LastStatusTenths = tenths;
        bar.LastStatusNote = note;

        string ability = bar.CachedAbilityUpper;
        switch (mode)
        {
            case StatusMode.KnockedOut:
                bar.StatusText.text = "KNOCKED OUT";
                bar.StatusText.color = LowHealthColor;
                break;
            case StatusMode.Immune:
                bar.StatusText.text = tenths >= 100 ? "IMMUNE" : $"IMMUNE  |  -{tenths}% DMG";
                bar.StatusText.color = StatusImmuneColor;
                break;
            case StatusMode.Rooted:
                bar.StatusText.text = "CAGED";
                bar.StatusText.color = StatusRootedColor;
                break;
            case StatusMode.Frozen:
                bar.StatusText.text = "SLOWED";
                bar.StatusText.color = StatusFrozenColor;
                break;
            case StatusMode.Aiming:
                bar.StatusText.text = $"SPECIAL: {ability}  ({ball.SpecialCooldown:0.#}s CD)";
                bar.StatusText.color = StatusMutedColor;
                break;
            case StatusMode.Cooldown:
                bar.StatusText.text = $"SPECIAL: {ability}  |  CD {tenths * 0.1f:0.0}s";
                bar.StatusText.color = StatusMutedColor;
                break;
            case StatusMode.BlockedNote:
                bar.StatusText.text = $"SPECIAL: {ability}  |  {note}";
                bar.StatusText.color = StatusMutedColor;
                break;
            default:
                bar.StatusText.text = $"SPECIAL: {ability}  |  READY";
                bar.StatusText.color = StatusReadyColor;
                break;
        }
    }

    private static string ResolveBallLabel(BallBase ball, int catalogIndex)
    {
        BallCatalogEntry entry = BallCatalog.GetByIndex(catalogIndex);
        if (entry != null)
        {
            return entry.DisplayName.ToUpperInvariant();
        }

        if (ball == null)
        {
            return "BALL";
        }

        string clean = ball.name.Replace("Player_", string.Empty).Replace("Enemy_", string.Empty).Replace("(Clone)", string.Empty);
        return clean.Trim().ToUpperInvariant();
    }

    private static BarWidgets BuildBar(
        string name,
        RectTransform canvasRoot,
        Sprite sprite,
        Font font,
        Color trimColor,
        bool rightAligned)
    {
        GameObject panelObj = new GameObject(name, typeof(RectTransform), typeof(Image));
        panelObj.transform.SetParent(canvasRoot, false);
        PlaceBehindModals(panelObj.transform, canvasRoot);

        RectTransform panelRect = panelObj.GetComponent<RectTransform>();
        float anchorX = rightAligned ? 1f : 0f;
        panelRect.anchorMin = new Vector2(anchorX, 1f);
        panelRect.anchorMax = new Vector2(anchorX, 1f);
        panelRect.pivot = new Vector2(anchorX, 1f);
        panelRect.anchoredPosition = new Vector2(rightAligned ? -EdgeMarginX : EdgeMarginX, -EdgeMarginY);
        panelRect.sizeDelta = new Vector2(PanelWidth, PanelHeight);
        panelRect.localScale = Vector3.one;

        Image panelBg = panelObj.GetComponent<Image>();
        panelBg.sprite = sprite;
        panelBg.color = PanelBgColor;
        panelBg.raycastTarget = false;

        GameObject trimObj = new GameObject("TopTrim", typeof(RectTransform), typeof(Image));
        trimObj.transform.SetParent(panelRect, false);
        RectTransform trimRect = trimObj.GetComponent<RectTransform>();
        trimRect.anchorMin = new Vector2(0f, 1f);
        trimRect.anchorMax = new Vector2(1f, 1f);
        trimRect.pivot = new Vector2(0.5f, 1f);
        trimRect.anchoredPosition = Vector2.zero;
        trimRect.sizeDelta = new Vector2(0f, 5f);
        Image trimImg = trimObj.GetComponent<Image>();
        trimImg.sprite = sprite;
        trimImg.color = trimColor;
        trimImg.raycastTarget = false;

        Text nameText = CreateText(
            "NameText",
            panelRect,
            font,
            19,
            FontStyle.Bold,
            Color.white,
            rightAligned ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft,
            new Vector2(0f, -10f),
            new Vector2(-32f, 26f));

        Text hpText = CreateText(
            "HpText",
            panelRect,
            font,
            19,
            FontStyle.Bold,
            new Color(0.95f, 0.97f, 1f, 1f),
            rightAligned ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight,
            new Vector2(0f, -10f),
            new Vector2(-32f, 26f));

        GameObject trackObj = new GameObject("Track", typeof(RectTransform), typeof(Image));
        trackObj.transform.SetParent(panelRect, false);
        RectTransform trackRect = trackObj.GetComponent<RectTransform>();
        trackRect.anchorMin = new Vector2(0f, 1f);
        trackRect.anchorMax = new Vector2(1f, 1f);
        trackRect.pivot = new Vector2(0.5f, 1f);
        trackRect.anchoredPosition = new Vector2(0f, -40f);
        trackRect.sizeDelta = new Vector2(-32f, 22f);
        Image trackImg = trackObj.GetComponent<Image>();
        trackImg.sprite = sprite;
        trackImg.color = TrackBgColor;
        trackImg.raycastTarget = false;

        GameObject trailObj = new GameObject("DamageTrail", typeof(RectTransform), typeof(Image));
        trailObj.transform.SetParent(trackRect, false);
        RectTransform trailRect = trailObj.GetComponent<RectTransform>();
        trailRect.offsetMin = Vector2.zero;
        trailRect.offsetMax = Vector2.zero;
        Image trailImg = trailObj.GetComponent<Image>();
        trailImg.sprite = sprite;
        trailImg.color = TrailColor;
        trailImg.raycastTarget = false;

        GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(trackRect, false);
        RectTransform fillRect = fillObj.GetComponent<RectTransform>();
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        Image fillImg = fillObj.GetComponent<Image>();
        fillImg.sprite = sprite;
        fillImg.color = rightAligned ? EnemyHighColor : PlayerHighColor;
        fillImg.raycastTarget = false;

        Text statusText = CreateText(
            "StatusText",
            panelRect,
            font,
            13,
            FontStyle.Bold,
            StatusMutedColor,
            rightAligned ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft,
            new Vector2(0f, -66f),
            new Vector2(-32f, 20f));

        panelObj.SetActive(false);

        return new BarWidgets
        {
            Root = panelObj,
            NameText = nameText,
            HpText = hpText,
            StatusText = statusText,
            FillRect = fillRect,
            FillImage = fillImg,
            TrailRect = trailRect,
            RightAligned = rightAligned
        };
    }

    private static void PlaceBehindModals(Transform child, RectTransform canvasRoot)
    {
        int insertIndex = canvasRoot.childCount - 1;
        Transform selectPanel = canvasRoot.Find("BallSelectPanel");
        if (selectPanel != null)
        {
            insertIndex = Mathf.Min(insertIndex, selectPanel.GetSiblingIndex());
        }

        Transform matchEndPanel = canvasRoot.Find("MatchEndPanel");
        if (matchEndPanel != null)
        {
            insertIndex = Mathf.Min(insertIndex, matchEndPanel.GetSiblingIndex());
        }

        child.SetSiblingIndex(insertIndex);
    }

    private static Text CreateText(
        string name,
        RectTransform parent,
        Font font,
        int fontSize,
        FontStyle style,
        Color color,
        TextAnchor alignment,
        Vector2 anchoredPos,
        Vector2 sizeDelta)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Text));
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = sizeDelta;
        Text text = obj.GetComponent<Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }
}
