using UnityEngine;
using UnityEngine.Rendering;

public class DevCoinTree : MonoBehaviour, IHubInteractable
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
    private static readonly Color DefaultTrunkColor = new Color(0.42f, 0.26f, 0.13f, 1f);
    private static readonly Color DefaultLeafColorA = new Color(0.95f, 0.70f, 0.10f, 1f);
    private static readonly Color DefaultLeafColorB = new Color(1f, 0.86f, 0.28f, 1f);
    private static readonly Color PulseRingColor = new Color(1f, 0.84f, 0.20f, 1f);

    [SerializeField] private int coinGrant = 10000;
    [SerializeField] private Transform promptPoint;
    [SerializeField] private Transform crownRoot;
    [SerializeField] private float pulseDuration = 0.26f;

    private Material[] runtimeMaterials;
    private Vector3 crownBaseScale = Vector3.one;
    private float pulseTimer;
    private string cachedPromptText;

    private void Awake()
    {
        if (crownRoot != null)
        {
            crownBaseScale = crownRoot.localScale;
        }

        cachedPromptText = $"[□ / E] Touch Golden Tree (+{coinGrant:N0} Coins)";
    }

    private void Update()
    {
        if (crownRoot == null || pulseTimer <= 0f)
        {
            return;
        }

        pulseTimer = Mathf.Max(0f, pulseTimer - Time.deltaTime);
        float t = pulseDuration > 0f ? pulseTimer / pulseDuration : 0f;
        float bump = 1f + Mathf.Sin(t * Mathf.PI) * 0.14f;
        crownRoot.localScale = crownBaseScale * bump;
    }

    private void OnDestroy()
    {
        if (runtimeMaterials == null)
        {
            return;
        }

        for (int i = 0; i < runtimeMaterials.Length; i++)
        {
            if (runtimeMaterials[i] != null)
            {
                Destroy(runtimeMaterials[i]);
            }
        }
    }

    public void Configure(int amount, Transform prompt, Transform crown, Material[] ownedMaterials = null)
    {
        coinGrant = Mathf.Max(1, amount);
        promptPoint = prompt;
        crownRoot = crown;
        crownBaseScale = crownRoot != null ? crownRoot.localScale : Vector3.one;
        runtimeMaterials = ownedMaterials;
        cachedPromptText = $"[□ / E] Touch Golden Tree (+{coinGrant:N0} Coins)";
    }

    public string GetPromptText()
    {
        cachedPromptText ??= $"[□ / E] Touch Golden Tree (+{coinGrant:N0} Coins)";
        return cachedPromptText;
    }

    public Vector3 GetInteractionPoint()
    {
        return promptPoint != null ? promptPoint.position : transform.position + Vector3.up * 1.6f;
    }

    public void Interact(HubUiController ui, Transform playerTransform)
    {
        if (GameProgressionManager.Instance != null)
        {
            GameProgressionManager.Instance.AddCoins(coinGrant);
        }

        pulseTimer = pulseDuration;
        ShockwaveEffect.Spawn(transform.position, 0.8f, 4.2f, 0.45f, PulseRingColor, 0.26f);

        if (ui != null)
        {
            ui.ShowToast($"DEV: +{coinGrant:N0} COINS!", new Color(1f, 0.88f, 0.30f, 1f));
        }
    }

    public static DevCoinTree SpawnAt(Vector3 position, int amount = 10000)
    {
        Material trunkMat = CreateRuntimeMaterial(DefaultTrunkColor, 0.10f);
        Material leafMatA = CreateRuntimeMaterial(DefaultLeafColorA, 0.28f);
        Material leafMatB = CreateRuntimeMaterial(DefaultLeafColorB, 0.34f);

        DevCoinTree tree = BuildHierarchy(position, trunkMat, leafMatA, leafMatB, amount);
        tree.runtimeMaterials = new[] { trunkMat, leafMatA, leafMatB };
        return tree;
    }

    public static DevCoinTree BuildHierarchy(Vector3 position, Material trunkMat, Material leafMatA, Material leafMatB, int amount)
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        GameObject root = new GameObject("DevCoinTree");
        root.transform.SetPositionAndRotation(position, Quaternion.identity);
        root.transform.localScale = Vector3.one * 1.08f;

        CreateBox("Trunk", root.transform, new Vector3(0f, 1.35f, 0f), new Vector3(0.85f, 2.7f, 0.85f), trunkMat, true);

        Transform crown = new GameObject("Crown").transform;
        crown.SetParent(root.transform, false);
        crown.localPosition = new Vector3(0f, 3.25f, 0f);
        CreateBox("CrownLow", crown, Vector3.zero, new Vector3(3.1f, 1.65f, 3.1f), leafMatA, false);
        CreateBox("CrownMid", crown, new Vector3(0f, 1.20f, 0f), new Vector3(2.35f, 1.35f, 2.35f), leafMatB, false);
        CreateBox("CrownTop", crown, new Vector3(0f, 2.10f, 0f), new Vector3(1.35f, 0.85f, 1.35f), leafMatA, false);

        SphereCollider trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 1.2f, 0f);
        trigger.radius = 2.6f;

        Transform prompt = new GameObject("PromptPoint").transform;
        prompt.SetParent(root.transform, false);
        prompt.localPosition = new Vector3(0f, 2.0f, 0f);

        Transform billboard = new GameObject("LabelBillboard").transform;
        billboard.SetParent(root.transform, false);
        billboard.localPosition = new Vector3(0f, 6.25f, 0f);
        billboard.gameObject.AddComponent<WorldBillboard>();

        TextMesh title = CreateWorldText("TitleText", billboard, "DEV COIN TREE", font, 42, 0.075f, new Color(1f, 0.88f, 0.28f), FontStyle.Bold);
        title.transform.localPosition = new Vector3(0f, 0.28f, 0f);
        TextMesh sub = CreateWorldText("SubText", billboard, $"+{amount:N0} COINS [E]", font, 32, 0.064f, Color.white, FontStyle.Bold);
        sub.transform.localPosition = new Vector3(0f, -0.14f, 0f);

        DevCoinTree component = root.AddComponent<DevCoinTree>();
        component.Configure(amount, prompt, crown);
        return component;
    }

    private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material material, bool keepCollider)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = localPos;
        box.transform.localScale = localScale;
        if (material != null)
        {
            box.GetComponent<Renderer>().sharedMaterial = material;
        }

        if (!keepCollider && box.TryGetComponent(out Collider col))
        {
            DestroyImmediate(col);
        }

        return box;
    }

    private static TextMesh CreateWorldText(string name, Transform parent, string content, Font font, int fontSize, float characterSize, Color color, FontStyle style)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        TextMesh mesh = obj.AddComponent<TextMesh>();
        mesh.text = content;
        mesh.font = font;
        mesh.fontSize = fontSize;
        mesh.characterSize = characterSize;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.alignment = TextAlignment.Center;
        mesh.fontStyle = style;
        mesh.color = color;
        if (font != null && obj.TryGetComponent(out MeshRenderer renderer))
        {
            renderer.sharedMaterial = font.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        return mesh;
    }

    private static Material CreateRuntimeMaterial(Color color, float smoothness)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material mat = new Material(shader);
        mat.enableInstancing = true;
        if (mat.HasProperty(BaseColorId))
        {
            mat.SetColor(BaseColorId, color);
        }

        if (mat.HasProperty(ColorId))
        {
            mat.SetColor(ColorId, color);
        }

        if (mat.HasProperty(SmoothnessId))
        {
            mat.SetFloat(SmoothnessId, smoothness);
        }

        return mat;
    }
}
