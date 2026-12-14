using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(50)]
public class BallRoleIndicatorsHud : MonoBehaviour
{
    private sealed class IndicatorWidgets
    {
        public GameObject Root;
        public RectTransform RootRect;
        public Text LabelText;
        public bool IsEnemy;
        public float BobPhase;
        public BallBase BoundBall;
        public float CachedBaseRadius = 0.5f;
        public bool CachedChallengeMode;
        public bool HasAppliedLabel;
        public Vector2 LastAnchoredPosition = new Vector2(float.NaN, float.NaN);
    }

    private const float BadgeWidth = 86f;
    private const float BadgeHeight = 24f;
    private const float BorderThickness = 2f;
    private const float ArrowWidth = 14f;
    private const float ArrowHeight = 8f;
    private const float PositionEpsilonSqr = 0.01f;

    [SerializeField] private float verticalPadding = 14f;
    [SerializeField] private float bobAmplitude = 3f;
    [SerializeField] private float bobSpeed = 4.2f;
    [SerializeField] private Color panelBackgroundColor = new Color(0.09f, 0.12f, 0.18f, 0.88f);
    [SerializeField] private Color playerAccentColor = new Color(0.24f, 0.58f, 0.96f, 1f);
    [SerializeField] private Color enemyAccentColor = new Color(0.90f, 0.27f, 0.30f, 1f);
    [SerializeField] private Color playerTextColor = new Color(0.88f, 0.95f, 1f, 1f);
    [SerializeField] private Color enemyTextColor = new Color(1f, 0.90f, 0.90f, 1f);

    private static Sprite sharedArrowSprite;

    private ArenaManager arenaManager;
    private RectTransform layerRect;
    private Camera uiCamera;
    private Camera cachedMainCamera;
    private IndicatorWidgets enemyIndicator;
    private IndicatorWidgets playerIndicator;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSharedAssets()
    {
        sharedArrowSprite = null;
    }

    public void Initialize(ArenaManager manager, RectTransform canvasRoot, Sprite spriteTemplate)
    {
        arenaManager = manager;

        if (layerRect == null && canvasRoot != null)
        {
            Canvas rootCanvas = canvasRoot.GetComponentInParent<Canvas>();
            uiCamera = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? rootCanvas.worldCamera
                : null;

            GameObject layerObj = new GameObject("BallRoleIndicatorsLayer", typeof(RectTransform));
            layerObj.transform.SetParent(canvasRoot, false);
            layerObj.transform.SetSiblingIndex(0);

            layerRect = layerObj.GetComponent<RectTransform>();
            layerRect.anchorMin = Vector2.zero;
            layerRect.anchorMax = Vector2.one;
            layerRect.pivot = new Vector2(0.5f, 0.5f);
            layerRect.offsetMin = Vector2.zero;
            layerRect.offsetMax = Vector2.zero;
            layerRect.localScale = Vector3.one;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Sprite arrowSprite = GetOrCreateArrowSprite();

            // Build enemy first so the PLAYER tag draws on top when balls overlap on screen.
            enemyIndicator = BuildIndicator("EnemyRoleIndicator", layerRect, spriteTemplate, arrowSprite, font, enemyAccentColor, enemyTextColor, true, Mathf.PI);
            playerIndicator = BuildIndicator("PlayerRoleIndicator", layerRect, spriteTemplate, arrowSprite, font, playerAccentColor, playerTextColor, false, 0f);
        }

        Refresh();
    }

    private void LateUpdate()
    {
        Refresh();
    }

    private void OnDestroy()
    {
        if (layerRect != null)
        {
            Destroy(layerRect.gameObject);
            layerRect = null;
        }
    }

    private void Refresh()
    {
        if (arenaManager == null || layerRect == null || playerIndicator == null || enemyIndicator == null)
        {
            return;
        }

        ArenaManager.MatchState state = arenaManager.CurrentState;
        bool stateVisible = state == ArenaManager.MatchState.Aiming
            || state == ArenaManager.MatchState.Battling
            || state == ArenaManager.MatchState.RoundEnd;

        Camera cam = stateVisible ? ResolveMainCamera() : null;
        bool isChallenge = arenaManager.IsChallengeMode;
        float unscaledTime = Time.unscaledTime;

        UpdateIndicator(enemyIndicator, arenaManager.ActiveEnemyBall, isChallenge, stateVisible, cam, unscaledTime);
        UpdateIndicator(playerIndicator, arenaManager.ActivePlayerBall, isChallenge, stateVisible, cam, unscaledTime);
    }

    private void UpdateIndicator(
        IndicatorWidgets widget,
        BallBase ball,
        bool isChallenge,
        bool stateVisible,
        Camera cam,
        float unscaledTime)
    {
        bool active = stateVisible
            && cam != null
            && ball != null
            && !ball.IsDefeated
            && ball.gameObject.activeInHierarchy;

        if (!active)
        {
            SetVisible(widget, false);
            widget.BoundBall = null;
            return;
        }

        if (widget.BoundBall != ball)
        {
            widget.BoundBall = ball;
            widget.CachedBaseRadius = ball.TryGetComponent(out SphereCollider sphere) ? sphere.radius : 0.5f;
            widget.LastAnchoredPosition = new Vector2(float.NaN, float.NaN);
        }

        if (!widget.HasAppliedLabel || (widget.IsEnemy && widget.CachedChallengeMode != isChallenge))
        {
            widget.HasAppliedLabel = true;
            widget.CachedChallengeMode = isChallenge;
            widget.LabelText.text = widget.IsEnemy
                ? (isChallenge ? "MASTER" : "ENEMY")
                : "PLAYER";
        }

        Vector3 scale = ball.transform.lossyScale;
        float maxScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
        float worldRadius = Mathf.Max(0.25f, widget.CachedBaseRadius * maxScale);

        Vector3 worldCenter = ball.transform.position;
        Vector3 screenCenter = cam.WorldToScreenPoint(worldCenter);
        if (screenCenter.z <= 0.01f)
        {
            SetVisible(widget, false);
            return;
        }

        // Project along camera up so the indicator clears the ball silhouette in TopDown, Panoramic, and FollowBall modes.
        Vector3 worldTop = worldCenter + cam.transform.up * worldRadius;
        Vector3 screenTop = cam.WorldToScreenPoint(worldTop);
        Vector2 screenAnchor = new Vector2(screenCenter.x, Mathf.Max(screenCenter.y, screenTop.y));

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(layerRect, screenAnchor, uiCamera, out Vector2 localPoint))
        {
            SetVisible(widget, false);
            return;
        }

        SetVisible(widget, true);

        float bobOffset = bobAmplitude > 0f
            ? Mathf.Sin(unscaledTime * bobSpeed + widget.BobPhase) * bobAmplitude
            : 0f;
        Vector2 targetPos = new Vector2(localPoint.x, localPoint.y + verticalPadding + bobOffset);

        if (float.IsNaN(widget.LastAnchoredPosition.x)
            || (widget.LastAnchoredPosition - targetPos).sqrMagnitude > PositionEpsilonSqr)
        {
            widget.LastAnchoredPosition = targetPos;
            widget.RootRect.anchoredPosition = targetPos;
        }
    }

    private Camera ResolveMainCamera()
    {
        if (cachedMainCamera == null || !cachedMainCamera.isActiveAndEnabled)
        {
            cachedMainCamera = Camera.main;
        }

        return cachedMainCamera;
    }

    private static void SetVisible(IndicatorWidgets widget, bool visible)
    {
        if (widget.Root.activeSelf != visible)
        {
            widget.Root.SetActive(visible);
        }
    }

    private IndicatorWidgets BuildIndicator(
        string objectName,
        RectTransform parent,
        Sprite badgeSprite,
        Sprite arrowSprite,
        Font font,
        Color accentColor,
        Color textColor,
        bool isEnemy,
        float bobPhase)
    {
        GameObject rootObj = new GameObject(objectName, typeof(RectTransform));
        rootObj.transform.SetParent(parent, false);

        RectTransform rootRect = rootObj.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0f);
        rootRect.sizeDelta = new Vector2(BadgeWidth, BadgeHeight + ArrowHeight);
        rootRect.localScale = Vector3.one;

        bool canSlice = badgeSprite != null && badgeSprite.border != Vector4.zero;

        GameObject borderObj = new GameObject("BadgeBorder", typeof(RectTransform), typeof(Image));
        borderObj.transform.SetParent(rootRect, false);
        RectTransform borderRect = borderObj.GetComponent<RectTransform>();
        borderRect.anchorMin = new Vector2(0.5f, 1f);
        borderRect.anchorMax = new Vector2(0.5f, 1f);
        borderRect.pivot = new Vector2(0.5f, 1f);
        borderRect.anchoredPosition = Vector2.zero;
        borderRect.sizeDelta = new Vector2(BadgeWidth, BadgeHeight);
        Image borderImage = borderObj.GetComponent<Image>();
        borderImage.sprite = badgeSprite;
        borderImage.type = canSlice ? Image.Type.Sliced : Image.Type.Simple;
        borderImage.color = accentColor;
        borderImage.raycastTarget = false;

        GameObject fillObj = new GameObject("BadgeFill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(borderRect, false);
        RectTransform fillRect = fillObj.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(BorderThickness, BorderThickness);
        fillRect.offsetMax = new Vector2(-BorderThickness, -BorderThickness);
        Image fillImage = fillObj.GetComponent<Image>();
        fillImage.sprite = badgeSprite;
        fillImage.type = canSlice ? Image.Type.Sliced : Image.Type.Simple;
        fillImage.color = panelBackgroundColor;
        fillImage.raycastTarget = false;

        GameObject textObj = new GameObject("Label", typeof(RectTransform), typeof(Text));
        textObj.transform.SetParent(fillRect, false);
        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        Text labelText = textObj.GetComponent<Text>();
        labelText.font = font;
        labelText.fontSize = 13;
        labelText.fontStyle = FontStyle.Bold;
        labelText.color = textColor;
        labelText.alignment = TextAnchor.MiddleCenter;
        labelText.horizontalOverflow = HorizontalWrapMode.Overflow;
        labelText.verticalOverflow = VerticalWrapMode.Overflow;
        labelText.raycastTarget = false;

        GameObject arrowObj = new GameObject("PointerArrow", typeof(RectTransform), typeof(Image));
        arrowObj.transform.SetParent(rootRect, false);
        RectTransform arrowRect = arrowObj.GetComponent<RectTransform>();
        arrowRect.anchorMin = new Vector2(0.5f, 0f);
        arrowRect.anchorMax = new Vector2(0.5f, 0f);
        arrowRect.pivot = new Vector2(0.5f, 0f);
        arrowRect.anchoredPosition = Vector2.zero;
        arrowRect.sizeDelta = new Vector2(ArrowWidth, ArrowHeight + 1f);
        Image arrowImage = arrowObj.GetComponent<Image>();
        arrowImage.sprite = arrowSprite;
        arrowImage.color = accentColor;
        arrowImage.raycastTarget = false;

        rootObj.SetActive(false);

        return new IndicatorWidgets
        {
            Root = rootObj,
            RootRect = rootRect,
            LabelText = labelText,
            IsEnemy = isEnemy,
            BobPhase = bobPhase
        };
    }

    private static Sprite GetOrCreateArrowSprite()
    {
        if (sharedArrowSprite != null)
        {
            return sharedArrowSprite;
        }

        const int width = 24;
        const int height = 14;
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
        tex.name = "BallRoleIndicatorArrow";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;

        Color[] pixels = new Color[width * height];
        float halfMax = (width - 2) * 0.5f;
        float centerX = (width - 1) * 0.5f;

        for (int y = 0; y < height; y++)
        {
            float t = (y + 0.5f) / height;
            float halfSpan = halfMax * t;
            for (int x = 0; x < width; x++)
            {
                float dist = Mathf.Abs(x - centerX);
                float alpha = Mathf.Clamp01(halfSpan - dist + 0.65f);
                pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false, true);

        sharedArrowSprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, width, height),
            new Vector2(0.5f, 0f),
            100f);
        sharedArrowSprite.hideFlags = HideFlags.HideAndDontSave;
        return sharedArrowSprite;
    }
}
