using System.Collections.Generic;
using UnityEngine;

public class CombatFeedbackSpawner : MonoBehaviour
{
    [SerializeField] private FloatingHealthBar healthBarPrefab;
    [SerializeField] private DamagePopup damagePopupPrefab;
    [SerializeField] private ParticleSystem collisionBurstPrefab;
    [SerializeField] private float popupVerticalOffset = 0.9f;
    [SerializeField] private float popupHorizontalJitter = 0.35f;
    [SerializeField] private float burstDedupeWindow = 0.04f;

    private readonly List<FloatingHealthBar> activeHealthBars = new();
    private readonly List<BallBase> trackedBalls = new();
    private float lastBurstTime = -1f;
    private Vector3 lastBurstPosition;

    public void AttachToBall(BallBase ball)
    {
        if (ball == null)
        {
            return;
        }

        trackedBalls.Add(ball);
        ball.OnDamageTaken += HandleDamageTaken;

        if (healthBarPrefab != null)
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

    private void OnDestroy()
    {
        ClearHealthBars();
    }

    private void HandleDamageTaken(float amount, Vector3 hitPoint)
    {
        if (damagePopupPrefab != null)
        {
            Vector2 jitter = Random.insideUnitCircle * popupHorizontalJitter;
            Vector3 spawnPos = hitPoint + new Vector3(jitter.x, popupVerticalOffset, jitter.y);
            DamagePopup popup = Instantiate(damagePopupPrefab, spawnPos, Quaternion.identity);
            popup.Initialize(amount);
        }

        if (collisionBurstPrefab != null)
        {
            bool duplicateBurst = Time.time - lastBurstTime < burstDedupeWindow
                && (hitPoint - lastBurstPosition).sqrMagnitude < 0.25f;

            if (!duplicateBurst)
            {
                lastBurstTime = Time.time;
                lastBurstPosition = hitPoint;
                ParticleSystem burst = Instantiate(collisionBurstPrefab, hitPoint, Quaternion.identity);
                burst.Play();
                var main = burst.main;
                Destroy(burst.gameObject, main.duration + main.startLifetime.constantMax + 0.1f);
            }
        }
    }
}
