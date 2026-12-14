using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class HubSceneOptimizer : MonoBehaviour
{
    private readonly struct BatchKey : System.IEquatable<BatchKey>
    {
        public readonly Material Material;
        public readonly ShadowCastingMode Shadows;
        public readonly bool ReceiveShadows;

        public BatchKey(Material material, ShadowCastingMode shadows, bool receiveShadows)
        {
            Material = material;
            Shadows = shadows;
            ReceiveShadows = receiveShadows;
        }

        public bool Equals(BatchKey other)
        {
            return ReferenceEquals(Material, other.Material)
                && Shadows == other.Shadows
                && ReceiveShadows == other.ReceiveShadows;
        }

        public override bool Equals(object obj)
        {
            return obj is BatchKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Material != null ? Material.GetEntityId().GetHashCode() : 0;
                hash = (hash * 397) ^ (int)Shadows;
                hash = (hash * 397) ^ (ReceiveShadows ? 1 : 0);
                return hash;
            }
        }
    }

    private static readonly HashSet<string> NoShadowNames = new()
    {
        "MeadowGround",
        "CentralCourtyard",
        "CourtyardCenterDisc",
        "TrimFront",
        "TrimBack",
        "TrimLeft",
        "TrimRight",
        "CounterBackTrim",
        "EyeLeft",
        "EyeRight",
        "ApronFront",
        "Headband",
        "CapBrim",
        "SignFrame"
    };

    private readonly List<Mesh> runtimeCombinedMeshes = new();
    private bool applied;

    public static void Apply(Scene scene, Canvas hubCanvas)
    {
        if (!scene.IsValid())
        {
            return;
        }

        HubSceneOptimizer existing = FindAnyObjectByType<HubSceneOptimizer>(FindObjectsInactive.Include);
        if (existing != null)
        {
            existing.Optimize(scene, hubCanvas);
            return;
        }

        GameObject host = new GameObject("HubSceneOptimizer");
        SceneManager.MoveGameObjectToScene(host, scene);
        HubSceneOptimizer optimizer = host.AddComponent<HubSceneOptimizer>();
        optimizer.Optimize(scene, hubCanvas);
    }

    private void Optimize(Scene scene, Canvas hubCanvas)
    {
        if (applied)
        {
            return;
        }

        applied = true;
        OptimizeCamera();
        OptimizeCanvasRaycasts(hubCanvas);
        OptimizeAndMergeSceneGeometry(scene);
    }

    private void OnDestroy()
    {
        for (int i = 0; i < runtimeCombinedMeshes.Count; i++)
        {
            if (runtimeCombinedMeshes[i] != null)
            {
                Destroy(runtimeCombinedMeshes[i]);
            }
        }

        runtimeCombinedMeshes.Clear();
    }

    private static void OptimizeCamera()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }

        if (RenderSettings.fog && RenderSettings.fogMode == FogMode.Linear && RenderSettings.fogEndDistance > 0f)
        {
            cam.farClipPlane = Mathf.Min(cam.farClipPlane, RenderSettings.fogEndDistance + 10f);
        }
        else
        {
            cam.farClipPlane = Mathf.Min(cam.farClipPlane, 115f);
        }

        cam.useOcclusionCulling = false;
    }

    private static void OptimizeCanvasRaycasts(Canvas canvas)
    {
        if (canvas == null)
        {
            return;
        }

        HashSet<Graphic> interactive = new();
        Selectable[] selectables = canvas.GetComponentsInChildren<Selectable>(true);
        for (int i = 0; i < selectables.Length; i++)
        {
            if (selectables[i] != null && selectables[i].targetGraphic != null)
            {
                interactive.Add(selectables[i].targetGraphic);
            }
        }

        Graphic[] graphics = canvas.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            Graphic graphic = graphics[i];
            if (graphic == null || interactive.Contains(graphic))
            {
                continue;
            }

            string objName = graphic.gameObject.name;
            if (objName == "DialoguePanel" || objName == "ShopPanel" || objName == "Card")
            {
                continue;
            }

            graphic.raycastTarget = false;
        }
    }

    private void OptimizeAndMergeSceneGeometry(Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        Dictionary<BatchKey, List<MeshRenderer>> groups = new();
        HashSet<Material> touchedMaterials = new();

        for (int i = 0; i < roots.Length; i++)
        {
            GameObject root = roots[i];
            if (root == null || root == gameObject)
            {
                continue;
            }

            bool isFenceBranch = root.name == "PerimeterFence";
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(false);
            for (int r = 0; r < renderers.Length; r++)
            {
                MeshRenderer rend = renderers[r];
                if (rend == null || !rend.enabled)
                {
                    continue;
                }

                rend.reflectionProbeUsage = ReflectionProbeUsage.Off;

                Material sharedMat = rend.sharedMaterial;
                if (sharedMat != null && touchedMaterials.Add(sharedMat))
                {
                    sharedMat.enableInstancing = true;
                }

                if (rend.TryGetComponent(out TextMesh _))
                {
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                    continue;
                }

                string name = rend.gameObject.name;
                if (isFenceBranch || NoShadowNames.Contains(name) || name.StartsWith("Path_") || name.StartsWith("Stripe_"))
                {
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                }

                if (!IsEligibleForStaticMerge(rend))
                {
                    continue;
                }

                rend.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                BatchKey key = new BatchKey(sharedMat, rend.shadowCastingMode, rend.receiveShadows);
                if (!groups.TryGetValue(key, out List<MeshRenderer> bucket))
                {
                    bucket = new List<MeshRenderer>();
                    groups.Add(key, bucket);
                }

                bucket.Add(rend);
            }
        }

        if (groups.Count == 0)
        {
            return;
        }

        GameObject mergedRoot = new GameObject("HubMergedStaticMeshes");
        SceneManager.MoveGameObjectToScene(mergedRoot, scene);

        foreach (KeyValuePair<BatchKey, List<MeshRenderer>> pair in groups)
        {
            List<MeshRenderer> bucket = pair.Value;
            if (bucket.Count < 2)
            {
                continue;
            }

            CombineBucket(mergedRoot.transform, pair.Key, bucket);
        }
    }

    private void CombineBucket(Transform parent, BatchKey key, List<MeshRenderer> bucket)
    {
        CombineInstance[] instances = new CombineInstance[bucket.Count];
        int totalVertices = 0;
        int validCount = 0;

        for (int i = 0; i < bucket.Count; i++)
        {
            MeshRenderer rend = bucket[i];
            if (!rend.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
            {
                continue;
            }

            Mesh mesh = filter.sharedMesh;
            instances[validCount] = new CombineInstance
            {
                mesh = mesh,
                subMeshIndex = 0,
                transform = rend.transform.localToWorldMatrix
            };
            totalVertices += mesh.vertexCount;
            validCount++;
        }

        if (validCount < 2)
        {
            return;
        }

        if (validCount < instances.Length)
        {
            System.Array.Resize(ref instances, validCount);
        }

        Mesh combined = new Mesh
        {
            name = $"Merged_{(key.Material != null ? key.Material.name : "Mat")}",
            indexFormat = totalVertices > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
        };
        combined.CombineMeshes(instances, true, true, false);
        combined.RecalculateBounds();
        combined.UploadMeshData(true);
        runtimeCombinedMeshes.Add(combined);

        GameObject chunk = new GameObject(combined.name);
        chunk.transform.SetParent(parent, false);
        MeshFilter chunkFilter = chunk.AddComponent<MeshFilter>();
        chunkFilter.sharedMesh = combined;

        MeshRenderer chunkRenderer = chunk.AddComponent<MeshRenderer>();
        chunkRenderer.sharedMaterial = key.Material;
        chunkRenderer.shadowCastingMode = key.Shadows;
        chunkRenderer.receiveShadows = key.ReceiveShadows;
        chunkRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        chunkRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

        for (int i = 0; i < bucket.Count; i++)
        {
            if (bucket[i] != null)
            {
                bucket[i].enabled = false;
            }
        }
    }

    private static bool IsEligibleForStaticMerge(MeshRenderer rend)
    {
        if (rend.sharedMaterials.Length != 1 || rend.sharedMaterial == null)
        {
            return false;
        }

        if (!rend.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
        {
            return false;
        }

        Mesh mesh = filter.sharedMesh;
        if (!mesh.isReadable || mesh.subMeshCount != 1 || mesh.name.StartsWith("Merged_"))
        {
            return false;
        }

        if (rend.transform.localToWorldMatrix.determinant < 0f)
        {
            return false;
        }

        Transform cursor = rend.transform;
        while (cursor != null)
        {
            if (cursor.GetComponent<HubPlayerController>() != null
                || cursor.GetComponent<GymMasterNpc>() != null
                || cursor.GetComponent<MerchantNpc>() != null
                || cursor.GetComponent<DevCoinTree>() != null
                || cursor.GetComponent<WorldBillboard>() != null
                || cursor.GetComponent<Rigidbody>() != null
                || cursor.GetComponent<CharacterController>() != null)
            {
                return false;
            }

            cursor = cursor.parent;
        }

        return true;
    }
}
