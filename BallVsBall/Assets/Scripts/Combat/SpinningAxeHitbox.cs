using System.Collections.Generic;
using UnityEngine;

public class SpinningAxeHitbox : MonoBehaviour
{
    private BallBase owner;
    private float damage;
    private float hitCooldown;
    private readonly Dictionary<BallBase, float> lastHits = new();

    public void Configure(BallBase axeOwner, float axeDamage, float cooldown)
    {
        owner = axeOwner;
        damage = axeDamage;
        hitCooldown = cooldown;
    }

    public void ResetCooldowns()
    {
        lastHits.Clear();
    }

    private void OnTriggerEnter(Collider other)
    {
        TryHit(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryHit(other);
    }

    private void TryHit(Collider other)
    {
        if (owner == null || !owner.IsLaunched || owner.IsDefeated || owner.IsFrozen)
        {
            return;
        }

        BallBase enemy = other.GetComponent<BallBase>();
        if (enemy == null || enemy == owner || enemy.IsDefeated || enemy.TeamId == owner.TeamId)
        {
            return;
        }

        float now = Time.time;
        if (lastHits.TryGetValue(enemy, out float prev) && now - prev < hitCooldown)
        {
            return;
        }

        lastHits[enemy] = now;
        Vector3 hitPoint = other.ClosestPoint(transform.position);
        float dealt = enemy.TakeDamage(damage, hitPoint, owner, true);
        owner.NotifyExternalHit(enemy, dealt);
    }
}
