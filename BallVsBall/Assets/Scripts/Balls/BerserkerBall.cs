using UnityEngine;

public class BerserkerBall : BallBase
{
    [SerializeField] private float maxBonusDamageRatio = 0.5f;
    [SerializeField] private float enrageHealthThreshold = 0.5f;
    [SerializeField] private float enrageSpeedMultiplier = 1.25f;
    [SerializeField] private float rageBlastRadius = 5.5f;
    [SerializeField] private float rageBlastBaseDamage = 14f;
    [SerializeField] private float frenzyDuration = 2f;
    [SerializeField] private float frenzySpeedMultiplier = 1.4f;
    [SerializeField] private Color rageBlastColor = new Color(1f, 0.26f, 0.16f, 1f);

    protected override string DefaultSpecialName => "Rage Blast";
    protected override float DefaultSpecialCooldown => 6f;
    protected override float DefaultSpecialImmunityDuration => 1.2f;
    public override Color SpecialAccentColor => rageBlastColor;

    private float frenzyTimer;

    public override void ResetForRound(Vector3 position)
    {
        frenzyTimer = 0f;
        base.ResetForRound(position);
        RefreshVisualColor();
    }

    protected override void Update()
    {
        base.Update();
        if (frenzyTimer > 0f && IsLaunched && !IsDefeated)
        {
            frenzyTimer -= Time.deltaTime;
            if (frenzyTimer <= 0f)
            {
                RefreshVisualColor();
            }
        }
    }

    protected override bool ExecuteSpecial()
    {
        frenzyTimer = frenzyDuration;
        float damage = ModifyOutgoingDamage(rageBlastBaseDamage);
        DealRadialBlast(transform.position, rageBlastRadius, damage, rageBlastColor, 1f, 0f, true, false, out _);
        RefreshVisualColor();
        return true;
    }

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
        float speed = enraged ? moveSpeed * enrageSpeedMultiplier : moveSpeed;
        return frenzyTimer > 0f ? speed * frenzySpeedMultiplier : speed;
    }

    protected override Color GetActiveBaseColor()
    {
        Color baseColor = base.GetActiveBaseColor();
        return frenzyTimer > 0f ? Color.Lerp(baseColor, new Color(1f, 0.52f, 0.16f, 1f), 0.55f) : baseColor;
    }
}
