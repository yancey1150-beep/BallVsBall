using UnityEngine;

public class BerserkerBall : BallBase
{
    [SerializeField] private float maxBonusDamageRatio = 0.5f;
    [SerializeField] private float enrageHealthThreshold = 0.5f;
    [SerializeField] private float enrageSpeedMultiplier = 1.25f;

    protected override float ModifyOutgoingDamage(float baseDmg)
    {
        float missingRatio = maxHP > 0f ? 1f - (currentHP / maxHP) : 0f;
        float multiplier = 1f + missingRatio * maxBonusDamageRatio;
        float modified = baseDmg * multiplier;

        if (debugCombatLogs && missingRatio > 0.001f)
        {
            Debug.Log($"[{name}] Berserker bonus x{multiplier:F2} -> {modified:F1} dmg");
        }

        return modified;
    }

    protected override float GetCurrentMoveSpeed()
    {
        bool enraged = maxHP > 0f && (currentHP / maxHP) < enrageHealthThreshold;
        return enraged ? moveSpeed * enrageSpeedMultiplier : moveSpeed;
    }
}
