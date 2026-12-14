using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class ShockwaveEffect : MonoBehaviour
{
    private const int SegmentCount = 40;
    private const float FloorOffsetY = 0.16f;
    private const int MaxPoolSize = 32;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly Vector3[] UnitCircle = BuildUnitCircle();
    private static readonly Vector3[] WorkingPositions = new Vector3[SegmentCount];
    private static readonly Stack<ShockwaveEffect> Pool = new();

    private static Material sharedRingMaterial;
    private static bool sharedUsesVertexColor;

    public static Material SharedRingMaterial => GetSharedMaterial();
    public static Vector3[] SharedUnitCircle => UnitCircle;

    private LineRenderer outerRing;
    private LineRenderer innerRing;
    private MaterialPropertyBlock outerBlock;
    private MaterialPropertyBlock innerBlock;
    private float startRadius;
    private float endRadius;
    private float duration;
    private float baseWidth;
    private Color baseColor;
    private Color innerBaseColor;
    private float elapsed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Pool.Clear();
        sharedRingMaterial = null;
        sharedUsesVertexColor = false;
    }

    public static void Spawn(
        Vector3 worldCenter,
        float startRadius,
        float endRadius,
        float duration,
        Color color,
        float lineWidth = 0.28f)
    {
        ShockwaveEffect effect = null;
        while (Pool.Count > 0)
        {
            ShockwaveEffect candidate = Pool.Pop();
            if (candidate != null)
            {
                effect = candidate;
                break;
            }
        }

        Vector3 spawnPos = new Vector3(worldCenter.x, FloorOffsetY, worldCenter.z);
        if (effect == null)
        {
            GameObject obj = new GameObject("ShockwaveEffect");
            obj.transform.position = spawnPos;
            effect = obj.AddComponent<ShockwaveEffect>();
        }
        else
        {
            effect.transform.position = spawnPos;
            effect.gameObject.SetActive(true);
        }

        effect.Initialize(startRadius, endRadius, duration, color, lineWidth);
    }

    private void Initialize(float fromRadius, float toRadius, float lifetime, Color color, float width)
    {
        startRadius = Mathf.Max(0.1f, fromRadius);
        endRadius = Mathf.Max(0.1f, toRadius);
        duration = Mathf.Max(0.08f, lifetime);
        baseWidth = Mathf.Max(0.04f, width);
        baseColor = new Color(color.r, color.g, color.b, 1f);
        innerBaseColor = Color.Lerp(baseColor, Color.white, 0.5f);
        elapsed = 0f;

        EnsureRenderers();
        ApplyFrame(0f);
    }

    private void EnsureRenderers()
    {
        Material mat = GetSharedMaterial();
        if (outerRing == null)
        {
            outerRing = CreateRingRenderer(gameObject, mat, baseWidth);
        }
        else if (outerRing.sharedMaterial != mat)
        {
            outerRing.sharedMaterial = mat;
        }

        if (innerRing == null)
        {
            GameObject innerObj = new GameObject("InnerRing");
            innerObj.transform.SetParent(transform, false);
            innerObj.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            innerRing = CreateRingRenderer(innerObj, mat, baseWidth * 0.55f);
        }
        else if (innerRing.sharedMaterial != mat)
        {
            innerRing.sharedMaterial = mat;
        }
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        ApplyFrame(t);

        if (elapsed >= duration)
        {
            if (Pool.Count < MaxPoolSize)
            {
                gameObject.SetActive(false);
                Pool.Push(this);
            }
            else
            {
                Destroy(gameObject);
            }
        }
    }

    private void ApplyFrame(float t)
    {
        float eased = 1f - (1f - t) * (1f - t);
        float alpha = 1f - t;

        float outerRadius = Mathf.Lerp(startRadius, endRadius, eased);
        float innerRadius = Mathf.Lerp(startRadius * 0.7f, endRadius * 0.78f, eased);

        UpdateCircle(outerRing, outerRadius, baseWidth * Mathf.Lerp(1f, 0.18f, t));
        UpdateCircle(innerRing, innerRadius, baseWidth * 0.55f * Mathf.Lerp(1f, 0.12f, t));

        Color outerColor = new Color(baseColor.r, baseColor.g, baseColor.b, alpha * 0.95f);
        Color innerColor = new Color(innerBaseColor.r, innerBaseColor.g, innerBaseColor.b, alpha * 0.65f);

        SetRingColor(outerRing, ref outerBlock, outerColor);
        SetRingColor(innerRing, ref innerBlock, innerColor);
    }

    private static LineRenderer CreateRingRenderer(GameObject host, Material material, float width)
    {
        LineRenderer lr = host.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = SegmentCount;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.numCornerVertices = 2;
        lr.alignment = LineAlignment.TransformZ;
        lr.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.sharedMaterial = material;
        return lr;
    }

    private static void UpdateCircle(LineRenderer lr, float radius, float width)
    {
        if (lr == null)
        {
            return;
        }

        lr.startWidth = width;
        lr.endWidth = width;
        for (int i = 0; i < SegmentCount; i++)
        {
            Vector3 unit = UnitCircle[i];
            WorkingPositions[i] = new Vector3(unit.x * radius, unit.y * radius, 0f);
        }

        lr.SetPositions(WorkingPositions);
    }

    private static Material GetSharedMaterial()
    {
        if (sharedRingMaterial != null)
        {
            return sharedRingMaterial;
        }

        Shader spriteShader = Shader.Find("Sprites/Default");
        if (spriteShader != null)
        {
            sharedRingMaterial = new Material(spriteShader);
            sharedUsesVertexColor = true;
            return sharedRingMaterial;
        }

        Shader fallback = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        sharedRingMaterial = new Material(fallback);
        sharedUsesVertexColor = false;
        return sharedRingMaterial;
    }

    private static void SetRingColor(LineRenderer lr, ref MaterialPropertyBlock block, Color color)
    {
        if (lr == null)
        {
            return;
        }

        lr.startColor = color;
        lr.endColor = color;

        if (!sharedUsesVertexColor)
        {
            block ??= new MaterialPropertyBlock();
            block.SetColor(BaseColorId, color);
            block.SetColor(ColorId, color);
            lr.SetPropertyBlock(block);
        }
    }

    private static Vector3[] BuildUnitCircle()
    {
        Vector3[] points = new Vector3[SegmentCount];
        float step = (Mathf.PI * 2f) / SegmentCount;
        for (int i = 0; i < SegmentCount; i++)
        {
            float angle = i * step;
            points[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        }

        return points;
    }
}
