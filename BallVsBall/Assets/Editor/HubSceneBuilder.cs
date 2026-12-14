using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class HubSceneBuilder
{
    internal const string HubScenePath = "Assets/Scenes/HubScene.unity";
    private const string ArenaScenePath = "Assets/Scenes/SampleScene.unity";
    private const string HubMatFolder = "Assets/Materials/Hub";
    private const string EnvPrefabFolder = "Assets/Prefabs/Environment";
    private const string CharPrefabFolder = "Assets/Prefabs/Characters";
    private const string UiWhitePath = "Assets/Materials/UIWhite.png";

    private sealed class MasterSpec
    {
        public string ObjectName;
        public string MasterId;
        public string DisplayName;
        public string StageLabel;
        public string Greeting;
        public string VictoryDialogue;
        public int WinsToWin;
        public int MaxRounds;
        public int CoinReward;
        public bool GrantsVictoryBadge;
        public int[] EnemyBallIndices;
        public int[] EmblemBallIndices;
        public Vector3 Position;
        public Color TrimColor;
        public Color BaseColor;
        public Color TunicColor;
        public Color AccentColor;
        public bool IsBoss;
    }

    private struct HubMaterials
    {
        public Material Grass;
        public Material GrassRim;
        public Material Stone;
        public Material PathStone;
        public Material WoodLight;
        public Material WoodDark;
        public Material ShopFloorGreen;
        public Material AwningGreen;
        public Material AwningWhite;
        public Material SignDark;
        public Material Trunk;
        public Material FoliageA;
        public Material FoliageB;
        public Material Skin;
        public Material DarkPants;
        public Material EyeDark;
        public Material PlayerShirt;
        public Material PlayerCap;
        public Material MerchantApron;
        public Material MerchantShirt;
        public Material Gold;
    }

    [MenuItem("BallVsBall/Build Player Hub & Link Arena")]
    public static void BuildHubAndLinkArena()
    {
        BuildHubAndLinkArena(true);
    }

    internal static bool BuildHubAndLinkArena(bool interactive)
    {
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (interactive && !Application.isBatchMode)
            {
                EditorUtility.DisplayDialog(
                    "Exit Play Mode First",
                    "Stop Play Mode before running Build Player Hub & Link Arena.",
                    "OK");
            }

            return false;
        }

        if (interactive)
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return false;
            }
        }
        else if (SceneManager.GetActiveScene().isDirty)
        {
            Debug.LogWarning("[HubSceneBuilder] Skipped auto-building HubScene because the active scene has unsaved changes. Save it or click BallVsBall > Build Player Hub & Link Arena.");
            return false;
        }

        EnsureFolders();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Sprite uiSprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiWhitePath);
        HubMaterials mats = CreateHubMaterials();

        GameObject shopPrefab = BuildShopStallPrefab(mats, font);
        GameObject gymPlatformPrefab = BuildGymPlatformPrefab(mats);
        GameObject treePrefab = BuildTreePrefab(mats);
        GameObject playerPrefab = BuildProtagonistPrefab(mats);
        GameObject merchantPrefab = BuildMerchantPrefab(mats, font);
        GameObject masterPrefab = BuildGymMasterPrefab(mats, font);

        AssetDatabase.SaveAssets();

        Scene hubScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        ConfigureLightingAndSky();
        BuildGroundAndCourtyard(mats);
        BuildPerimeterFence(mats);
        ScatterTrees(treePrefab);
        Material devLeafA = GetOrCreateMaterial("DevCoinFoliageA", new Color(0.95f, 0.70f, 0.10f), 0.28f, 0.15f);
        Material devLeafB = GetOrCreateMaterial("DevCoinFoliageB", new Color(1.00f, 0.86f, 0.28f), 0.34f, 0.20f);
        DevCoinTree.BuildHierarchy(new Vector3(6.5f, 0f, -19.5f), mats.Trunk, devLeafA, devLeafB, 10000);

        GameObject progressionObj = new GameObject("GameProgressionManager");
        progressionObj.AddComponent<GameProgressionManager>();

        Vector3 shopPos = new Vector3(-10.5f, 0f, -2.5f);
        Quaternion shopRot = LookAtPlaza(shopPos);
        GameObject shopInstance = (GameObject)PrefabUtility.InstantiatePrefab(shopPrefab, hubScene);
        shopInstance.name = "PlayerShopStall";
        shopInstance.transform.SetPositionAndRotation(shopPos, shopRot);

        GameObject merchantInstance = (GameObject)PrefabUtility.InstantiatePrefab(merchantPrefab, hubScene);
        merchantInstance.name = "MerchantNpc";
        merchantInstance.transform.SetPositionAndRotation(
            shopInstance.transform.TransformPoint(new Vector3(0f, 0.47f, -0.78f)),
            shopRot);

        MasterSpec[] masters = CreateMasterSpecs();
        for (int i = 0; i < masters.Length; i++)
        {
            SpawnGymStation(hubScene, gymPlatformPrefab, masterPrefab, mats, masters[i]);
        }

        GameObject playerInstance = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, hubScene);
        playerInstance.name = "Player";
        playerInstance.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, -13f), Quaternion.identity);

        HubCameraRig cameraRig = CreateHubCamera(playerInstance.transform);
        CreateEventSystem();
        HubUiController uiController = CreateHubCanvas(font, uiSprite, playerInstance.GetComponent<HubPlayerController>(), cameraRig);

        SerializedObject playerSo = new SerializedObject(playerInstance.GetComponent<HubPlayerController>());
        playerSo.FindProperty("cameraTransform").objectReferenceValue = cameraRig.transform;
        playerSo.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject interactorSo = new SerializedObject(playerInstance.GetComponent<HubInteractor>());
        interactorSo.FindProperty("uiController").objectReferenceValue = uiController;
        interactorSo.ApplyModifiedPropertiesWithoutUndo();

        MarkHubStaticFlags(hubScene);
        EditorSceneManager.SaveScene(hubScene, HubScenePath);

        bool arenaPatched = PatchArenaScene(font, uiSprite);
        UpdateBuildSettings();

        EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
        AssetDatabase.Refresh();
        HubAutoBootstrap.ApplyPlayModeStartScene();

        string summary = arenaPatched
            ? "HubScene created, prefabs saved under Assets/Prefabs/Environment & Characters, SampleScene linked, Build Settings updated (HubScene index 0), and Play Mode start scene locked to HubScene."
            : "HubScene and prefabs created, and Build Settings updated. SampleScene could not be found at Assets/Scenes/SampleScene.unity.";
        Debug.Log($"[HubSceneBuilder] {summary}");

        if (interactive && !Application.isBatchMode)
        {
            EditorUtility.DisplayDialog("Player Hub Ready", summary, "OK");
        }

        return true;
    }

    [MenuItem("BallVsBall/Reset Saved Progress")]
    public static void ResetSavedProgress()
    {
        if (GameProgressionManager.Instance != null)
        {
            GameProgressionManager.Instance.ResetProgress();
        }
        else
        {
            GameProgressionManager.ClearSavedPrefs();
        }

        Debug.Log("[HubSceneBuilder] Cleared BallVsBall saved coins, unlocked balls, defeated masters, and Victory Badge.");
        if (!Application.isBatchMode)
        {
            EditorUtility.DisplayDialog(
                "Progress Reset",
                "Saved coins, unlocked balls, defeated masters, and Victory Badge have been cleared.",
                "OK");
        }
    }

    private static MasterSpec[] CreateMasterSpecs()
    {
        return new[]
        {
            new MasterSpec
            {
                ObjectName = "Gym_Stage1_Beginner",
                MasterId = "master_beginner",
                DisplayName = "Master 1 - Beginner",
                StageLabel = "STAGE 1 | BEGINNER",
                Greeting = "Ready for your first real duel? Knock out my Berserker Ball once to claim 100 Coins!",
                VictoryDialogue = "Solid launch! Want a quick rematch for another 100 Coins?",
                WinsToWin = 1,
                MaxRounds = 1,
                CoinReward = 100,
                GrantsVictoryBadge = false,
                EnemyBallIndices = new[] { 0 },
                EmblemBallIndices = new[] { 0 },
                Position = new Vector3(10.5f, 0f, -2.5f),
                TrimColor = new Color(0.84f, 0.25f, 0.22f),
                BaseColor = new Color(0.32f, 0.24f, 0.22f),
                TunicColor = new Color(0.78f, 0.22f, 0.20f),
                AccentColor = new Color(0.92f, 0.68f, 0.30f),
                IsBoss = false
            },
            new MasterSpec
            {
                ObjectName = "Gym_Stage2_Normal",
                MasterId = "master_normal",
                DisplayName = "Master 2 - Normal",
                StageLabel = "STAGE 2 | NORMAL",
                Greeting = "Welcome to the Normal Gym. I rotate through different balls in a Best-of-3 match. Beat me for 200 Coins!",
                VictoryDialogue = "Sharp adaptability! Care for a Best-of-3 rematch for 200 Coins?",
                WinsToWin = 2,
                MaxRounds = 3,
                CoinReward = 200,
                GrantsVictoryBadge = false,
                EnemyBallIndices = new[] { 1, 2, 3, 5 },
                EmblemBallIndices = new[] { 1, 2 },
                Position = new Vector3(-12f, 0f, 11.5f),
                TrimColor = new Color(0.24f, 0.56f, 0.90f),
                BaseColor = new Color(0.22f, 0.26f, 0.34f),
                TunicColor = new Color(0.20f, 0.46f, 0.80f),
                AccentColor = new Color(0.82f, 0.88f, 0.96f),
                IsBoss = false
            },
            new MasterSpec
            {
                ObjectName = "Gym_Stage3_Boss",
                MasterId = "master_boss",
                DisplayName = "Master 3 - Boss",
                StageLabel = "STAGE 3 | FINAL BOSS",
                Greeting = "So you seek the Victory Badge. Defeat my elite lineup in a Best-of-3 duel to become the champion!",
                VictoryDialogue = "A worthy champion returns. Step onto the arena if you want another Best-of-3 showdown.",
                WinsToWin = 2,
                MaxRounds = 3,
                CoinReward = 0,
                GrantsVictoryBadge = true,
                EnemyBallIndices = new[] { 4, 6, 7, 3 },
                EmblemBallIndices = new[] { 4, 6, 7 },
                Position = new Vector3(12f, 0f, 11.5f),
                TrimColor = new Color(0.94f, 0.74f, 0.20f),
                BaseColor = new Color(0.14f, 0.14f, 0.19f),
                TunicColor = new Color(0.18f, 0.15f, 0.24f),
                AccentColor = new Color(0.96f, 0.76f, 0.22f),
                IsBoss = true
            }
        };
    }

    private static void EnsureFolders()
    {
        EnsureFolder("Assets", "Scenes");
        EnsureFolder("Assets", "Materials");
        EnsureFolder("Assets/Materials", "Hub");
        EnsureFolder("Assets", "Prefabs");
        EnsureFolder("Assets/Prefabs", "Environment");
        EnsureFolder("Assets/Prefabs", "Characters");
    }

    private static void EnsureFolder(string parent, string child)
    {
        string combined = $"{parent}/{child}";
        if (!AssetDatabase.IsValidFolder(combined))
        {
            AssetDatabase.CreateFolder(parent, child);
        }
    }

    private static HubMaterials CreateHubMaterials()
    {
        return new HubMaterials
        {
            Grass = GetOrCreateMaterial("Grass", new Color(0.38f, 0.68f, 0.30f), 0.12f, 0f),
            GrassRim = GetOrCreateMaterial("GrassRim", new Color(0.29f, 0.56f, 0.24f), 0.10f, 0f),
            Stone = GetOrCreateMaterial("CourtyardStone", new Color(0.76f, 0.74f, 0.68f), 0.18f, 0f),
            PathStone = GetOrCreateMaterial("PathStone", new Color(0.84f, 0.80f, 0.71f), 0.15f, 0f),
            WoodLight = GetOrCreateMaterial("WoodLight", new Color(0.56f, 0.35f, 0.18f), 0.18f, 0f),
            WoodDark = GetOrCreateMaterial("WoodDark", new Color(0.33f, 0.19f, 0.09f), 0.15f, 0f),
            ShopFloorGreen = GetOrCreateMaterial("ShopFloorGreen", new Color(0.18f, 0.58f, 0.16f), 0.14f, 0f),
            AwningGreen = GetOrCreateMaterial("AwningGreen", new Color(0.14f, 0.56f, 0.16f), 0.22f, 0f),
            AwningWhite = GetOrCreateMaterial("AwningWhite", new Color(0.95f, 0.96f, 0.94f), 0.22f, 0f),
            SignDark = GetOrCreateMaterial("SignDark", new Color(0.24f, 0.13f, 0.06f), 0.14f, 0f),
            Trunk = GetOrCreateMaterial("TreeTrunk", new Color(0.42f, 0.26f, 0.13f), 0.10f, 0f),
            FoliageA = GetOrCreateMaterial("FoliageA", new Color(0.21f, 0.55f, 0.22f), 0.12f, 0f),
            FoliageB = GetOrCreateMaterial("FoliageB", new Color(0.28f, 0.64f, 0.25f), 0.14f, 0f),
            Skin = GetOrCreateMaterial("Skin", new Color(0.95f, 0.79f, 0.64f), 0.18f, 0f),
            DarkPants = GetOrCreateMaterial("DarkPants", new Color(0.18f, 0.22f, 0.30f), 0.14f, 0f),
            EyeDark = GetOrCreateMaterial("EyeDark", new Color(0.09f, 0.09f, 0.11f), 0.45f, 0f),
            PlayerShirt = GetOrCreateMaterial("PlayerShirt", new Color(0.22f, 0.56f, 0.92f), 0.22f, 0f),
            PlayerCap = GetOrCreateMaterial("PlayerCap", new Color(0.92f, 0.30f, 0.24f), 0.22f, 0f),
            MerchantApron = GetOrCreateMaterial("MerchantApron", new Color(0.16f, 0.56f, 0.22f), 0.18f, 0f),
            MerchantShirt = GetOrCreateMaterial("MerchantShirt", new Color(0.94f, 0.89f, 0.76f), 0.16f, 0f),
            Gold = GetOrCreateMaterial("GoldAccent", new Color(0.95f, 0.76f, 0.22f), 0.65f, 0.55f)
        };
    }

    private static Material GetOrCreateMaterial(string name, Color color, float smoothness, float metallic)
    {
        string path = $"{HubMatFolder}/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }

        if (mat.HasProperty("_BaseColor"))
        {
            mat.SetColor("_BaseColor", color);
        }

        if (mat.HasProperty("_Color"))
        {
            mat.SetColor("_Color", color);
        }

        if (mat.HasProperty("_Smoothness"))
        {
            mat.SetFloat("_Smoothness", smoothness);
        }

        if (mat.HasProperty("_Metallic"))
        {
            mat.SetFloat("_Metallic", metallic);
        }

        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material LoadBallMaterial(int ballIndex)
    {
        BallCatalogEntry entry = BallCatalog.GetByIndex(ballIndex);
        if (entry == null)
        {
            return GetOrCreateMaterial("FallbackBall", Color.white, 0.45f, 0.1f);
        }

        Material existing = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/{entry.MaterialName}.mat");
        if (existing != null)
        {
            return existing;
        }

        return GetOrCreateMaterial($"Preview_{entry.Id}", entry.SwatchColor, 0.45f, 0.1f);
    }

    private static Color SampleBallColor(BallCatalogEntry entry)
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/{entry.MaterialName}.mat");
        if (existing != null && existing.HasProperty("_BaseColor"))
        {
            return existing.GetColor("_BaseColor");
        }

        return entry.SwatchColor;
    }

    private static GameObject BuildShopStallPrefab(HubMaterials mats, Font font)
    {
        GameObject root = new GameObject("PlayerShopStall");

        CreateBox("BaseRim", root.transform, new Vector3(0f, 0.13f, 0f), new Vector3(7.0f, 0.26f, 5.2f), mats.WoodDark, true);
        CreateBox("FloorGreen", root.transform, new Vector3(0f, 0.36f, 0f), new Vector3(6.3f, 0.22f, 4.5f), mats.ShopFloorGreen, true);

        CreateBox("CounterFront", root.transform, new Vector3(0f, 1.02f, 0.18f), new Vector3(5.2f, 1.12f, 0.36f), mats.WoodLight, true);
        CreateBox("CounterTop", root.transform, new Vector3(0f, 1.62f, 0.18f), new Vector3(5.45f, 0.14f, 0.66f), mats.WoodDark, true);
        CreateBox("CounterLeft", root.transform, new Vector3(-2.46f, 1.02f, -0.78f), new Vector3(0.32f, 1.12f, 2.24f), mats.WoodLight, true);
        CreateBox("CounterRight", root.transform, new Vector3(2.46f, 1.02f, -0.78f), new Vector3(0.32f, 1.12f, 2.24f), mats.WoodLight, true);
        CreateBox("CounterBackTrim", root.transform, new Vector3(0f, 0.72f, -1.78f), new Vector3(5.2f, 0.50f, 0.24f), mats.WoodDark, false);

        Vector3[] postPositions =
        {
            new Vector3(-2.44f, 2.52f, 0.16f),
            new Vector3(2.44f, 2.52f, 0.16f),
            new Vector3(-2.44f, 2.86f, -1.72f),
            new Vector3(2.44f, 2.86f, -1.72f)
        };
        float[] postHeights = { 2.0f, 2.0f, 2.68f, 2.68f };
        for (int i = 0; i < postPositions.Length; i++)
        {
            CreateBox($"Post_{i}", root.transform, postPositions[i], new Vector3(0.24f, postHeights[i], 0.24f), mats.WoodDark, false);
        }

        Transform awning = new GameObject("Awning").transform;
        awning.SetParent(root.transform, false);
        awning.localPosition = new Vector3(0f, 3.82f, -0.62f);
        awning.localRotation = Quaternion.Euler(17f, 0f, 0f);

        CreateBox("AwningFrame", awning, new Vector3(0f, -0.09f, 0f), new Vector3(6.16f, 0.12f, 3.06f), mats.WoodDark, false);

        int stripeCount = 9;
        float totalWidth = 6.0f;
        float stripeWidth = totalWidth / stripeCount;
        for (int i = 0; i < stripeCount; i++)
        {
            float x = -totalWidth * 0.5f + stripeWidth * (i + 0.5f);
            Material stripeMat = i % 2 == 0 ? mats.AwningGreen : mats.AwningWhite;
            CreateBox($"Stripe_{i}", awning, new Vector3(x, 0.04f, 0f), new Vector3(stripeWidth - 0.01f, 0.14f, 2.96f), stripeMat, false);
        }

        GameObject signBoard = CreateBox("SignBoard", awning, new Vector3(0f, 0.42f, 0.88f), new Vector3(3.9f, 0.92f, 0.20f), mats.SignDark, false);
        CreateBox("SignFrame", signBoard.transform, new Vector3(0f, 0f, -0.04f), new Vector3(1.04f, 1.12f, 0.8f), mats.WoodDark, false);
        TextMesh signText = CreateWorldText("SignLabel", signBoard.transform, "PLAYER SHOP", font, 52, 0.09f, Color.white, FontStyle.Bold);
        signText.transform.localPosition = new Vector3(0f, 0f, 0.58f);
        signText.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        signText.transform.localScale = new Vector3(1f / 3.9f, 1f / 0.92f, 1f);

        int[] displayBalls = { 0, 1, 4, 6 };
        float crateSpacing = 1.46f;
        float crateStartX = -crateSpacing * 1.5f;
        for (int i = 0; i < displayBalls.Length; i++)
        {
            float cx = crateStartX + i * crateSpacing;
            Transform crate = new GameObject($"DisplayCrate_{i}").transform;
            crate.SetParent(root.transform, false);
            crate.localPosition = new Vector3(cx, 0.47f, 1.38f);

            CreateBox("CrateBase", crate, new Vector3(0f, 0.30f, 0f), new Vector3(1.02f, 0.60f, 0.94f), mats.WoodDark, false);
            CreateBox("CrateTop", crate, new Vector3(0f, 0.67f, 0f), new Vector3(1.22f, 0.16f, 1.14f), mats.WoodLight, false);

            GameObject preview = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            preview.name = $"PreviewBall_{i}";
            preview.transform.SetParent(crate, false);
            preview.transform.localPosition = new Vector3(0f, 1.06f, 0f);
            preview.transform.localScale = Vector3.one * 0.62f;
            StripCollider(preview);
            preview.GetComponent<Renderer>().sharedMaterial = LoadBallMaterial(displayBalls[i]);
        }

        BoxCollider frontBlock = root.AddComponent<BoxCollider>();
        frontBlock.center = new Vector3(0f, 0.95f, 1.38f);
        frontBlock.size = new Vector3(5.65f, 1.0f, 1.15f);

        return SavePrefabAndCleanup(root, $"{EnvPrefabFolder}/PlayerShopStall.prefab");
    }

    private static GameObject BuildGymPlatformPrefab(HubMaterials mats)
    {
        GameObject root = new GameObject("GymPlatform");
        CreateBox("OuterStep", root.transform, new Vector3(0f, 0.12f, 0f), new Vector3(6.6f, 0.24f, 6.6f), mats.Stone, true);
        CreateBox("InnerDeck", root.transform, new Vector3(0f, 0.30f, 0f), new Vector3(5.6f, 0.18f, 5.6f), mats.WoodDark, true);
        CreateBox("TrimFront", root.transform, new Vector3(0f, 0.40f, 2.72f), new Vector3(5.6f, 0.08f, 0.22f), mats.Gold, false);
        CreateBox("TrimBack", root.transform, new Vector3(0f, 0.40f, -2.72f), new Vector3(5.6f, 0.08f, 0.22f), mats.Gold, false);
        CreateBox("TrimLeft", root.transform, new Vector3(-2.72f, 0.40f, 0f), new Vector3(0.22f, 0.08f, 5.24f), mats.Gold, false);
        CreateBox("TrimRight", root.transform, new Vector3(2.72f, 0.40f, 0f), new Vector3(0.22f, 0.08f, 5.24f), mats.Gold, false);
        CreateBox("PillarLeft", root.transform, new Vector3(-2.35f, 2.0f, -2.25f), new Vector3(0.55f, 3.25f, 0.55f), mats.Stone, true);
        CreateBox("PillarRight", root.transform, new Vector3(2.35f, 2.0f, -2.25f), new Vector3(0.55f, 3.25f, 0.55f), mats.Stone, true);
        CreateBox("CapLeft", root.transform, new Vector3(-2.35f, 3.72f, -2.25f), new Vector3(0.76f, 0.22f, 0.76f), mats.Gold, false);
        CreateBox("CapRight", root.transform, new Vector3(2.35f, 3.72f, -2.25f), new Vector3(0.76f, 0.22f, 0.76f), mats.Gold, false);
        return SavePrefabAndCleanup(root, $"{EnvPrefabFolder}/GymPlatform.prefab");
    }

    private static GameObject BuildTreePrefab(HubMaterials mats)
    {
        GameObject root = new GameObject("StylizedTree");
        CreateBox("Trunk", root.transform, new Vector3(0f, 1.35f, 0f), new Vector3(0.85f, 2.7f, 0.85f), mats.Trunk, true);
        CreateBox("CrownLow", root.transform, new Vector3(0f, 3.25f, 0f), new Vector3(3.1f, 1.65f, 3.1f), mats.FoliageA, false);
        CreateBox("CrownMid", root.transform, new Vector3(0f, 4.45f, 0f), new Vector3(2.35f, 1.35f, 2.35f), mats.FoliageB, false);
        CreateBox("CrownTop", root.transform, new Vector3(0f, 5.35f, 0f), new Vector3(1.35f, 0.85f, 1.35f), mats.FoliageA, false);
        return SavePrefabAndCleanup(root, $"{EnvPrefabFolder}/StylizedTree.prefab");
    }

    private static GameObject BuildProtagonistPrefab(HubMaterials mats)
    {
        GameObject root = new GameObject("HubProtagonist");
        root.tag = "Player";

        CharacterController cc = root.AddComponent<CharacterController>();
        cc.center = new Vector3(0f, 1.0f, 0f);
        cc.height = 2.0f;
        cc.radius = 0.45f;
        cc.stepOffset = 0.45f;

        Transform visual = BuildBlockyCharacterVisual(root.transform, mats, mats.PlayerShirt, mats.PlayerCap, true);

        HubPlayerController controller = root.AddComponent<HubPlayerController>();
        SerializedObject so = new SerializedObject(controller);
        so.FindProperty("visualRoot").objectReferenceValue = visual;
        so.ApplyModifiedPropertiesWithoutUndo();

        root.AddComponent<HubInteractor>();
        return SavePrefabAndCleanup(root, $"{CharPrefabFolder}/HubProtagonist.prefab");
    }

    private static GameObject BuildMerchantPrefab(HubMaterials mats, Font font)
    {
        GameObject root = new GameObject("MerchantNpc");
        BuildBlockyCharacterVisual(root.transform, mats, mats.MerchantShirt, mats.MerchantApron, true);
        CreateBox("ApronFront", root.transform, new Vector3(0f, 1.02f, 0.25f), new Vector3(0.68f, 0.72f, 0.08f), mats.MerchantApron, false);

        GameObject interactZone = new GameObject("InteractZone");
        interactZone.transform.SetParent(root.transform, false);
        interactZone.transform.localPosition = new Vector3(0f, 0.8f, 2.75f);
        SphereCollider trigger = interactZone.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 3.3f;

        Transform promptPoint = new GameObject("PromptPoint").transform;
        promptPoint.SetParent(root.transform, false);
        promptPoint.localPosition = new Vector3(0f, 1.9f, 2.1f);

        Transform billboard = new GameObject("LabelBillboard").transform;
        billboard.SetParent(root.transform, false);
        billboard.localPosition = new Vector3(0f, 2.65f, 0f);
        billboard.gameObject.AddComponent<WorldBillboard>();
        CreateWorldText("NameText", billboard, "MERCHANT", font, 40, 0.075f, new Color(0.75f, 1f, 0.78f), FontStyle.Bold);

        MerchantNpc npc = root.AddComponent<MerchantNpc>();
        SerializedObject so = new SerializedObject(npc);
        so.FindProperty("promptPoint").objectReferenceValue = promptPoint;
        so.ApplyModifiedPropertiesWithoutUndo();

        return SavePrefabAndCleanup(root, $"{CharPrefabFolder}/MerchantNpc.prefab");
    }

    private static GameObject BuildGymMasterPrefab(HubMaterials mats, Font font)
    {
        GameObject root = new GameObject("GymMasterNpc");
        BuildBlockyCharacterVisual(root.transform, mats, mats.PlayerCap, mats.Gold, false);
        CreateBox("Headband", root.transform, new Vector3(0f, 1.98f, 0f), new Vector3(0.66f, 0.14f, 0.66f), mats.Gold, false);

        SphereCollider trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 1.0f, 1.25f);
        trigger.radius = 3.2f;

        CapsuleCollider bodyCollider = root.AddComponent<CapsuleCollider>();
        bodyCollider.center = new Vector3(0f, 1.05f, 0f);
        bodyCollider.height = 2.1f;
        bodyCollider.radius = 0.45f;

        Transform promptPoint = new GameObject("PromptPoint").transform;
        promptPoint.SetParent(root.transform, false);
        promptPoint.localPosition = new Vector3(0f, 2.0f, 0.9f);

        Transform emblemRoot = new GameObject("EmblemRoot").transform;
        emblemRoot.SetParent(root.transform, false);
        emblemRoot.localPosition = new Vector3(0f, 4.15f, -0.55f);

        Transform billboard = new GameObject("LabelBillboard").transform;
        billboard.SetParent(root.transform, false);
        billboard.localPosition = new Vector3(0f, 3.05f, 0f);
        billboard.gameObject.AddComponent<WorldBillboard>();

        TextMesh title = CreateWorldText("TitleText", billboard, "GYM MASTER", font, 44, 0.078f, Color.white, FontStyle.Bold);
        title.transform.localPosition = new Vector3(0f, 0.30f, 0f);
        TextMesh status = CreateWorldText("StatusText", billboard, "100 Coins", font, 32, 0.068f, new Color(1f, 0.87f, 0.34f), FontStyle.Bold);
        status.transform.localPosition = new Vector3(0f, -0.14f, 0f);

        GymMasterNpc npc = root.AddComponent<GymMasterNpc>();
        SerializedObject so = new SerializedObject(npc);
        so.FindProperty("promptPoint").objectReferenceValue = promptPoint;
        so.FindProperty("statusBannerText").objectReferenceValue = status;
        so.FindProperty("emblemRoot").objectReferenceValue = emblemRoot;
        so.ApplyModifiedPropertiesWithoutUndo();

        return SavePrefabAndCleanup(root, $"{CharPrefabFolder}/GymMasterNpc.prefab");
    }

    private static Transform BuildBlockyCharacterVisual(
        Transform parent,
        HubMaterials mats,
        Material torsoMat,
        Material hatMat,
        bool includeCap)
    {
        Transform visual = new GameObject("Visual").transform;
        visual.SetParent(parent, false);

        CreateBox("LegLeft", visual, new Vector3(-0.20f, 0.36f, 0f), new Vector3(0.32f, 0.72f, 0.34f), mats.DarkPants, false);
        CreateBox("LegRight", visual, new Vector3(0.20f, 0.36f, 0f), new Vector3(0.32f, 0.72f, 0.34f), mats.DarkPants, false);
        CreateBox("Torso", visual, new Vector3(0f, 1.12f, 0f), new Vector3(0.80f, 0.84f, 0.44f), torsoMat, false);
        CreateBox("ArmLeft", visual, new Vector3(-0.56f, 1.10f, 0f), new Vector3(0.26f, 0.78f, 0.30f), torsoMat, false);
        CreateBox("ArmRight", visual, new Vector3(0.56f, 1.10f, 0f), new Vector3(0.26f, 0.78f, 0.30f), torsoMat, false);
        CreateBox("Head", visual, new Vector3(0f, 1.86f, 0f), new Vector3(0.62f, 0.62f, 0.62f), mats.Skin, false);
        CreateBox("EyeLeft", visual, new Vector3(-0.14f, 1.88f, 0.31f), new Vector3(0.10f, 0.12f, 0.04f), mats.EyeDark, false);
        CreateBox("EyeRight", visual, new Vector3(0.14f, 1.88f, 0.31f), new Vector3(0.10f, 0.12f, 0.04f), mats.EyeDark, false);

        if (includeCap)
        {
            CreateBox("CapTop", visual, new Vector3(0f, 2.20f, 0f), new Vector3(0.68f, 0.16f, 0.68f), hatMat, false);
            CreateBox("CapBrim", visual, new Vector3(0f, 2.13f, 0.36f), new Vector3(0.62f, 0.08f, 0.28f), hatMat, false);
        }

        return visual;
    }

    private static void SpawnGymStation(
        Scene scene,
        GameObject platformPrefab,
        GameObject masterPrefab,
        HubMaterials mats,
        MasterSpec spec)
    {
        Quaternion facing = LookAtPlaza(spec.Position);
        GameObject station = new GameObject(spec.ObjectName);
        station.transform.SetPositionAndRotation(spec.Position, facing);

        Material baseMat = GetOrCreateMaterial($"{spec.MasterId}_Base", spec.BaseColor, 0.22f, 0.1f);
        Material trimMat = GetOrCreateMaterial($"{spec.MasterId}_Trim", spec.TrimColor, 0.5f, spec.IsBoss ? 0.55f : 0.2f);
        Material tunicMat = GetOrCreateMaterial($"{spec.MasterId}_Tunic", spec.TunicColor, 0.22f, 0.08f);
        Material accentMat = GetOrCreateMaterial($"{spec.MasterId}_Accent", spec.AccentColor, 0.5f, 0.35f);

        GameObject platform = (GameObject)PrefabUtility.InstantiatePrefab(platformPrefab, scene);
        platform.transform.SetParent(station.transform, false);
        platform.transform.localScale = spec.IsBoss ? new Vector3(1.18f, 1.25f, 1.18f) : Vector3.one;

        ApplyMaterialToChild(platform.transform, "InnerDeck", baseMat);
        ApplyMaterialToChild(platform.transform, "OuterStep", spec.IsBoss ? baseMat : mats.Stone);
        ApplyMaterialToChild(platform.transform, "TrimFront", trimMat);
        ApplyMaterialToChild(platform.transform, "TrimBack", trimMat);
        ApplyMaterialToChild(platform.transform, "TrimLeft", trimMat);
        ApplyMaterialToChild(platform.transform, "TrimRight", trimMat);
        ApplyMaterialToChild(platform.transform, "PillarLeft", spec.IsBoss ? baseMat : mats.Stone);
        ApplyMaterialToChild(platform.transform, "PillarRight", spec.IsBoss ? baseMat : mats.Stone);
        ApplyMaterialToChild(platform.transform, "CapLeft", trimMat);
        ApplyMaterialToChild(platform.transform, "CapRight", trimMat);

        if (spec.IsBoss)
        {
            CreateBox("BossArch", station.transform, new Vector3(0f, 4.95f, -2.66f), new Vector3(6.6f, 0.48f, 0.65f), trimMat, false);
            CreateBox("BossCrown", station.transform, new Vector3(0f, 5.42f, -2.66f), new Vector3(1.5f, 0.46f, 0.55f), mats.Gold, false);
        }

        GameObject masterObj = (GameObject)PrefabUtility.InstantiatePrefab(masterPrefab, scene);
        masterObj.name = spec.DisplayName;
        masterObj.transform.SetParent(station.transform, false);
        float deckY = spec.IsBoss ? 0.49f : 0.39f;
        masterObj.transform.localPosition = new Vector3(0f, deckY, -0.35f);
        masterObj.transform.localScale = spec.IsBoss ? Vector3.one * 1.18f : Vector3.one;

        Transform visual = masterObj.transform.Find("Visual");
        if (visual != null)
        {
            ApplyMaterialToChild(visual, "Torso", tunicMat);
            ApplyMaterialToChild(visual, "ArmLeft", tunicMat);
            ApplyMaterialToChild(visual, "ArmRight", tunicMat);
        }

        ApplyMaterialToChild(masterObj.transform, "Headband", accentMat);

        Transform titleTf = masterObj.transform.Find("LabelBillboard/TitleText");
        if (titleTf != null && titleTf.TryGetComponent(out TextMesh titleMesh))
        {
            titleMesh.text = spec.DisplayName.ToUpperInvariant();
            titleMesh.color = spec.IsBoss ? new Color(1f, 0.88f, 0.36f) : Color.white;
        }

        Transform emblemRoot = masterObj.transform.Find("EmblemRoot");
        if (emblemRoot != null && spec.EmblemBallIndices != null && spec.EmblemBallIndices.Length > 0)
        {
            int count = spec.EmblemBallIndices.Length;
            float orbitRadius = count == 1 ? 0f : 0.92f;
            for (int i = 0; i < count; i++)
            {
                float angle = (Mathf.PI * 2f / count) * i;
                GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = $"EmblemBall_{i}";
                orb.transform.SetParent(emblemRoot, false);
                orb.transform.localPosition = new Vector3(Mathf.Cos(angle) * orbitRadius, 0f, Mathf.Sin(angle) * orbitRadius);
                orb.transform.localScale = Vector3.one * (count == 1 ? 0.88f : 0.66f);
                StripCollider(orb);
                orb.GetComponent<Renderer>().sharedMaterial = LoadBallMaterial(spec.EmblemBallIndices[i]);
            }
        }

        GymMasterNpc npc = masterObj.GetComponent<GymMasterNpc>();
        SerializedObject so = new SerializedObject(npc);
        SerializedProperty challengeProp = so.FindProperty("challenge");
        challengeProp.FindPropertyRelative("masterId").stringValue = spec.MasterId;
        challengeProp.FindPropertyRelative("displayName").stringValue = spec.DisplayName;
        challengeProp.FindPropertyRelative("stageLabel").stringValue = spec.StageLabel;
        challengeProp.FindPropertyRelative("greeting").stringValue = spec.Greeting;
        challengeProp.FindPropertyRelative("victoryDialogue").stringValue = spec.VictoryDialogue;
        challengeProp.FindPropertyRelative("winsToWin").intValue = spec.WinsToWin;
        challengeProp.FindPropertyRelative("maxRounds").intValue = spec.MaxRounds;
        challengeProp.FindPropertyRelative("coinReward").intValue = spec.CoinReward;
        challengeProp.FindPropertyRelative("grantsVictoryBadge").boolValue = spec.GrantsVictoryBadge;

        SerializedProperty indicesProp = challengeProp.FindPropertyRelative("enemyBallIndices");
        indicesProp.arraySize = spec.EnemyBallIndices.Length;
        for (int i = 0; i < spec.EnemyBallIndices.Length; i++)
        {
            indicesProp.GetArrayElementAtIndex(i).intValue = spec.EnemyBallIndices[i];
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        npc.RefreshBanner();
    }

    private static void ConfigureLightingAndSky()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.66f, 0.82f, 0.98f);
        RenderSettings.ambientEquatorColor = new Color(0.56f, 0.64f, 0.56f);
        RenderSettings.ambientGroundColor = new Color(0.32f, 0.36f, 0.28f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.68f, 0.84f, 0.98f);
        RenderSettings.fogStartDistance = 48f;
        RenderSettings.fogEndDistance = 105f;

        GameObject lightObj = new GameObject("Directional Light");
        lightObj.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        Light dirLight = lightObj.AddComponent<Light>();
        dirLight.type = LightType.Directional;
        dirLight.color = new Color(1f, 0.96f, 0.88f);
        dirLight.intensity = 1.35f;
        dirLight.shadows = LightShadows.Soft;
        TryAddComponent(lightObj, "UnityEngine.Rendering.Universal.UniversalAdditionalLightData, Unity.RenderPipelines.Universal.Runtime");
    }

    private static void BuildGroundAndCourtyard(HubMaterials mats)
    {
        Transform env = new GameObject("Environment").transform;
        CreateBox("MeadowGround", env, new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 60f), mats.Grass, true);

        GameObject plaza = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        plaza.name = "CentralCourtyard";
        plaza.transform.SetParent(env, false);
        plaza.transform.localPosition = new Vector3(0f, -0.02f, 0f);
        plaza.transform.localScale = new Vector3(11.5f, 0.06f, 11.5f);
        StripCollider(plaza);
        plaza.GetComponent<Renderer>().sharedMaterial = mats.Stone;

        GameObject innerRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        innerRing.name = "CourtyardCenterDisc";
        innerRing.transform.SetParent(env, false);
        innerRing.transform.localPosition = new Vector3(0f, 0.01f, 0f);
        innerRing.transform.localScale = new Vector3(3.6f, 0.05f, 3.6f);
        StripCollider(innerRing);
        innerRing.GetComponent<Renderer>().sharedMaterial = mats.PathStone;

        CreateWalkway(env, "Path_Spawn", new Vector3(0f, 0f, -15f), Vector3.zero, 3.0f, mats.PathStone);
        CreateWalkway(env, "Path_Shop", Vector3.zero, new Vector3(-9.5f, 0f, -2.2f), 2.7f, mats.PathStone);
        CreateWalkway(env, "Path_Master1", Vector3.zero, new Vector3(9.5f, 0f, -2.2f), 2.7f, mats.PathStone);
        CreateWalkway(env, "Path_Master2", Vector3.zero, new Vector3(-11f, 0f, 10.5f), 2.7f, mats.PathStone);
        CreateWalkway(env, "Path_Master3", Vector3.zero, new Vector3(11f, 0f, 10.5f), 2.7f, mats.PathStone);
    }

    private static void CreateWalkway(Transform parent, string name, Vector3 from, Vector3 to, float width, Material mat)
    {
        Vector3 delta = to - from;
        float length = delta.magnitude;
        GameObject strip = CreateBox(name, parent, (from + to) * 0.5f + new Vector3(0f, 0.02f, 0f), new Vector3(width, 0.04f, length), mat, false);
        if (delta.sqrMagnitude > 0.001f)
        {
            strip.transform.rotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
        }
    }

    private static void BuildPerimeterFence(HubMaterials mats)
    {
        Transform fence = new GameObject("PerimeterFence").transform;
        float half = 27.5f;
        float length = half * 2f;

        CreateFenceSide(fence, "North", new Vector3(0f, 0f, half), Vector3.right, length, mats);
        CreateFenceSide(fence, "South", new Vector3(0f, 0f, -half), Vector3.right, length, mats);
        CreateFenceSide(fence, "East", new Vector3(half, 0f, 0f), Vector3.forward, length, mats);
        CreateFenceSide(fence, "West", new Vector3(-half, 0f, 0f), Vector3.forward, length, mats);
    }

    private static void CreateFenceSide(Transform parent, string label, Vector3 center, Vector3 axis, float length, HubMaterials mats)
    {
        Quaternion rot = Quaternion.LookRotation(Vector3.Cross(Vector3.up, axis), Vector3.up);
        Transform side = new GameObject($"Fence_{label}").transform;
        side.SetParent(parent, false);
        side.SetPositionAndRotation(center, rot);

        CreateBox("RailLow", side, new Vector3(0f, 0.55f, 0f), new Vector3(length, 0.16f, 0.16f), mats.WoodLight, false);
        CreateBox("RailHigh", side, new Vector3(0f, 1.15f, 0f), new Vector3(length, 0.16f, 0.16f), mats.WoodLight, false);

        int posts = 14;
        for (int i = 0; i <= posts; i++)
        {
            float x = -length * 0.5f + (length / posts) * i;
            CreateBox($"Post_{i}", side, new Vector3(x, 0.72f, 0f), new Vector3(0.28f, 1.44f, 0.28f), mats.WoodDark, false);
        }

        BoxCollider barrier = side.gameObject.AddComponent<BoxCollider>();
        barrier.center = new Vector3(0f, 2.2f, 0f);
        barrier.size = new Vector3(length, 4.4f, 0.6f);
    }

    private static void ScatterTrees(GameObject treePrefab)
    {
        Transform grove = new GameObject("Trees").transform;
        Vector3[] positions =
        {
            new Vector3(-21f, 0f, -20f),
            new Vector3(-13f, 0f, -22f),
            new Vector3(13f, 0f, -22f),
            new Vector3(21f, 0f, -20f),
            new Vector3(-22f, 0f, -10f),
            new Vector3(22f, 0f, -10f),
            new Vector3(-22f, 0f, 4f),
            new Vector3(22f, 0f, 4f),
            new Vector3(-22f, 0f, 19f),
            new Vector3(-13f, 0f, 22f),
            new Vector3(0f, 0f, 21.5f),
            new Vector3(13f, 0f, 22f),
            new Vector3(22f, 0f, 19f),
            new Vector3(-4.8f, 0f, 18.5f),
            new Vector3(4.8f, 0f, 18.5f)
        };

        float[] scales = { 1.15f, 0.92f, 1.05f, 1.2f, 0.98f };
        for (int i = 0; i < positions.Length; i++)
        {
            GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(treePrefab);
            tree.name = $"Tree_{i:00}";
            tree.transform.SetParent(grove, false);
            tree.transform.SetPositionAndRotation(positions[i], Quaternion.Euler(0f, i * 37f, 0f));
            tree.transform.localScale = Vector3.one * scales[i % scales.Length];
        }
    }

    private static HubCameraRig CreateHubCamera(Transform target)
    {
        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.56f, 0.80f, 0.98f);
        cam.fieldOfView = 56f;
        cam.nearClipPlane = 0.2f;
        cam.farClipPlane = 115f;
        cam.useOcclusionCulling = false;
        camObj.AddComponent<AudioListener>();
        TryAddComponent(camObj, "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");

        HubCameraRig rig = camObj.AddComponent<HubCameraRig>();
        SerializedObject so = new SerializedObject(rig);
        so.FindProperty("target").objectReferenceValue = target;
        so.ApplyModifiedPropertiesWithoutUndo();
        rig.SnapBehindTarget();
        return rig;
    }

    private static void CreateEventSystem()
    {
        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
        InputSystemUIInputModule uiModule = esObj.AddComponent<InputSystemUIInputModule>();
        uiModule.AssignDefaultActions();
    }

    private static HubUiController CreateHubCanvas(Font font, Sprite uiSprite, HubPlayerController player, HubCameraRig cameraRig)
    {
        GameObject canvasObj = new GameObject("HubCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();
        RectTransform root = canvasObj.GetComponent<RectTransform>();

        Image coinsBg = CreateUiPanel("CoinsPill", root, uiSprite, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -28f), new Vector2(230f, 54f), new Color(0.11f, 0.14f, 0.20f, 0.90f));
        Text coinsText = CreateUiText("CoinsText", coinsBg.rectTransform, font, "COINS: 0", 24, FontStyle.Bold, new Color(0.98f, 0.82f, 0.28f), TextAnchor.MiddleCenter);
        StretchFill(coinsText.rectTransform, 10f, 4f);

        Image unlockedBg = CreateUiPanel("UnlockedPill", root, uiSprite, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(276f, -28f), new Vector2(210f, 54f), new Color(0.11f, 0.14f, 0.20f, 0.90f));
        Text unlockedText = CreateUiText("UnlockedText", unlockedBg.rectTransform, font, "BALLS: 1/8", 22, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        StretchFill(unlockedText.rectTransform, 10f, 4f);

        Image badgeBg = CreateUiPanel("BadgePill", root, uiSprite, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(500f, -28f), new Vector2(260f, 54f), new Color(0.14f, 0.17f, 0.24f, 0.90f));
        Text badgeText = CreateUiText("BadgeText", badgeBg.rectTransform, font, "BADGE: LOCKED", 21, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        StretchFill(badgeText.rectTransform, 10f, 4f);

        Image controlsBg = CreateUiPanel("ControlsHint", root, uiSprite, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-32f, -28f), new Vector2(500f, 48f), new Color(0.10f, 0.13f, 0.19f, 0.78f));
        Text controlsText = CreateUiText("Text", controlsBg.rectTransform, font, "WASD: Move  |  Space: Jump  |  RMB: Orbit  |  E: Interact", 16, FontStyle.Normal, new Color(0.86f, 0.90f, 0.96f), TextAnchor.MiddleCenter);
        StretchFill(controlsText.rectTransform, 12f, 4f);

        Image objectiveBg = CreateUiPanel("ObjectiveBanner", root, uiSprite, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(32f, 28f), new Vector2(690f, 52f), new Color(0.10f, 0.13f, 0.19f, 0.86f));
        Text objectiveText = CreateUiText("ObjectiveText", objectiveBg.rectTransform, font, "Next: Challenge Master 1 (Beginner) on the right for 100 Coins.", 19, FontStyle.Bold, new Color(0.92f, 0.95f, 1f), TextAnchor.MiddleLeft);
        StretchFill(objectiveText.rectTransform, 20f, 6f);

        Button resetProgressBtn = CreateUiButton("ResetProgressButton", root, uiSprite, font, "RESET PROGRESS", 17, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-32f, 28f), new Vector2(224f, 52f), new Color(0.64f, 0.20f, 0.22f, 0.92f), out _);
        Navigation resetNav = resetProgressBtn.navigation;
        resetNav.mode = Navigation.Mode.None;
        resetProgressBtn.navigation = resetNav;

        Image promptBg = CreateUiPanel("InteractPrompt", root, uiSprite, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 118f), new Vector2(490f, 56f), new Color(0.10f, 0.14f, 0.22f, 0.94f));
        Text promptText = CreateUiText("PromptText", promptBg.rectTransform, font, "[E] Interact", 22, FontStyle.Bold, new Color(1f, 0.90f, 0.42f), TextAnchor.MiddleCenter);
        StretchFill(promptText.rectTransform, 16f, 6f);
        promptBg.gameObject.SetActive(false);

        Image dialogueOverlay = CreateUiPanel("DialoguePanel", root, uiSprite, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.03f, 0.04f, 0.07f, 0.42f));
        Image dialogueCard = CreateUiPanel("Card", dialogueOverlay.rectTransform, uiSprite, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 54f), new Vector2(960f, 280f), new Color(0.10f, 0.13f, 0.20f, 0.97f));
        CreateUiPanel("TopAccent", dialogueCard.rectTransform, uiSprite, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 6f), new Color(0.24f, 0.68f, 0.36f, 1f));

        Text speakerText = CreateUiText("Speaker", dialogueCard.rectTransform, font, "Speaker", 30, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
        SetAnchoredRect(speakerText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(-68f, 40f));

        Text subtitleText = CreateUiText("Subtitle", dialogueCard.rectTransform, font, "STAGE", 16, FontStyle.Bold, new Color(0.96f, 0.80f, 0.30f), TextAnchor.MiddleLeft);
        SetAnchoredRect(subtitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(-68f, 24f));

        Text bodyText = CreateUiText("Body", dialogueCard.rectTransform, font, "", 21, FontStyle.Normal, new Color(0.90f, 0.93f, 0.98f), TextAnchor.UpperLeft);
        bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        bodyText.verticalOverflow = VerticalWrapMode.Truncate;
        SetAnchoredRect(bodyText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(-68f, 68f));

        Text metaText = CreateUiText("Meta", dialogueCard.rectTransform, font, "", 16, FontStyle.Bold, new Color(0.68f, 0.82f, 0.98f), TextAnchor.MiddleLeft);
        SetAnchoredRect(metaText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 82f), new Vector2(-68f, 26f));

        Button dialoguePrimaryBtn = CreateUiButton("PrimaryButton", dialogueCard.rectTransform, uiSprite, font, "CHALLENGE", 20, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-34f, 20f), new Vector2(220f, 50f), new Color(0.18f, 0.68f, 0.38f, 1f), out Text dialoguePrimaryLabel);
        Button dialogueCloseBtn = CreateUiButton("CloseButton", dialogueCard.rectTransform, uiSprite, font, "LEAVE", 19, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-270f, 20f), new Vector2(150f, 50f), new Color(0.25f, 0.28f, 0.35f, 1f), out _);
        dialogueOverlay.gameObject.SetActive(false);

        Image shopOverlay = CreateUiPanel("ShopPanel", root, uiSprite, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.03f, 0.04f, 0.07f, 0.68f));
        Image shopCard = CreateUiPanel("Card", shopOverlay.rectTransform, uiSprite, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1140f, 700f), new Color(0.09f, 0.12f, 0.18f, 0.98f));
        CreateUiPanel("TopBanner", shopCard.rectTransform, uiSprite, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 8f), new Color(0.18f, 0.66f, 0.24f, 1f));

        Text shopTitle = CreateUiText("Title", shopCard.rectTransform, font, "PLAYER SHOP - UNLOCK BALLS", 30, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
        SetAnchoredRect(shopTitle.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -26f), new Vector2(560f, 44f));

        Text shopCoinsText = CreateUiText("ShopCoins", shopCard.rectTransform, font, "COINS: 0", 25, FontStyle.Bold, new Color(0.98f, 0.82f, 0.28f), TextAnchor.MiddleRight);
        SetAnchoredRect(shopCoinsText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-178f, -26f), new Vector2(260f, 44f));

        Button shopCloseBtn = CreateUiButton("CloseButton", shopCard.rectTransform, uiSprite, font, "CLOSE", 18, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-36f, -26f), new Vector2(120f, 44f), new Color(0.28f, 0.31f, 0.38f, 1f), out _);

        Text shopFeedbackText = CreateUiText("Feedback", shopCard.rectTransform, font, "Purchase balls with Coins won from Gym Masters.", 18, FontStyle.Normal, new Color(0.80f, 0.85f, 0.92f), TextAnchor.MiddleLeft);
        SetAnchoredRect(shopFeedbackText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(-72f, 26f));

        HubUiController.ShopSlotRefs[] slotRefs = new HubUiController.ShopSlotRefs[BallCatalog.All.Length];
        float cardWidth = 524f;
        float cardHeight = 126f;
        float gapX = 20f;
        float gapY = 16f;
        float startX = -cardWidth * 0.5f - gapX * 0.5f;
        float startY = 164f;

        for (int i = 0; i < BallCatalog.All.Length; i++)
        {
            BallCatalogEntry entry = BallCatalog.All[i];
            int col = i % 2;
            int row = i / 2;
            Vector2 pos = new Vector2(startX + col * (cardWidth + gapX), startY - row * (cardHeight + gapY));

            Image slotBg = CreateUiPanel($"ShopSlot_{entry.Id}", shopCard.rectTransform, uiSprite, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(cardWidth, cardHeight), new Color(0.15f, 0.19f, 0.27f, 0.96f));
            Image swatch = CreateUiPanel("Swatch", slotBg.rectTransform, uiSprite, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(56f, 56f), SampleBallColor(entry));

            Image swatchBadge = CreateUiPanel("EightBadge", swatch.rectTransform, uiSprite, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f), Color.white);
            Text badgeDigit = CreateUiText("Digit", swatchBadge.rectTransform, font, "8", 16, FontStyle.Bold, Color.black, TextAnchor.MiddleCenter);
            StretchFill(badgeDigit.rectTransform, 0f, 0f);
            swatchBadge.gameObject.SetActive(entry.HasWhiteBadge);

            Text nameText = CreateUiText("Name", slotBg.rectTransform, font, entry.DisplayName, 21, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            SetAnchoredRect(nameText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(88f, -14f), new Vector2(246f, 28f));

            Text statsText = CreateUiText("Stats", slotBg.rectTransform, font, entry.StatsSummary, 14, FontStyle.Bold, new Color(0.68f, 0.84f, 0.98f), TextAnchor.MiddleLeft);
            SetAnchoredRect(statsText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(88f, -44f), new Vector2(246f, 22f));

            Text passiveText = CreateUiText("Passive", slotBg.rectTransform, font, entry.PassiveSummary, 14, FontStyle.Normal, new Color(0.84f, 0.87f, 0.92f), TextAnchor.UpperLeft);
            passiveText.horizontalOverflow = HorizontalWrapMode.Wrap;
            SetAnchoredRect(passiveText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(88f, -68f), new Vector2(248f, 48f));

            Button buyBtn = CreateUiButton("BuyButton", slotBg.rectTransform, uiSprite, font, "OWNED", 15, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(162f, 52f), new Color(0.90f, 0.64f, 0.14f, 1f), out Text buyLabel);
            ColorBlock colors = buyBtn.colors;
            colors.disabledColor = Color.white;
            buyBtn.colors = colors;

            slotRefs[i] = new HubUiController.ShopSlotRefs
            {
                cardBackground = slotBg,
                swatchImage = swatch,
                swatchBadge = swatchBadge.gameObject,
                nameText = nameText,
                statsText = statsText,
                passiveText = passiveText,
                actionButton = buyBtn,
                actionButtonImage = buyBtn.targetGraphic as Image,
                actionButtonText = buyLabel
            };
        }

        shopOverlay.gameObject.SetActive(false);

        HubUiController ui = canvasObj.AddComponent<HubUiController>();
        SerializedObject so = new SerializedObject(ui);
        so.FindProperty("playerController").objectReferenceValue = player;
        so.FindProperty("cameraRig").objectReferenceValue = cameraRig;
        so.FindProperty("coinsText").objectReferenceValue = coinsText;
        so.FindProperty("unlockedText").objectReferenceValue = unlockedText;
        so.FindProperty("badgeBackground").objectReferenceValue = badgeBg;
        so.FindProperty("badgeText").objectReferenceValue = badgeText;
        so.FindProperty("objectiveText").objectReferenceValue = objectiveText;
        so.FindProperty("promptRoot").objectReferenceValue = promptBg.gameObject;
        so.FindProperty("promptText").objectReferenceValue = promptText;
        so.FindProperty("dialogueRoot").objectReferenceValue = dialogueOverlay.gameObject;
        so.FindProperty("dialogueSpeakerText").objectReferenceValue = speakerText;
        so.FindProperty("dialogueSubtitleText").objectReferenceValue = subtitleText;
        so.FindProperty("dialogueBodyText").objectReferenceValue = bodyText;
        so.FindProperty("dialogueMetaText").objectReferenceValue = metaText;
        so.FindProperty("dialoguePrimaryButton").objectReferenceValue = dialoguePrimaryBtn;
        so.FindProperty("dialoguePrimaryLabel").objectReferenceValue = dialoguePrimaryLabel;
        so.FindProperty("dialogueCloseButton").objectReferenceValue = dialogueCloseBtn;
        so.FindProperty("shopRoot").objectReferenceValue = shopOverlay.gameObject;
        so.FindProperty("shopCoinsText").objectReferenceValue = shopCoinsText;
        so.FindProperty("shopFeedbackText").objectReferenceValue = shopFeedbackText;
        so.FindProperty("shopCloseButton").objectReferenceValue = shopCloseBtn;
        so.FindProperty("resetProgressButton").objectReferenceValue = resetProgressBtn;

        SerializedProperty slotsProp = so.FindProperty("shopSlots");
        slotsProp.arraySize = slotRefs.Length;
        for (int i = 0; i < slotRefs.Length; i++)
        {
            SerializedProperty el = slotsProp.GetArrayElementAtIndex(i);
            el.FindPropertyRelative("cardBackground").objectReferenceValue = slotRefs[i].cardBackground;
            el.FindPropertyRelative("swatchImage").objectReferenceValue = slotRefs[i].swatchImage;
            el.FindPropertyRelative("swatchBadge").objectReferenceValue = slotRefs[i].swatchBadge;
            el.FindPropertyRelative("nameText").objectReferenceValue = slotRefs[i].nameText;
            el.FindPropertyRelative("statsText").objectReferenceValue = slotRefs[i].statsText;
            el.FindPropertyRelative("passiveText").objectReferenceValue = slotRefs[i].passiveText;
            el.FindPropertyRelative("actionButton").objectReferenceValue = slotRefs[i].actionButton;
            el.FindPropertyRelative("actionButtonImage").objectReferenceValue = slotRefs[i].actionButtonImage;
            el.FindPropertyRelative("actionButtonText").objectReferenceValue = slotRefs[i].actionButtonText;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        return ui;
    }

    private static bool PatchArenaScene(Font font, Sprite uiSprite)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ArenaScenePath) == null)
        {
            return false;
        }

        Scene arenaScene = EditorSceneManager.OpenScene(ArenaScenePath, OpenSceneMode.Single);
        ArenaManager arenaManager = UnityEngine.Object.FindAnyObjectByType<ArenaManager>(FindObjectsInactive.Include);
        ArenaHudController hudController = UnityEngine.Object.FindAnyObjectByType<ArenaHudController>(FindObjectsInactive.Include);
        BallSelectionHud selectionHud = UnityEngine.Object.FindAnyObjectByType<BallSelectionHud>(FindObjectsInactive.Include);

        Transform hudCanvas = FindSceneTransform(arenaScene, "HUDCanvas");
        if (hudCanvas != null && selectionHud != null)
        {
            Transform enemyHeader = hudCanvas.Find("BallSelectPanel/Card/EnemyHeader");
            if (enemyHeader != null && enemyHeader.TryGetComponent(out Text enemyHeaderText))
            {
                SerializedObject selSo = new SerializedObject(selectionHud);
                selSo.FindProperty("enemyHeaderText").objectReferenceValue = enemyHeaderText;
                selSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        if (hudCanvas != null && arenaManager != null && hudController != null)
        {
            Transform cardTf = hudCanvas.Find("MatchEndPanel/Card");
            if (cardTf is RectTransform cardRect)
            {
                cardRect.sizeDelta = new Vector2(540f, 330f);

                if (cardRect.Find("WinnerText") is RectTransform winnerRect)
                {
                    winnerRect.anchoredPosition = new Vector2(0f, 102f);
                }

                if (cardRect.Find("FinalScoreText") is RectTransform scoreRect)
                {
                    scoreRect.anchoredPosition = new Vector2(0f, 46f);
                }

                Text rewardText = FindOrCreateChildText(cardRect, "RewardText", font);
                rewardText.text = string.Empty;
                rewardText.fontSize = 19;
                rewardText.fontStyle = FontStyle.Bold;
                rewardText.color = new Color(0.98f, 0.82f, 0.28f, 1f);
                rewardText.alignment = TextAnchor.MiddleCenter;
                SetAnchoredRect(rewardText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(486f, 42f));

                Text restartLabel = null;
                Transform restartTf = cardRect.Find("RestartButton");
                if (restartTf is RectTransform restartRect)
                {
                    restartRect.anchoredPosition = new Vector2(-122f, -92f);
                    restartRect.sizeDelta = new Vector2(212f, 54f);
                    restartLabel = restartRect.GetComponentInChildren<Text>(true);
                }

                Transform existingHubBtn = cardRect.Find("ReturnToHubButton");
                if (existingHubBtn != null)
                {
                    UnityEngine.Object.DestroyImmediate(existingHubBtn.gameObject);
                }

                Button returnBtn = CreateUiButton(
                    "ReturnToHubButton",
                    cardRect,
                    uiSprite,
                    font,
                    "RETURN TO HUB",
                    18,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(122f, -92f),
                    new Vector2(212f, 54f),
                    new Color(0.18f, 0.68f, 0.40f, 1f),
                    out _);
                UnityEventTools.AddPersistentListener(returnBtn.onClick, arenaManager.ReturnToHub);

                SerializedObject hudSo = new SerializedObject(hudController);
                hudSo.FindProperty("rewardText").objectReferenceValue = rewardText;
                hudSo.FindProperty("returnToHubButton").objectReferenceValue = returnBtn;
                if (restartLabel != null)
                {
                    hudSo.FindProperty("restartButtonText").objectReferenceValue = restartLabel;
                }

                hudSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        EditorSceneManager.MarkSceneDirty(arenaScene);
        EditorSceneManager.SaveScene(arenaScene);
        return true;
    }

    private static void UpdateBuildSettings()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(HubScenePath, true)
        };

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ArenaScenePath) != null)
        {
            scenes.Add(new EditorBuildSettingsScene(ArenaScenePath, true));
        }

        EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
        for (int i = 0; i < existing.Length; i++)
        {
            string path = existing[i].path;
            if (path != HubScenePath && path != ArenaScenePath)
            {
                scenes.Add(existing[i]);
            }
        }

        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static Quaternion LookAtPlaza(Vector3 position)
    {
        Vector3 dir = -position;
        dir.y = 0f;
        return dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : Quaternion.identity;
    }

    private static GameObject SavePrefabAndCleanup(GameObject root, string path)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material material, bool keepCollider)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = localPos;
        box.transform.localScale = localScale;
        Renderer rend = box.GetComponent<Renderer>();
        rend.reflectionProbeUsage = ReflectionProbeUsage.Off;
        if (material != null)
        {
            rend.sharedMaterial = material;
        }

        if (!keepCollider)
        {
            StripCollider(box);
        }

        return box;
    }

    private static void StripCollider(GameObject obj)
    {
        Collider col = obj.GetComponent<Collider>();
        if (col != null)
        {
            UnityEngine.Object.DestroyImmediate(col);
        }
    }

    private static void ApplyMaterialToChild(Transform parent, string childName, Material mat)
    {
        Transform child = parent.Find(childName);
        if (child != null && child.TryGetComponent(out Renderer rend))
        {
            rend.sharedMaterial = mat;
        }
    }

    private static TextMesh CreateWorldText(string name, Transform parent, string text, Font font, int fontSize, float characterSize, Color color, FontStyle style)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        TextMesh mesh = obj.AddComponent<TextMesh>();
        mesh.text = text;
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

    private static void MarkHubStaticFlags(Scene scene)
    {
        StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
        string[] staticRoots = { "Environment", "PerimeterFence", "Trees", "PlayerShopStall" };
        for (int i = 0; i < staticRoots.Length; i++)
        {
            Transform root = FindSceneTransform(scene, staticRoots[i]);
            if (root != null)
            {
                SetStaticRecursive(root, flags, staticRoots[i] == "PerimeterFence");
            }
        }

        string[] gyms = { "Gym_Stage1_Beginner", "Gym_Stage2_Normal", "Gym_Stage3_Boss" };
        for (int i = 0; i < gyms.Length; i++)
        {
            Transform station = FindSceneTransform(scene, gyms[i]);
            if (station == null)
            {
                continue;
            }

            for (int c = 0; c < station.childCount; c++)
            {
                Transform child = station.GetChild(c);
                if (child.GetComponent<GymMasterNpc>() == null)
                {
                    SetStaticRecursive(child, flags, false);
                }
            }
        }
    }

    private static void SetStaticRecursive(Transform node, StaticEditorFlags flags, bool disableShadows)
    {
        if (node.GetComponent<WorldBillboard>() == null && node.GetComponent<TextMesh>() == null)
        {
            GameObjectUtility.SetStaticEditorFlags(node.gameObject, flags);
        }

        if (node.TryGetComponent(out MeshRenderer rend))
        {
            rend.reflectionProbeUsage = ReflectionProbeUsage.Off;
            string n = node.name;
            if (disableShadows || n == "MeadowGround" || n == "CentralCourtyard" || n == "CourtyardCenterDisc"
                || n.StartsWith("Path_") || n.StartsWith("Stripe_") || n.StartsWith("Trim")
                || n == "CounterBackTrim" || n == "SignFrame" || node.GetComponent<TextMesh>() != null)
            {
                rend.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        for (int i = 0; i < node.childCount; i++)
        {
            SetStaticRecursive(node.GetChild(i), flags, disableShadows);
        }
    }

    private static Image CreateUiPanel(
        string name,
        RectTransform parent,
        Sprite sprite,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPos,
        Vector2 sizeDelta,
        Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        SetAnchoredRect(rect, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta);
        Image img = obj.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = name == "DialoguePanel" || name == "ShopPanel" || name == "Card";
        return img;
    }

    private static Text CreateUiText(
        string name,
        RectTransform parent,
        Font font,
        string content,
        int fontSize,
        FontStyle style,
        Color color,
        TextAnchor alignment)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Text));
        obj.transform.SetParent(parent, false);
        Text text = obj.GetComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    private static Text FindOrCreateChildText(RectTransform parent, string name, Font font)
    {
        Transform existing = parent.Find(name);
        if (existing != null && existing.TryGetComponent(out Text text))
        {
            return text;
        }

        return CreateUiText(name, parent, font, string.Empty, 18, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);
    }

    private static Button CreateUiButton(
        string name,
        RectTransform parent,
        Sprite sprite,
        Font font,
        string label,
        int fontSize,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPos,
        Vector2 sizeDelta,
        Color bgColor,
        out Text labelText)
    {
        Image bg = CreateUiPanel(name, parent, sprite, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta, bgColor);
        bg.raycastTarget = true;
        Button button = bg.gameObject.AddComponent<Button>();
        button.targetGraphic = bg;
        labelText = CreateUiText("Label", bg.rectTransform, font, label, fontSize, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        StretchFill(labelText.rectTransform, 8f, 4f);
        return button;
    }

    private static void SetAnchoredRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = sizeDelta;
        rect.localScale = Vector3.one;
    }

    private static void StretchFill(RectTransform rect, float padX, float padY)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(padX, padY);
        rect.offsetMax = new Vector2(-padX, -padY);
        rect.localScale = Vector3.one;
    }

    private static Transform FindSceneTransform(Scene scene, string rootName)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i].name == rootName)
            {
                return roots[i].transform;
            }
        }

        return null;
    }

    private static void TryAddComponent(GameObject target, string assemblyQualifiedType)
    {
        Type type = Type.GetType(assemblyQualifiedType);
        if (type != null && target.GetComponent(type) == null)
        {
            target.AddComponent(type);
        }
    }
}
