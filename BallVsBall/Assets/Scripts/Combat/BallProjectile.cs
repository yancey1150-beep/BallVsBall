using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class BallProjectile : MonoBehaviour
{
    private const int MaxPoolSize = 48;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly Stack<BallProjectile> Pool = new();

    private static Mesh cachedCubeMesh;
    private static Material sharedMaterial;

    public static Mesh SharedCubeMesh => GetCubeMesh();

    private MeshRenderer meshRenderer;
    private MaterialPropertyBlock propertyBlock;
    private BallBase owner;
    private int ownerTeamId;
    private Vector3 direction;
    private float speed;
    private float damage;
    private float hitRadius;
    private float freezeDuration;
    private float knockbackSign;
    private float arenaHalfExtent;
    private float remainingLifetime;
    private bool active;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Pool.Clear();
        cachedCubeMesh = null;
        sharedMaterial = null;
    }

    public static void Spawn(
        BallBase projectileOwner,
        int teamId,
        Vector3 origin,
        Vector3 horizontalDirection,
        Vector3 visualScale,
        Color color,
        float moveSpeed,
        float hitDamage,
        float radius = 0.34f,
        float freezeSeconds = 0f,
        float pushSign = 0f,
        float lifetime = 1.6f,
        float halfExtent = 9.8f)
    {
        BallProjectile projectile = null;
        while (Pool.Count > 0)
        {
            BallProjectile candidate = Pool.Pop();
            if (candidate != null)
            {
                projectile = candidate;
                break;
            }
        }

        if (projectile == null)
        {
            GameObject obj = new GameObject("BallProjectile");
            projectile = obj.AddComponent<BallProjectile>();
            projectile.BuildVisual();
        }
        else
        {
            projectile.gameObject.SetActive(true);
        }

        Vector3 dir = new Vector3(horizontalDirection.x, 0f, horizontalDirection.z);
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;

        projectile.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(dir, Vector3.up));
        projectile.transform.localScale = visualScale;
        projectile.owner = projectileOwner;
        projectile.ownerTeamId = teamId;
        projectile.direction = dir;
        projectile.speed = moveSpeed;
        projectile.damage = hitDamage;
        projectile.hitRadius = radius;
        projectile.freezeDuration = freezeSeconds;
        projectile.knockbackSign = pushSign;
        projectile.arenaHalfExtent = halfExtent;
        projectile.remainingLifetime = lifetime;
        projectile.active = true;
        projectile.ApplyColor(color);
    }

    private void BuildVisual()
    {
        MeshFilter filter = gameObject.AddComponent<MeshFilter>();
        filter.sharedMesh = GetCubeMesh();

        meshRenderer = gameObject.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = GetSharedMaterial();
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        propertyBlock = new MaterialPropertyBlock();
    }

    private void Update()
    {
        if (!active)
        {
            return;
        }

        float dt = Time.deltaTime;
        remainingLifetime -= dt;
        if (remainingLifetime <= 0f)
        {
            Release();
            return;
        }

        Vector3 start = transform.position;
        Vector3 step = direction * (speed * dt);
        Vector3 end = start + step;

        if (CheckBallHit(start, end))
        {
            Release();
            return;
        }

        if (Mathf.Abs(end.x) > arenaHalfExtent || Mathf.Abs(end.z) > arenaHalfExtent)
        {
            Release();
            return;
        }

        transform.position = end;
    }

    private bool CheckBallHit(Vector3 segStart, Vector3 segEnd)
    {
        Vector3 seg = segEnd - segStart;
        seg.y = 0f;
        float segSqrLen = seg.sqrMagnitude;
        IReadOnlyList<BallBase> balls = BallBase.ActiveBalls;

        for (int i = balls.Count - 1; i >= 0; i--)
        {
            if (i >= balls.Count)
            {
                continue;
            }

            BallBase target = balls[i];
            if (target == null || target == owner || target.IsDefeated || target.TeamId == ownerTeamId || !target.gameObject.activeInHierarchy)
            {
                continue;
            }

            Vector3 targetPos = target.transform.position;
            Vector3 toTarget = targetPos - segStart;
            toTarget.y = 0f;
            float t = segSqrLen > 0.00001f ? Mathf.Clamp01(Vector3.Dot(toTarget, seg) / segSqrLen) : 0f;
            Vector3 closest = segStart + seg * t;
            float dx = targetPos.x - closest.x;
            float dz = targetPos.z - closest.z;
            float reach = hitRadius + BallBase.GetHorizontalRadius(target);
            if (dx * dx + dz * dz > reach * reach)
            {
                continue;
            }

            if (Mathf.Abs(knockbackSign) > 0.01f)
            {
                target.ApplyExternalDirection(direction * Mathf.Sign(knockbackSign));
            }

            if (freezeDuration > 0f)
            {
                target.ApplyFreeze(freezeDuration);
            }

            Vector3 hitPoint = new Vector3(closest.x, targetPos.y + 0.15f, closest.z);
            float dealt = target.TakeDamage(damage, hitPoint, owner, true);
            if (owner != null && !owner.IsDefeated && dealt > 0f)
            {
                owner.NotifyExternalHit(target, dealt);
            }

            return true;
        }

        return false;
    }

    private void ApplyColor(Color color)
    {
        if (meshRenderer == null)
        {
            return;
        }

        Material mat = GetSharedMaterial();
        if (meshRenderer.sharedMaterial != mat)
        {
            meshRenderer.sharedMaterial = mat;
        }

        propertyBlock ??= new MaterialPropertyBlock();
        propertyBlock.SetColor(BaseColorId, color);
        propertyBlock.SetColor(ColorId, color);
        meshRenderer.SetPropertyBlock(propertyBlock);
    }

    private void Release()
    {
        if (!active)
        {
            return;
        }

        active = false;
        owner = null;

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

    private static Mesh GetCubeMesh()
    {
        if (cachedCubeMesh != null)
        {
            return cachedCubeMesh;
        }

        GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        temp.SetActive(false);
        cachedCubeMesh = temp.GetComponent<MeshFilter>().sharedMesh;
        Destroy(temp);
        return cachedCubeMesh;
    }

    private static Material GetSharedMaterial()
    {
        if (sharedMaterial != null)
        {
            return sharedMaterial;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Sprites/Default")
            ?? Shader.Find("Unlit/Color");
        sharedMaterial = new Material(shader);
        sharedMaterial.enableInstancing = true;
        return sharedMaterial;
    }
}
