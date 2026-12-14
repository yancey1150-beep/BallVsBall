using System;
using System.Collections.Generic;
using UnityEngine;

public class FrozeBall : BallBase
{
    [SerializeField] private IceTrailPatch icePatchPrefab;
    [SerializeField] private float spawnDistance = 1.75f;
    [SerializeField] private float patchDamage = 4f;
    [SerializeField] private float freezeDuration = 3f;
    [SerializeField] private float patchLifetime = 4.5f;
    [SerializeField] private int maxActivePatches = 20;
    [SerializeField] private float patchHeight = 0.03f;
    [SerializeField] private float arenaPatchLimit = 9.0f;
    [SerializeField] private int prisonPatchCount = 5;
    [SerializeField] private float prisonRadius = 2.6f;
    [SerializeField] private float prisonRootDuration = 2f;
    [SerializeField] private float prisonTickDamage = 3f;
    [SerializeField] private float prisonTickInterval = 0.5f;
    [SerializeField] private float lanceSpeed = 24f;
    [SerializeField] private float lanceDamage = 9f;
    [SerializeField] private float lanceFreezeDuration = 2.5f;
    [SerializeField] private Color frostColor = new Color(0.32f, 0.86f, 1f, 1f);

    private static readonly Vector3 LanceScale = new Vector3(0.30f, 0.22f, 1.35f);

    protected override string DefaultSpecialName => "Ice Prison";
    protected override float DefaultSpecialCooldown => 6.5f;
    protected override float DefaultSpecialImmunityDuration => 1.1f;
    public override Color SpecialAccentColor => frostColor;
    public override string SpecialStatusNote
    {
        get
        {
            PruneInactivePatches();
            int count = spawnedPatches.Count;
            if (count != cachedNoteCount)
            {
                cachedNoteCount = count;
                cachedStatusNote = count > 0 ? $"{count} ICE" : string.Empty;
            }

            return cachedStatusNote;
        }
    }

    private readonly List<IceTrailPatch> spawnedPatches = new();
    private readonly Stack<IceTrailPatch> patchPool = new();
    private Action<IceTrailPatch> releasePatchCallback;
    private Vector3 lastSpawnPosition;
    private bool isDestroying;
    private int cachedNoteCount = -1;
    private string cachedStatusNote = string.Empty;

    protected override void Awake()
    {
        base.Awake();
        releasePatchCallback = ReleasePatch;
    }

    public override void ResetForRound(Vector3 position)
    {
        RecycleActivePatches();
        lastSpawnPosition = position;
        base.ResetForRound(position);
    }

    private void OnDestroy()
    {
        isDestroying = true;
        for (int i = 0; i < spawnedPatches.Count; i++)
        {
            if (spawnedPatches[i] != null)
            {
                Destroy(spawnedPatches[i].gameObject);
            }
        }
        spawnedPatches.Clear();

        while (patchPool.Count > 0)
        {
            IceTrailPatch pooled = patchPool.Pop();
            if (pooled != null)
            {
                Destroy(pooled.gameObject);
            }
        }
    }

    protected override bool ExecuteSpecial()
    {
        BallBase enemy = FindNearestEnemy();
        Vector3 origin = transform.position;
        Vector3 aimDir;
        Vector3 ringCenter;

        if (enemy != null)
        {
            Vector3 toEnemy = enemy.transform.position - origin;
            toEnemy.y = 0f;
            aimDir = toEnemy.sqrMagnitude > 0.0001f ? toEnemy.normalized : Vector3.forward;
            ringCenter = enemy.transform.position;
        }
        else
        {
            Vector3 vel = rb != null ? rb.linearVelocity : Vector3.forward;
            vel.y = 0f;
            aimDir = vel.sqrMagnitude > 0.0001f ? vel.normalized : Vector3.forward;
            ringCenter = origin + aimDir * 4.5f;
        }

        ShockwaveEffect.Spawn(ringCenter, prisonRadius, 0.7f, 0.28f, frostColor, 0.22f);
        if (enemy != null && !enemy.IsDefeated && !enemy.IsAbilityImmune)
        {
            enemy.ApplyRoot(prisonRootDuration, prisonTickDamage, prisonTickInterval, this);
        }

        if (icePatchPrefab != null)
        {
            int count = Mathf.Max(3, prisonPatchCount);
            float step = (Mathf.PI * 2f) / count;
            float baseAngle = Mathf.Atan2(aimDir.z, aimDir.x);
            for (int i = 0; i < count; i++)
            {
                float angle = baseAngle + step * i;
                Vector3 candidate = new Vector3(
                    Mathf.Clamp(ringCenter.x + Mathf.Cos(angle) * prisonRadius, -arenaPatchLimit, arenaPatchLimit),
                    patchHeight,
                    Mathf.Clamp(ringCenter.z + Mathf.Sin(angle) * prisonRadius, -arenaPatchLimit, arenaPatchLimit));
                SpawnPatch(candidate);
            }
        }

        Vector3 lanceOrigin = new Vector3(origin.x + aimDir.x * 0.95f, origin.y, origin.z + aimDir.z * 0.95f);
        BallProjectile.Spawn(
            this,
            TeamId,
            lanceOrigin,
            aimDir,
            LanceScale,
            Color.Lerp(frostColor, Color.white, 0.25f),
            lanceSpeed,
            lanceDamage,
            0.40f,
            lanceFreezeDuration,
            0f,
            1.4f);

        return true;
    }

    protected override void Update()
    {
        base.Update();
        if (!IsLaunched || IsDefeated || icePatchPrefab == null)
        {
            return;
        }

        Vector3 current = transform.position;
        Vector3 delta = current - lastSpawnPosition;
        delta.y = 0f;

        if (delta.sqrMagnitude >= spawnDistance * spawnDistance)
        {
            lastSpawnPosition = current;
            SpawnPatch(current);
        }
    }

    public void SpawnPatch(Vector3 worldPosition)
    {
        if (icePatchPrefab == null)
        {
            return;
        }

        PruneInactivePatches();
        while (spawnedPatches.Count >= maxActivePatches)
        {
            IceTrailPatch oldest = spawnedPatches[0];
            spawnedPatches.RemoveAt(0);
            ReleasePatch(oldest);
        }

        Vector3 pos = new Vector3(worldPosition.x, patchHeight, worldPosition.z);
        IceTrailPatch patch = AcquirePatch(pos);
        patch.Initialize(this, TeamId, patchDamage, freezeDuration, patchLifetime, releasePatchCallback);
        spawnedPatches.Add(patch);
    }

    private IceTrailPatch AcquirePatch(Vector3 position)
    {
        while (patchPool.Count > 0)
        {
            IceTrailPatch pooled = patchPool.Pop();
            if (pooled != null)
            {
                pooled.transform.SetPositionAndRotation(position, Quaternion.identity);
                pooled.gameObject.SetActive(true);
                return pooled;
            }
        }

        return Instantiate(icePatchPrefab, position, Quaternion.identity);
    }

    private void ReleasePatch(IceTrailPatch patch)
    {
        if (patch == null)
        {
            return;
        }

        spawnedPatches.Remove(patch);

        if (isDestroying)
        {
            Destroy(patch.gameObject);
            return;
        }

        if (patch.gameObject.activeSelf)
        {
            patch.gameObject.SetActive(false);
            patchPool.Push(patch);
        }
    }

    private void PruneInactivePatches()
    {
        for (int i = spawnedPatches.Count - 1; i >= 0; i--)
        {
            IceTrailPatch patch = spawnedPatches[i];
            if (patch == null || patch.IsConsumed || !patch.gameObject.activeSelf)
            {
                spawnedPatches.RemoveAt(i);
            }
        }
    }

    private void RecycleActivePatches()
    {
        for (int i = spawnedPatches.Count - 1; i >= 0; i--)
        {
            IceTrailPatch patch = spawnedPatches[i];
            spawnedPatches.RemoveAt(i);
            ReleasePatch(patch);
        }
    }
}
