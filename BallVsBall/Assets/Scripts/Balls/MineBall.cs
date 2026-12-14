using System;
using System.Collections.Generic;
using UnityEngine;

public class MineBall : BallBase
{
    [SerializeField] private HazardMine minePrefab;
    [SerializeField] private float spawnInterval = 1.2f;
    [SerializeField] private float explosionDamage = 12f;
    [SerializeField] private int maxActiveMines = 14;
    [SerializeField] private float mineFloorHeight = 0.14f;
    [SerializeField] private float remoteBlastRadius = 4.8f;
    [SerializeField] private float remoteBlastDamage = 14f;
    [SerializeField] private Color detonateColor = new Color(1f, 0.44f, 0.12f, 1f);

    public int ActiveMineCount
    {
        get
        {
            PruneInactiveMines();
            return spawnedMines.Count;
        }
    }

    protected override string DefaultSpecialName => "Detonate All";
    protected override float DefaultSpecialCooldown => 4f;
    protected override float DefaultSpecialImmunityDuration => 1f;
    public override Color SpecialAccentColor => detonateColor;
    public override string SpecialStatusNote
    {
        get
        {
            int count = ActiveMineCount;
            if (count != cachedNoteCount)
            {
                cachedNoteCount = count;
                cachedStatusNote = count > 0 ? $"{count} ARMED" : "NEED MINE";
            }

            return cachedStatusNote;
        }
    }

    private readonly List<HazardMine> spawnedMines = new();
    private readonly Stack<HazardMine> minePool = new();
    private Action<HazardMine> releaseMineCallback;
    private float spawnTimer;
    private bool isDestroying;
    private int cachedNoteCount = -1;
    private string cachedStatusNote = "NEED MINE";

    protected override void Awake()
    {
        base.Awake();
        releaseMineCallback = ReleaseMine;
    }

    public override void ResetForRound(Vector3 position)
    {
        RecycleActiveMines();
        spawnTimer = spawnInterval * 0.45f;
        base.ResetForRound(position);
    }

    private void OnDestroy()
    {
        isDestroying = true;
        for (int i = 0; i < spawnedMines.Count; i++)
        {
            if (spawnedMines[i] != null)
            {
                Destroy(spawnedMines[i].gameObject);
            }
        }
        spawnedMines.Clear();

        while (minePool.Count > 0)
        {
            HazardMine pooled = minePool.Pop();
            if (pooled != null)
            {
                Destroy(pooled.gameObject);
            }
        }
    }

    protected override bool CanUseSpecialEffect()
    {
        return ActiveMineCount > 0;
    }

    protected override bool ExecuteSpecial()
    {
        PruneInactiveMines();
        if (spawnedMines.Count == 0)
        {
            return false;
        }

        int detonatedCount = 0;
        for (int i = spawnedMines.Count - 1; i >= 0; i--)
        {
            HazardMine mine = spawnedMines[i];
            spawnedMines.RemoveAt(i);
            if (mine != null && mine.DetonateRemote(remoteBlastRadius, remoteBlastDamage, detonateColor))
            {
                detonatedCount++;
            }
        }

        return detonatedCount > 0;
    }

    protected override void Update()
    {
        base.Update();
        if (!IsLaunched || IsDefeated || minePrefab == null)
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

        PruneInactiveMines();
        while (spawnedMines.Count >= maxActiveMines)
        {
            HazardMine oldest = spawnedMines[0];
            spawnedMines.RemoveAt(0);
            ReleaseMine(oldest);
        }

        Vector3 pos = new Vector3(transform.position.x, mineFloorHeight, transform.position.z);
        HazardMine mine = AcquireMine(pos);
        mine.Initialize(this, TeamId, explosionDamage, releaseMineCallback);
        spawnedMines.Add(mine);
    }

    private HazardMine AcquireMine(Vector3 position)
    {
        while (minePool.Count > 0)
        {
            HazardMine pooled = minePool.Pop();
            if (pooled != null)
            {
                pooled.transform.SetPositionAndRotation(position, Quaternion.identity);
                pooled.gameObject.SetActive(true);
                return pooled;
            }
        }

        return Instantiate(minePrefab, position, Quaternion.identity);
    }

    private void ReleaseMine(HazardMine mine)
    {
        if (mine == null)
        {
            return;
        }

        spawnedMines.Remove(mine);

        if (isDestroying)
        {
            Destroy(mine.gameObject);
            return;
        }

        if (mine.gameObject.activeSelf)
        {
            mine.gameObject.SetActive(false);
            minePool.Push(mine);
        }
    }

    private void PruneInactiveMines()
    {
        for (int i = spawnedMines.Count - 1; i >= 0; i--)
        {
            HazardMine mine = spawnedMines[i];
            if (mine == null || mine.IsDetonated || !mine.gameObject.activeSelf)
            {
                spawnedMines.RemoveAt(i);
            }
        }
    }

    private void RecycleActiveMines()
    {
        for (int i = spawnedMines.Count - 1; i >= 0; i--)
        {
            HazardMine mine = spawnedMines[i];
            spawnedMines.RemoveAt(i);
            ReleaseMine(mine);
        }
    }
}
