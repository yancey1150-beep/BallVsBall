using System.Collections.Generic;
using UnityEngine;

public class FrozeBall : BallBase
{
    [SerializeField] private IceTrailPatch icePatchPrefab;
    [SerializeField] private float spawnDistance = 1.75f;
    [SerializeField] private float patchDamage = 4f;
    [SerializeField] private float freezeDuration = 3f;
    [SerializeField] private float patchLifetime = 4.5f;
    [SerializeField] private int maxActivePatches = 18;
    [SerializeField] private float patchHeight = 0.03f;

    private readonly List<IceTrailPatch> spawnedPatches = new();
    private Vector3 lastSpawnPosition;

    public override void ResetForRound(Vector3 position)
    {
        ClearPatches();
        lastSpawnPosition = position;
        base.ResetForRound(position);
    }

    private void OnDestroy()
    {
        ClearPatches();
    }

    private void Update()
    {
        if (!IsLaunched || IsDefeated || IsFrozen || icePatchPrefab == null)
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

        PruneDestroyedPatches();
        while (spawnedPatches.Count >= maxActivePatches)
        {
            if (spawnedPatches[0] != null)
            {
                Destroy(spawnedPatches[0].gameObject);
            }
            spawnedPatches.RemoveAt(0);
        }

        Vector3 pos = new Vector3(worldPosition.x, patchHeight, worldPosition.z);
        IceTrailPatch patch = Instantiate(icePatchPrefab, pos, Quaternion.identity);
        patch.Initialize(this, TeamId, patchDamage, freezeDuration, patchLifetime);
        spawnedPatches.Add(patch);
    }

    private void PruneDestroyedPatches()
    {
        for (int i = spawnedPatches.Count - 1; i >= 0; i--)
        {
            if (spawnedPatches[i] == null)
            {
                spawnedPatches.RemoveAt(i);
            }
        }
    }

    private void ClearPatches()
    {
        for (int i = 0; i < spawnedPatches.Count; i++)
        {
            if (spawnedPatches[i] != null)
            {
                Destroy(spawnedPatches[i].gameObject);
            }
        }
        spawnedPatches.Clear();
    }
}
