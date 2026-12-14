using System;
using System.Collections.Generic;
using UnityEngine;

public class CombatFeedbackSpawner : MonoBehaviour
{
    private struct ActiveBurst
    {
        public ParticleSystem System;
        public float ReleaseTime;
    }

    [SerializeField] private FloatingHealthBar healthBarPrefab;
    [SerializeField] private bool spawnFloatingHealthBars;
    [SerializeField] private DamagePopup damagePopupPrefab;
    [SerializeField] private ParticleSystem collisionBurstPrefab;
    [SerializeField] private float popupVerticalOffset = 0.9f;
    [SerializeField] private float popupHorizontalJitter = 0.35f;
    [SerializeField] private float burstDedupeWindow = 0.04f;

    private readonly List<FloatingHealthBar> activeHealthBars = new();
    private readonly List<BallBase> trackedBalls = new();
    private readonly Stack<DamagePopup> popupPool = new();
    private readonly List<DamagePopup> activePopups = new();
    private readonly Stack<ParticleSystem> burstPool = new();
    private readonly List<ActiveBurst> activeBursts = new();
    private Action<DamagePopup> releasePopupCallback;
    private float lastBurstTime = -1f;
    private Vector3 lastBurstPosition;
    private bool isDestroying;

    private void Awake()
    {
        releasePopupCallback = ReleasePopup;
    }

    public void AttachToBall(BallBase ball)
    {
        if (ball == null)
        {
            return;
        }

        trackedBalls.Add(ball);
        ball.OnDamageTaken += HandleDamageTaken;

        if (spawnFloatingHealthBars && healthBarPrefab != null)
        {
            FloatingHealthBar bar = Instantiate(healthBarPrefab);
            bar.name = $"{ball.name}_HealthBar";
            bar.Bind(ball);
            activeHealthBars.Add(bar);
        }
    }

    public void ClearHealthBars()
    {
        for (int i = 0; i < trackedBalls.Count; i++)
        {
            if (trackedBalls[i] != null)
            {
                trackedBalls[i].OnDamageTaken -= HandleDamageTaken;
            }
        }
        trackedBalls.Clear();

        for (int i = 0; i < activeHealthBars.Count; i++)
        {
            if (activeHealthBars[i] != null)
            {
                Destroy(activeHealthBars[i].gameObject);
            }
        }
        activeHealthBars.Clear();
    }

    private void Update()
    {
        if (activeBursts.Count == 0)
        {
            return;
        }

        float now = Time.time;
        for (int i = activeBursts.Count - 1; i >= 0; i--)
        {
            ActiveBurst entry = activeBursts[i];
            if (entry.System == null)
            {
                activeBursts.RemoveAt(i);
                continue;
            }

            if (now >= entry.ReleaseTime)
            {
                activeBursts.RemoveAt(i);
                entry.System.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                entry.System.gameObject.SetActive(false);
                burstPool.Push(entry.System);
            }
        }
    }

    private void OnDestroy()
    {
        isDestroying = true;
        ClearHealthBars();

        for (int i = 0; i < activePopups.Count; i++)
        {
            if (activePopups[i] != null)
            {
                Destroy(activePopups[i].gameObject);
            }
        }
        activePopups.Clear();

        while (popupPool.Count > 0)
        {
            DamagePopup popup = popupPool.Pop();
            if (popup != null)
            {
                Destroy(popup.gameObject);
            }
        }

        for (int i = 0; i < activeBursts.Count; i++)
        {
            if (activeBursts[i].System != null)
            {
                Destroy(activeBursts[i].System.gameObject);
            }
        }
        activeBursts.Clear();

        while (burstPool.Count > 0)
        {
            ParticleSystem burst = burstPool.Pop();
            if (burst != null)
            {
                Destroy(burst.gameObject);
            }
        }
    }

    private void HandleDamageTaken(float amount, Vector3 hitPoint)
    {
        if (damagePopupPrefab != null)
        {
            Vector2 jitter = UnityEngine.Random.insideUnitCircle * popupHorizontalJitter;
            Vector3 spawnPos = hitPoint + new Vector3(jitter.x, popupVerticalOffset, jitter.y);
            DamagePopup popup = AcquirePopup(spawnPos);
            activePopups.Add(popup);
            popup.Initialize(amount, releasePopupCallback);
        }

        if (collisionBurstPrefab != null)
        {
            bool duplicateBurst = Time.time - lastBurstTime < burstDedupeWindow
                && (hitPoint - lastBurstPosition).sqrMagnitude < 0.25f;

            if (!duplicateBurst)
            {
                lastBurstTime = Time.time;
                lastBurstPosition = hitPoint;
                ParticleSystem burst = AcquireBurst(hitPoint);
                burst.Clear(true);
                burst.Play(true);
                var main = burst.main;
                activeBursts.Add(new ActiveBurst
                {
                    System = burst,
                    ReleaseTime = Time.time + main.duration + main.startLifetime.constantMax + 0.1f
                });
            }
        }
    }

    private DamagePopup AcquirePopup(Vector3 position)
    {
        while (popupPool.Count > 0)
        {
            DamagePopup pooled = popupPool.Pop();
            if (pooled != null)
            {
                pooled.transform.SetPositionAndRotation(position, Quaternion.identity);
                pooled.gameObject.SetActive(true);
                return pooled;
            }
        }

        return Instantiate(damagePopupPrefab, position, Quaternion.identity);
    }

    private void ReleasePopup(DamagePopup popup)
    {
        if (popup == null)
        {
            return;
        }

        activePopups.Remove(popup);

        if (isDestroying)
        {
            Destroy(popup.gameObject);
            return;
        }

        if (popup.gameObject.activeSelf)
        {
            popup.gameObject.SetActive(false);
            popupPool.Push(popup);
        }
    }

    private ParticleSystem AcquireBurst(Vector3 position)
    {
        while (burstPool.Count > 0)
        {
            ParticleSystem pooled = burstPool.Pop();
            if (pooled != null)
            {
                pooled.transform.SetPositionAndRotation(position, Quaternion.identity);
                pooled.gameObject.SetActive(true);
                return pooled;
            }
        }

        return Instantiate(collisionBurstPrefab, position, Quaternion.identity);
    }
}
