using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum Ps4ButtonType
{
    Cross,
    Circle,
    Square,
    Triangle,
    L1,
    R1,
    L2,
    R2,
    Options,
    Share,
    LeftStick,
    RightStick,
    DPad
}

public static class Ps4ButtonGlyphs
{
    private static readonly Dictionary<Ps4ButtonType, Sprite> SpriteCache = new();
    private static Sprite pillBgSprite;
    private static Sprite circleBgSprite;
    private static Font cachedFont;

    private static readonly Color ButtonBaseColor = new Color(0.09f, 0.11f, 0.16f, 0.98f);
    private static readonly Color ButtonRimColor = new Color(0.32f, 0.37f, 0.48f, 1f);
    private static readonly Color CrossBlue = new Color(0.38f, 0.72f, 1.00f, 1f);
    private static readonly Color CircleRed = new Color(1.00f, 0.42f, 0.44f, 1f);
    private static readonly Color SquarePink = new Color(0.96f, 0.45f, 0.74f, 1f);
    private static readonly Color TriangleGreen = new Color(0.24f, 0.88f, 0.62f, 1f);
    private static readonly Color NeutralLight = new Color(0.92f, 0.95f, 1.00f, 1f);

    public static Font DefaultFont
    {
        get
        {
            if (cachedFont == null)
            {
                cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            return cachedFont;
        }
    }

    public static bool IsPillType(Ps4ButtonType type)
    {
        return type == Ps4ButtonType.L1
            || type == Ps4ButtonType.R1
            || type == Ps4ButtonType.L2
            || type == Ps4ButtonType.R2
            || type == Ps4ButtonType.Options
            || type == Ps4ButtonType.Share;
    }

    public static Sprite GetIconSprite(Ps4ButtonType type)
    {
        if (SpriteCache.TryGetValue(type, out Sprite existing) && existing != null)
        {
            return existing;
        }

        Sprite created = type switch
        {
            Ps4ButtonType.Cross => BuildFaceButtonSprite(type),
            Ps4ButtonType.Circle => BuildFaceButtonSprite(type),
            Ps4ButtonType.Square => BuildFaceButtonSprite(type),
            Ps4ButtonType.Triangle => BuildFaceButtonSprite(type),
            Ps4ButtonType.DPad => BuildDPadSprite(),
            Ps4ButtonType.LeftStick => GetCircleBgSprite(),
            Ps4ButtonType.RightStick => GetCircleBgSprite(),
            _ => GetPillBgSprite()
        };

        SpriteCache[type] = created;
        return created;
    }

    public static RectTransform CreateBadge(Transform parent, Ps4ButtonType type, float height = 26f, string name = null)
    {
        bool isPill = IsPillType(type);
        float width = isPill
            ? (type == Ps4ButtonType.Options || type == Ps4ButtonType.Share ? height * 2.15f : height * 1.55f)
            : height;

        GameObject obj = new GameObject(name ?? $"Ps4Icon_{type}", typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(width, height);
        rect.localScale = Vector3.one;

        Image img = obj.GetComponent<Image>();
        img.sprite = GetIconSprite(type);
        img.color = Color.white;
        img.raycastTarget = false;
        img.preserveAspect = false;

        string labelText = GetTextOverlayLabel(type);
        if (!string.IsNullOrEmpty(labelText))
        {
            GameObject textObj = new GameObject("GlyphLabel", typeof(RectTransform), typeof(Text));
            textObj.transform.SetParent(rect, false);
            RectTransform textRect = textObj.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(2f, 0f);
            textRect.offsetMax = new Vector2(-2f, 0f);

            Text label = textObj.GetComponent<Text>();
            label.font = DefaultFont;
            label.text = labelText;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = NeutralLight;
            label.raycastTarget = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 8;
            label.resizeTextMaxSize = Mathf.Max(10, Mathf.RoundToInt(height * 0.56f));
        }

        return rect;
    }

    public static RectTransform AttachBadgeToButton(
        Button button,
        Ps4ButtonType type,
        float badgeHeight = 24f,
        bool placeOnLeft = true,
        float edgePadding = 8f)
    {
        if (button == null)
        {
            return null;
        }

        string badgeName = $"Ps4ButtonBadge_{type}";
        Transform existing = button.transform.Find(badgeName);
        if (existing != null)
        {
            return existing as RectTransform;
        }

        RectTransform buttonRect = button.GetComponent<RectTransform>();
        RectTransform badge = CreateBadge(buttonRect, type, badgeHeight, badgeName);
        if (placeOnLeft)
        {
            badge.anchorMin = new Vector2(0f, 0.5f);
            badge.anchorMax = new Vector2(0f, 0.5f);
            badge.pivot = new Vector2(0f, 0.5f);
            badge.anchoredPosition = new Vector2(edgePadding, 0f);
        }
        else
        {
            badge.anchorMin = new Vector2(1f, 0.5f);
            badge.anchorMax = new Vector2(1f, 0.5f);
            badge.pivot = new Vector2(1f, 0.5f);
            badge.anchoredPosition = new Vector2(-edgePadding, 0f);
        }

        // Shift direct label text slightly so it never overlaps the PS4 icon badge
        float shift = (badge.sizeDelta.x + edgePadding) * 0.5f;
        Text[] texts = button.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            Text t = texts[i];
            if (t == null || t.transform.IsChildOf(badge))
            {
                continue;
            }

            RectTransform tr = t.rectTransform;
            if (tr.anchorMin == Vector2.zero && tr.anchorMax == Vector2.one)
            {
                if (placeOnLeft)
                {
                    tr.offsetMin = new Vector2(Mathf.Max(tr.offsetMin.x, badge.sizeDelta.x + edgePadding + 4f), tr.offsetMin.y);
                }
                else
                {
                    tr.offsetMax = new Vector2(Mathf.Min(tr.offsetMax.x, -(badge.sizeDelta.x + edgePadding + 4f)), tr.offsetMax.y);
                }
            }
            else if (Mathf.Abs(tr.anchoredPosition.x) < 4f)
            {
                tr.anchoredPosition += new Vector2(placeOnLeft ? shift * 0.55f : -shift * 0.55f, 0f);
            }

            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 10;
            t.resizeTextMaxSize = Mathf.Max(12, t.fontSize);
        }

        return badge;
    }

    public static GameObject CreateControlLegendStrip(
        Transform parent,
        string objectName,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPosition,
        (Ps4ButtonType icon, string label)[] entries,
        float iconSize = 22f)
    {
        GameObject stripObj = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        stripObj.transform.SetParent(parent, false);

        RectTransform stripRect = stripObj.GetComponent<RectTransform>();
        stripRect.anchorMin = anchorMin;
        stripRect.anchorMax = anchorMax;
        stripRect.pivot = pivot;
        stripRect.anchoredPosition = anchoredPosition;
        stripRect.localScale = Vector3.one;

        Image bg = stripObj.GetComponent<Image>();
        bg.sprite = GetPillBgSprite();
        bg.color = new Color(0.06f, 0.08f, 0.13f, 0.86f);
        bg.raycastTarget = false;

        HorizontalLayoutGroup layout = stripObj.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(14, 14, 7, 7);
        layout.spacing = 14f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = stripObj.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        for (int i = 0; i < entries.Length; i++)
        {
            GameObject itemObj = new GameObject($"Entry_{i}", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            itemObj.transform.SetParent(stripRect, false);

            HorizontalLayoutGroup itemLayout = itemObj.GetComponent<HorizontalLayoutGroup>();
            itemLayout.spacing = 6f;
            itemLayout.childAlignment = TextAnchor.MiddleLeft;
            itemLayout.childControlWidth = false;
            itemLayout.childControlHeight = false;
            itemLayout.childForceExpandWidth = false;
            itemLayout.childForceExpandHeight = false;

            RectTransform badge = CreateBadge(itemObj.transform, entries[i].icon, iconSize);
            LayoutElement badgeLe = badge.gameObject.AddComponent<LayoutElement>();
            badgeLe.preferredWidth = badge.sizeDelta.x;
            badgeLe.preferredHeight = badge.sizeDelta.y;

            GameObject textObj = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(ContentSizeFitter));
            textObj.transform.SetParent(itemObj.transform, false);
            Text txt = textObj.GetComponent<Text>();
            txt.font = DefaultFont;
            txt.text = entries[i].label;
            txt.fontSize = 14;
            txt.fontStyle = FontStyle.Bold;
            txt.color = new Color(0.88f, 0.92f, 0.98f, 0.96f);
            txt.alignment = TextAnchor.MiddleLeft;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;

            ContentSizeFitter txtFit = textObj.GetComponent<ContentSizeFitter>();
            txtFit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            txtFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            RectTransform itemRect = itemObj.GetComponent<RectTransform>();
            itemRect.sizeDelta = new Vector2(0f, iconSize + 2f);
        }

        return stripObj;
    }

    private static string GetTextOverlayLabel(Ps4ButtonType type)
    {
        return type switch
        {
            Ps4ButtonType.L1 => "L1",
            Ps4ButtonType.R1 => "R1",
            Ps4ButtonType.L2 => "L2",
            Ps4ButtonType.R2 => "R2",
            Ps4ButtonType.Options => "OPT",
            Ps4ButtonType.Share => "SHARE",
            Ps4ButtonType.LeftStick => "L",
            Ps4ButtonType.RightStick => "R",
            _ => null
        };
    }

    private static Sprite GetCircleBgSprite()
    {
        if (circleBgSprite != null)
        {
            return circleBgSprite;
        }

        const int size = 96;
        Texture2D tex = CreateTexture(size, size);
        float c = (size - 1) * 0.5f;
        float radius = size * 0.46f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                Color col = SampleCircleBase(d, radius);
                tex.SetPixel(x, y, col);
            }
        }

        tex.Apply(false, true);
        circleBgSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        return circleBgSprite;
    }

    private static Sprite GetPillBgSprite()
    {
        if (pillBgSprite != null)
        {
            return pillBgSprite;
        }

        const int w = 128;
        const int h = 64;
        Texture2D tex = CreateTexture(w, h);
        float halfW = (w - 1) * 0.5f;
        float halfH = (h - 1) * 0.5f;
        float cornerR = h * 0.42f;
        Vector2 boxHalf = new Vector2(halfW - cornerR - 2f, halfH - cornerR - 2f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new Vector2(Mathf.Abs(x - halfW), Mathf.Abs(y - halfH)) - boxHalf;
                float sdf = new Vector2(Mathf.Max(p.x, 0f), Mathf.Max(p.y, 0f)).magnitude
                    + Mathf.Min(Mathf.Max(p.x, p.y), 0f)
                    - cornerR;

                float alpha = Mathf.Clamp01(0.5f - sdf);
                if (alpha <= 0.001f)
                {
                    tex.SetPixel(x, y, Color.clear);
                    continue;
                }

                bool rim = sdf > -3.2f;
                Color c = rim ? ButtonRimColor : ButtonBaseColor;
                c.a *= alpha;
                tex.SetPixel(x, y, c);
            }
        }

        tex.Apply(false, true);
        pillBgSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        return pillBgSprite;
    }

    private static Sprite BuildFaceButtonSprite(Ps4ButtonType type)
    {
        const int size = 96;
        Texture2D tex = CreateTexture(size, size);
        float c = (size - 1) * 0.5f;
        float radius = size * 0.46f;
        float stroke = 4.2f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x - c, y - c);
                float distFromCenter = p.magnitude;
                Color bg = SampleCircleBase(distFromCenter, radius);

                if (bg.a <= 0.001f)
                {
                    tex.SetPixel(x, y, Color.clear);
                    continue;
                }

                float glyphSdf = type switch
                {
                    Ps4ButtonType.Cross => SdfCross(p, 19.5f, stroke),
                    Ps4ButtonType.Circle => Mathf.Abs(distFromCenter - 20.5f) - stroke,
                    Ps4ButtonType.Square => SdfSquareOutline(p, 18.0f, stroke),
                    Ps4ButtonType.Triangle => SdfTriangleOutline(p, 22.5f, stroke),
                    _ => 999f
                };

                Color glyphColor = type switch
                {
                    Ps4ButtonType.Cross => CrossBlue,
                    Ps4ButtonType.Circle => CircleRed,
                    Ps4ButtonType.Square => SquarePink,
                    Ps4ButtonType.Triangle => TriangleGreen,
                    _ => NeutralLight
                };

                float glyphAlpha = Mathf.Clamp01(0.5f - glyphSdf);
                Color finalCol = Color.Lerp(bg, glyphColor, glyphAlpha);
                finalCol.a = bg.a;
                tex.SetPixel(x, y, finalCol);
            }
        }

        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite BuildDPadSprite()
    {
        const int size = 96;
        Texture2D tex = CreateTexture(size, size);
        float c = (size - 1) * 0.5f;
        float radius = size * 0.46f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x - c, y - c);
                Color bg = SampleCircleBase(p.magnitude, radius);
                if (bg.a <= 0.001f)
                {
                    tex.SetPixel(x, y, Color.clear);
                    continue;
                }

                float horiz = SdfBox(p, new Vector2(23f, 8.5f));
                float vert = SdfBox(p, new Vector2(8.5f, 23f));
                float dpadSdf = Mathf.Min(horiz, vert);
                float alpha = Mathf.Clamp01(0.5f - dpadSdf);
                Color finalCol = Color.Lerp(bg, NeutralLight, alpha);
                finalCol.a = bg.a;
                tex.SetPixel(x, y, finalCol);
            }
        }

        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Color SampleCircleBase(float dist, float radius)
    {
        float alpha = Mathf.Clamp01(radius - dist + 0.5f);
        if (alpha <= 0.001f)
        {
            return Color.clear;
        }

        bool isRim = dist > radius - 3.4f;
        Color col = isRim ? ButtonRimColor : ButtonBaseColor;
        col.a *= alpha;
        return col;
    }

    private static float SdfCross(Vector2 p, float arm, float halfThickness)
    {
        float d1 = SdfSegment(p, new Vector2(-arm, -arm), new Vector2(arm, arm)) - halfThickness;
        float d2 = SdfSegment(p, new Vector2(-arm, arm), new Vector2(arm, -arm)) - halfThickness;
        return Mathf.Min(d1, d2);
    }

    private static float SdfSquareOutline(Vector2 p, float halfExtent, float halfThickness)
    {
        float d = SdfBox(p, new Vector2(halfExtent, halfExtent));
        return Mathf.Abs(d) - halfThickness;
    }

    private static float SdfTriangleOutline(Vector2 p, float radius, float halfThickness)
    {
        Vector2 a = new Vector2(0f, radius);
        Vector2 b = new Vector2(-radius * 0.88f, -radius * 0.62f);
        Vector2 c = new Vector2(radius * 0.88f, -radius * 0.62f);
        float d1 = SdfSegment(p, a, b);
        float d2 = SdfSegment(p, b, c);
        float d3 = SdfSegment(p, c, a);
        return Mathf.Min(d1, Mathf.Min(d2, d3)) - halfThickness;
    }

    private static float SdfBox(Vector2 p, Vector2 b)
    {
        Vector2 d = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - b;
        return new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
    }

    private static float SdfSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 pa = p - a;
        Vector2 ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
        return (pa - ba * h).magnitude;
    }

    private static Texture2D CreateTexture(int width, int height)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        return tex;
    }
}
