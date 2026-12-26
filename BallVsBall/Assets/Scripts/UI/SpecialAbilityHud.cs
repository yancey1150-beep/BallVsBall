using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class SpecialAbilityHud : MonoBehaviour
{
    private enum SubtitleMode
    {
        None,
        Aiming,
        RoundEnd,
        Cooldown,
        BlockedNote,
        Ready
    }

    private const float FillEpsilon = 0.0005f;

    [SerializeField] private ArenaManager arenaManager;
    [SerializeField] private GameObject rootObject;
    [SerializeField] private Button abilityButton;
    [SerializeField] private Image backgroundImage;
    [SerializeField] private Image accentBarImage;
    [SerializeField] private RectTransform cooldownOverlayRect;
    [SerializeField] private Text titleText;
    [SerializeField] private Text subtitleText;

    public Button AbilityButton => abilityButton;

    private static readonly Color UnavailableBg = new Color(0.14f, 0.17f, 0.23f, 0.88f);
    private static readonly Color ReadyTextColor = Color.white;
    private static readonly Color ReadySubtitleColor = new Color(1f, 0.94f, 0.62f, 1f);
    private static readonly Color MutedTextColor = new Color(0.76f, 0.80f, 0.88f, 0.92f);

    private BallBase cachedBall;
    private string cachedAbilityUpper = string.Empty;
    private bool hasVisualCache;
    private bool lastReady;
    private Color lastAccent;
    private float lastNormalized = -1f;
    private bool lastOverlayActive;
    private string lastTitleNote;
    private SubtitleMode lastSubtitleMode = SubtitleMode.None;
    private int lastSubtitleTenths = int.MinValue;
    private string lastSubtitleNote;

    public void Initialize(ArenaManager manager, RectTransform canvasRoot, Sprite spriteTemplate)
    {
        arenaManager = manager;
        if (rootObject == null && canvasRoot != null)
        {
            BuildUi(canvasRoot, spriteTemplate);
        }

        BindButton();
        Refresh();
    }

    private void Awake()
    {
        BindButton();
    }

    private void Update()
    {
        if (arenaManager == null)
        {
            return;
        }

        if (StartScreenOverlay.IsActive)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        bool triggerPressed = (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
            || Ps4InputHelper.WasSquarePressed();
        if (arenaManager.CurrentState == ArenaManager.MatchState.Battling && triggerPressed)
        {
            TriggerAbility();
        }

        Refresh();
    }

    private void BindButton()
    {
        if (abilityButton == null)
        {
            return;
        }

        abilityButton.onClick.RemoveListener(TriggerAbility);
        abilityButton.onClick.AddListener(TriggerAbility);
    }

    private void TriggerAbility()
    {
        if (arenaManager != null)
        {
            arenaManager.TriggerPlayerSpecial();
        }

        if (EventSystem.current != null && abilityButton != null && EventSystem.current.currentSelectedGameObject == abilityButton.gameObject)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    private void Refresh()
    {
        if (rootObject == null || arenaManager == null)
        {
            return;
        }

        ArenaManager.MatchState state = arenaManager.CurrentState;
        BallBase playerBall = arenaManager.ActivePlayerBall;
        bool visible = playerBall != null
            && (state == ArenaManager.MatchState.Aiming
                || state == ArenaManager.MatchState.Battling
                || state == ArenaManager.MatchState.RoundEnd);

        if (rootObject.activeSelf != visible)
        {
            rootObject.SetActive(visible);
        }

        if (!visible)
        {
            cachedBall = null;
            hasVisualCache = false;
            return;
        }

        bool ballChanged = cachedBall != playerBall;
        if (ballChanged)
        {
            cachedBall = playerBall;
            cachedAbilityUpper = playerBall.SpecialAbilityName.ToUpperInvariant();
            hasVisualCache = false;
            lastNormalized = -1f;
            lastTitleNote = null;
            lastSubtitleMode = SubtitleMode.None;
            lastSubtitleTenths = int.MinValue;
            lastSubtitleNote = null;
        }

        Color accent = EnsureReadableAccent(playerBall.SpecialAccentColor);
        bool battling = state == ArenaManager.MatchState.Battling;
        float remaining = playerBall.SpecialCooldownRemaining;
        float normalized = playerBall.SpecialCooldownNormalized;
        bool ready = battling && playerBall.CanActivateSpecial();
        string note = playerBall.SpecialStatusNote;

        if (!hasVisualCache || ready != lastReady || accent != lastAccent)
        {
            hasVisualCache = true;
            lastReady = ready;
            lastAccent = accent;

            if (abilityButton != null)
            {
                abilityButton.interactable = ready;
            }

            if (accentBarImage != null)
            {
                accentBarImage.color = ready ? accent : Color.Lerp(accent, Color.gray, 0.55f);
            }

            if (backgroundImage != null)
            {
                backgroundImage.color = ready
                    ? Color.Lerp(UnavailableBg, accent, 0.42f)
                    : UnavailableBg;
            }

            if (titleText != null)
            {
                titleText.color = ready ? ReadyTextColor : MutedTextColor;
            }

            if (subtitleText != null)
            {
                subtitleText.color = ready ? ReadySubtitleColor : MutedTextColor;
            }
        }

        if (cooldownOverlayRect != null)
        {
            bool showOverlay = remaining > 0.01f;
            if (ballChanged || showOverlay != lastOverlayActive)
            {
                lastOverlayActive = showOverlay;
                cooldownOverlayRect.gameObject.SetActive(showOverlay);
            }

            if (showOverlay && Mathf.Abs(normalized - lastNormalized) > FillEpsilon)
            {
                lastNormalized = normalized;
                cooldownOverlayRect.anchorMin = Vector2.zero;
                cooldownOverlayRect.anchorMax = new Vector2(normalized, 1f);
            }
        }

        if (titleText != null)
        {
            string titleNote = string.IsNullOrEmpty(note) || note == "NEED MINE" || note == "TOO FAR" || note == "IMMUNE" ? string.Empty : note;
            if (ballChanged || !string.Equals(titleNote, lastTitleNote))
            {
                lastTitleNote = titleNote;
                titleText.text = string.IsNullOrEmpty(titleNote)
                    ? cachedAbilityUpper
                    : $"{cachedAbilityUpper} ({titleNote})";
            }
        }

        if (subtitleText != null)
        {
            UpdateSubtitle(playerBall, state, remaining, ready, note);
        }
    }

    private void UpdateSubtitle(BallBase playerBall, ArenaManager.MatchState state, float remaining, bool ready, string note)
    {
        SubtitleMode mode;
        int tenths = 0;
        string displayNote = null;

        if (state == ArenaManager.MatchState.Aiming)
        {
            mode = SubtitleMode.Aiming;
            tenths = Mathf.RoundToInt(playerBall.SpecialCooldown * 10f);
        }
        else if (state == ArenaManager.MatchState.RoundEnd)
        {
            mode = SubtitleMode.RoundEnd;
        }
        else if (remaining > 0.01f)
        {
            mode = SubtitleMode.Cooldown;
            tenths = Mathf.RoundToInt(remaining * 10f);
        }
        else if (!ready && !string.IsNullOrEmpty(note))
        {
            mode = SubtitleMode.BlockedNote;
            displayNote = note;
        }
        else
        {
            mode = SubtitleMode.Ready;
            tenths = Mathf.RoundToInt(playerBall.SpecialCooldown * 10f);
        }

        if (mode == lastSubtitleMode && tenths == lastSubtitleTenths && string.Equals(displayNote, lastSubtitleNote))
        {
            return;
        }

        lastSubtitleMode = mode;
        lastSubtitleTenths = tenths;
        lastSubtitleNote = displayNote;

        switch (mode)
        {
            case SubtitleMode.Aiming:
                subtitleText.text = $"[□ / SPACE]  CD {playerBall.SpecialCooldown:0.#}s  |  LAUNCH FIRST";
                break;
            case SubtitleMode.RoundEnd:
                subtitleText.text = "ROUND COMPLETE";
                break;
            case SubtitleMode.Cooldown:
                subtitleText.text = $"COOLDOWN  {tenths * 0.1f:0.0}s";
                break;
            case SubtitleMode.BlockedNote:
                subtitleText.text = displayNote;
                break;
            default:
                subtitleText.text = $"[□ / SPACE]  |  READY ({playerBall.SpecialCooldown:0.#}s CD)";
                break;
        }
    }

    private void BuildUi(RectTransform canvasRoot, Sprite spriteTemplate)
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        GameObject buttonObj = new GameObject("SpecialAbilityButton", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObj.transform.SetParent(canvasRoot, false);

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

        buttonObj.transform.SetSiblingIndex(insertIndex);

        RectTransform rect = buttonObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 96f);
        rect.sizeDelta = new Vector2(360f, 74f);
        rect.localScale = Vector3.one;

        backgroundImage = buttonObj.GetComponent<Image>();
        backgroundImage.sprite = spriteTemplate;
        backgroundImage.color = UnavailableBg;

        abilityButton = buttonObj.GetComponent<Button>();
        abilityButton.targetGraphic = backgroundImage;
        Navigation nav = abilityButton.navigation;
        nav.mode = Navigation.Mode.None;
        abilityButton.navigation = nav;
        ColorBlock colors = abilityButton.colors;
        colors.disabledColor = Color.white;
        colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
        colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
        abilityButton.colors = colors;

        GameObject overlayObj = new GameObject("CooldownOverlay", typeof(RectTransform), typeof(Image));
        overlayObj.transform.SetParent(rect, false);
        cooldownOverlayRect = overlayObj.GetComponent<RectTransform>();
        cooldownOverlayRect.offsetMin = Vector2.zero;
        cooldownOverlayRect.offsetMax = Vector2.zero;
        Image overlayImg = overlayObj.GetComponent<Image>();
        overlayImg.sprite = spriteTemplate;
        overlayImg.color = new Color(0.03f, 0.04f, 0.07f, 0.62f);
        overlayImg.raycastTarget = false;
        overlayObj.SetActive(false);

        GameObject accentObj = new GameObject("TopAccent", typeof(RectTransform), typeof(Image));
        accentObj.transform.SetParent(rect, false);
        RectTransform accentRect = accentObj.GetComponent<RectTransform>();
        accentRect.anchorMin = new Vector2(0f, 1f);
        accentRect.anchorMax = new Vector2(1f, 1f);
        accentRect.pivot = new Vector2(0.5f, 1f);
        accentRect.anchoredPosition = Vector2.zero;
        accentRect.sizeDelta = new Vector2(0f, 6f);
        accentBarImage = accentObj.GetComponent<Image>();
        accentBarImage.sprite = spriteTemplate;
        accentBarImage.raycastTarget = false;

        titleText = CreateLabel("Title", rect, font, 22, FontStyle.Bold, new Vector2(18f, -10f), new Vector2(-68f, 30f));
        subtitleText = CreateLabel("Subtitle", rect, font, 14, FontStyle.Bold, new Vector2(18f, -42f), new Vector2(-68f, 22f));

        RectTransform ps4SquareBadge = Ps4ButtonGlyphs.CreateBadge(rect, Ps4ButtonType.Square, 36f, "Ps4SpecialBadge");
        ps4SquareBadge.anchorMin = new Vector2(0f, 0.5f);
        ps4SquareBadge.anchorMax = new Vector2(0f, 0.5f);
        ps4SquareBadge.pivot = new Vector2(0f, 0.5f);
        ps4SquareBadge.anchoredPosition = new Vector2(14f, -2f);

        rootObject = buttonObj;
        rootObject.SetActive(false);
    }

    private static Text CreateLabel(string name, RectTransform parent, Font font, int fontSize, FontStyle style, Vector2 pos, Vector2 sizeDelta)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Text));
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = sizeDelta;
        Text text = obj.GetComponent<Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        return text;
    }

    private static Color EnsureReadableAccent(Color raw)
    {
        float luminance = 0.2126f * raw.r + 0.7152f * raw.g + 0.0722f * raw.b;
        return luminance < 0.22f ? new Color(0.68f, 0.78f, 0.96f, 1f) : raw;
    }
}
