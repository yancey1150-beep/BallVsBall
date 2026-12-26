using System;
using UnityEngine;
using UnityEngine.UI;

public class StartScreenOverlay : MonoBehaviour
{
    private static bool hasDismissedThisSession;
    private static StartScreenOverlay activeInstance;

    public static bool IsActive => activeInstance != null && activeInstance.isShowing;

    private CanvasGroup canvasGroup;
    private Text pressPromptText;
    private Text controllerStatusText;
    private RectTransform pulsePillRect;
    private Action onDismissed;
    private bool isShowing;
    private bool isFadingOut;
    private float fadeElapsed;
    private float openTime;
    private bool lastConnectedState;

    private const float FadeDuration = 0.32f;
    private const float InputGraceDelay = 0.2f;

    public static StartScreenOverlay ShowIfFirstLaunch(RectTransform canvasRoot, Action onDismissedCallback = null)
    {
        if (hasDismissedThisSession || canvasRoot == null)
        {
            return null;
        }

        if (activeInstance != null)
        {
            return activeInstance;
        }

        GameObject host = new GameObject("StartScreenOverlay", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        host.transform.SetParent(canvasRoot, false);
        host.transform.SetAsLastSibling();

        StartScreenOverlay overlay = host.AddComponent<StartScreenOverlay>();
        overlay.BuildUi(onDismissedCallback);
        return overlay;
    }

    private void BuildUi(Action onDismissedCallback)
    {
        activeInstance = this;
        onDismissed = onDismissedCallback;
        isShowing = true;
        isFadingOut = false;
        openTime = Time.unscaledTime;

        Font font = Ps4ButtonGlyphs.DefaultFont;

        RectTransform root = GetComponent<RectTransform>();
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        root.localScale = Vector3.one;

        canvasGroup = GetComponent<CanvasGroup>();
        canvasGroup.alpha = 1f;
        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = true;

        Image backdrop = GetComponent<Image>();
        backdrop.color = new Color(0.05f, 0.07f, 0.11f, 0.96f);
        backdrop.raycastTarget = true;

        // Top cyan accent line
        CreateBar("TopAccent", root, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 6f), new Color(0.22f, 0.74f, 0.97f, 1f));
        // Bottom coral accent line
        CreateBar("BottomAccent", root, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 6f), new Color(1f, 0.42f, 0.29f, 1f));

        // Center card container
        GameObject cardObj = new GameObject("HeroCard", typeof(RectTransform), typeof(Image));
        cardObj.transform.SetParent(root, false);
        RectTransform cardRect = cardObj.GetComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.anchoredPosition = new Vector2(0f, 14f);
        cardRect.sizeDelta = new Vector2(860f, 520f);
        Image cardImg = cardObj.GetComponent<Image>();
        cardImg.color = new Color(0.09f, 0.12f, 0.18f, 0.94f);
        cardImg.raycastTarget = false;

        // Subtle top glow bar on card
        CreateBar("CardTopLine", cardRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 4f), new Color(0.22f, 0.74f, 0.97f, 0.95f));

        // Subtitle badge
        CreateText("Kicker", cardRect, font, "UNITY 6  •  3D PHYSICS ARENA BATTLER", 16, FontStyle.Bold,
            new Color(0.22f, 0.74f, 0.97f, 1f), new Vector2(0f, 198f), new Vector2(760f, 30f));

        // Main Game Title
        CreateText("GameTitle", cardRect, font, "BALL vs BALL", 68, FontStyle.Bold,
            Color.white, new Vector2(0f, 132f), new Vector2(780f, 92f));

        // Chinese / Tagline subtitle
        CreateText("Tagline", cardRect, font, "AIM  •  LAUNCH  •  UNLEASH SPECIAL ABILITIES", 18, FontStyle.Bold,
            new Color(0.76f, 0.82f, 0.92f, 0.95f), new Vector2(0f, 70f), new Vector2(760f, 32f));

        // Pulsing "PRESS ANY BUTTON TO START" pill
        GameObject pillObj = new GameObject("PressStartPill", typeof(RectTransform), typeof(Image));
        pillObj.transform.SetParent(cardRect, false);
        pulsePillRect = pillObj.GetComponent<RectTransform>();
        pulsePillRect.anchorMin = new Vector2(0.5f, 0.5f);
        pulsePillRect.anchorMax = new Vector2(0.5f, 0.5f);
        pulsePillRect.pivot = new Vector2(0.5f, 0.5f);
        pulsePillRect.anchoredPosition = new Vector2(0f, -2f);
        pulsePillRect.sizeDelta = new Vector2(560f, 66f);

        Image pillBg = pillObj.GetComponent<Image>();
        pillBg.color = new Color(0.14f, 0.24f, 0.38f, 0.96f);
        pillBg.raycastTarget = false;

        // Flanking PlayStation face icons on the Start pill
        RectTransform leftCross = Ps4ButtonGlyphs.CreateBadge(pulsePillRect, Ps4ButtonType.Cross, 30f);
        leftCross.anchorMin = new Vector2(0f, 0.5f);
        leftCross.anchorMax = new Vector2(0f, 0.5f);
        leftCross.pivot = new Vector2(0f, 0.5f);
        leftCross.anchoredPosition = new Vector2(18f, 0f);

        RectTransform rightSquare = Ps4ButtonGlyphs.CreateBadge(pulsePillRect, Ps4ButtonType.Square, 30f);
        rightSquare.anchorMin = new Vector2(1f, 0.5f);
        rightSquare.anchorMax = new Vector2(1f, 0.5f);
        rightSquare.pivot = new Vector2(1f, 0.5f);
        rightSquare.anchoredPosition = new Vector2(-18f, 0f);

        pressPromptText = CreateText("PressPrompt", pulsePillRect, font, "PRESS ANY BUTTON TO START", 24, FontStyle.Bold,
            new Color(1f, 0.94f, 0.58f, 1f), Vector2.zero, new Vector2(460f, 44f));

        // Controller connection status indicator
        controllerStatusText = CreateText("ControllerStatus", cardRect, font, string.Empty, 14, FontStyle.Bold,
            new Color(0.35f, 0.92f, 0.62f, 1f), new Vector2(0f, -58f), new Vector2(760f, 26f));
        RefreshControllerStatus(true);

        // PS4 Controls Preview panel inside Start Card
        CreateText("ControlsHeader", cardRect, font, "PS4 CONTROLLER & KEYBOARD CONTROLS", 14, FontStyle.Bold,
            new Color(0.64f, 0.72f, 0.84f, 1f), new Vector2(0f, -104f), new Vector2(760f, 24f));

        Ps4ButtonGlyphs.CreateControlLegendStrip(
            cardRect,
            "StartControlsRow1",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, -146f),
            new[]
            {
                (Ps4ButtonType.LeftStick, "Move / Aim"),
                (Ps4ButtonType.RightStick, "Camera"),
                (Ps4ButtonType.Cross, "Jump / Confirm / Launch"),
                (Ps4ButtonType.Square, "Interact / Special")
            },
            24f);

        Ps4ButtonGlyphs.CreateControlLegendStrip(
            cardRect,
            "StartControlsRow2",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, -196f),
            new[]
            {
                (Ps4ButtonType.Triangle, "Speed x1/x2"),
                (Ps4ButtonType.L1, "Top-Down"),
                (Ps4ButtonType.R1, "Follow Ball"),
                (Ps4ButtonType.L2, "Panoramic"),
                (Ps4ButtonType.Circle, "Back / Hub")
            },
            24f);
    }

    private void Update()
    {
        if (!isShowing)
        {
            return;
        }

        if (isFadingOut)
        {
            fadeElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(fadeElapsed / FadeDuration);
            canvasGroup.alpha = 1f - t;
            if (t >= 1f)
            {
                FinishDismiss();
            }

            return;
        }

        // Smooth pulse animation on the start prompt
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.8f);
        if (pressPromptText != null)
        {
            Color c = pressPromptText.color;
            c.a = Mathf.Lerp(0.52f, 1f, pulse);
            pressPromptText.color = c;
        }

        if (pulsePillRect != null)
        {
            float scale = Mathf.Lerp(0.99f, 1.025f, pulse);
            pulsePillRect.localScale = new Vector3(scale, scale, 1f);
        }

        RefreshControllerStatus(false);

        if (Time.unscaledTime - openTime >= InputGraceDelay && Ps4InputHelper.WasAnyStartButtonPressedThisFrame())
        {
            Ps4InputHelper.ConsumeInputForCurrentFrame();
            BeginDismiss();
        }
    }

    private void RefreshControllerStatus(bool force)
    {
        bool connected = Ps4InputHelper.IsGamepadConnected;
        if (!force && connected == lastConnectedState)
        {
            return;
        }

        lastConnectedState = connected;
        if (controllerStatusText != null)
        {
            controllerStatusText.text = Ps4InputHelper.ConnectedControllerLabel;
            controllerStatusText.color = connected
                ? new Color(0.32f, 0.92f, 0.62f, 1f)
                : new Color(0.76f, 0.80f, 0.88f, 0.88f);
        }
    }

    private void BeginDismiss()
    {
        if (isFadingOut)
        {
            return;
        }

        hasDismissedThisSession = true;
        isFadingOut = true;
        fadeElapsed = 0f;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
    }

    private void FinishDismiss()
    {
        isShowing = false;
        if (activeInstance == this)
        {
            activeInstance = null;
        }

        Action callback = onDismissed;
        onDismissed = null;
        callback?.Invoke();
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (activeInstance == this)
        {
            activeInstance = null;
        }
    }

    private static void CreateBar(
        string name,
        RectTransform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 pos,
        Vector2 sizeDelta,
        Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = pos;
        rect.sizeDelta = sizeDelta;
        Image img = obj.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
    }

    private static Text CreateText(
        string name,
        RectTransform parent,
        Font font,
        string content,
        int fontSize,
        FontStyle style,
        Color color,
        Vector2 pos,
        Vector2 size)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Text));
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;

        Text text = obj.GetComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        return text;
    }
}
