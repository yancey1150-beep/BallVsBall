using UnityEngine;

public class SpikeBall : BallBase
{
    [SerializeField] private float reflectRatio = 0.25f;

    protected override void OnTakeHit(BallBase attacker, float incomingDamage)
    {
        float reflected = incomingDamage * reflectRatio;
        if (reflected <= 0f)
        {
            return;
        }

        if (debugCombatLogs)
        {
            Debug.Log($"[{name}] reflected {reflected:F1} dmg to {attacker.name}");
        }

        attacker.TakeDamage(reflected, attacker.transform.position, this, false);
    }
}
