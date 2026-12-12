using System.Collections.Generic;
using UnityEngine;

public class MineBall : BallBase
{
    [SerializeField] private HazardMine minePrefab;
    [SerializeField] private float spawnInterval = 3f;
    [SerializeField] private float explosionDamage = 8f;
    [SerializeField] private int maxActiveMines = 6;
    [SerializeField] private float mineFloorHeight = 0.14f;

    private readonly List<HazardMine> spawnedMines = new();
    private float spawnTimer;

    public override void ResetForRound(Vector3 position)
    {
        ClearMines();
        spawnTimer = spawnInterval;
        base.ResetForRound(position);
    }

    private void OnDestroy()
    {
        ClearMines();
    }

    private void Update()
    {
        if (!IsLaunched || IsDefeated || IsFrozen || minePrefab == null)
        {
            return;
        }

        spawnTimer -= Time.deltaTime;
        if (spawnTimer <= 0f)
        {
            spawnTimer = spawnInterval;
            DropMine();
        }
    }

    public void DropMine()
    {
        if (minePrefab == null)
        {
            return;
        }

        PruneDestroyedMines();
        while (spawnedMines.Count >= maxActiveMines)
        {
            if (spawnedMines[0] != null)
            {
                Destroy(spawnedMines[0].gameObject);
            }
            spawnedMines.RemoveAt(0);
        }

        Vector3 pos = new Vector3(transform.position.x, mineFloorHeight, transform.position.z);
        HazardMine mine = Instantiate(minePrefab, pos, Quaternion.identity);
        mine.Initialize(this, TeamId, explosionDamage);
        spawnedMines.Add(mine);
    }

    private void PruneDestroyedMines()
    {
        for (int i = spawnedMines.Count - 1; i >= 0; i--)
        {
            if (spawnedMines[i] == null)
            {
                spawnedMines.RemoveAt(i);
            }
        }
    }

    private void ClearMines()
    {
        for (int i = 0; i < spawnedMines.Count; i++)
        {
            if (spawnedMines[i] != null)
            {
                Destroy(spawnedMines[i].gameObject);
            }
        }
        spawnedMines.Clear();
    }
}
