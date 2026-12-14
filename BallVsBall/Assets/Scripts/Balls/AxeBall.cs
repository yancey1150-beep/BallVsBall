using UnityEngine;

public class AxeBall : BallBase
{
    [SerializeField] private Transform axePivot;
    [SerializeField] private SpinningAxeHitbox axeHitbox;
    [SerializeField] private float axeDamage = 10f;
    [SerializeField] private float baseSwingSpeed = 6f;
    [SerializeField] private float hpLostPerStep = 5f;
    [SerializeField] private float swingSpeedBonusPerStep = 0.5f;
    [SerializeField] private float bladeOrbitRadius = 1.85f;
    [SerializeField] private float axeHitCooldown = 0.35f;
    [SerializeField] private float surgeDuration = 3f;
    [SerializeField] private float surgeSpinMultiplier = 2.8f;
    [SerializeField] private float surgePivotScaleMultiplier = 1.7f;
    [SerializeField] private float surgeHitCooldown = 0.15f;
    [SerializeField] private float surgeSteerRate = 1.45f;
    [SerializeField] private float scaleBlendSpeed = 10f;
    [SerializeField] private Color titanSpinColor = new Color(0.98f, 0.54f, 0.18f, 1f);

    public float CurrentSwingSpeed
    {
        get
        {
            float missing = Mathf.Max(0f, maxHP - currentHP);
            float steps = hpLostPerStep > 0f ? Mathf.Floor(missing / hpLostPerStep) : 0f;
            float speed = baseSwingSpeed + steps * swingSpeedBonusPerStep;
            return surgeTimer > 0f ? speed * surgeSpinMultiplier : speed;
        }
    }

    protected override string DefaultSpecialName => "Titan Spin";
    protected override float DefaultSpecialCooldown => 5.5f;
    protected override float DefaultSpecialImmunityDuration => 2f;
    public override Color SpecialAccentColor => titanSpinColor;
    public override string SpecialStatusNote => surgeTimer > 0f ? "TITAN" : string.Empty;

    private Vector3 baseAxePivotScale = Vector3.one;
    private float surgeTimer;

    protected override void Awake()
    {
        base.Awake();
        if (axePivot != null)
        {
            baseAxePivotScale = axePivot.localScale;
        }

        if (axeHitbox != null)
        {
            axeHitbox.Configure(this, axeDamage, axeHitCooldown);
        }
    }

    public override void ResetForRound(Vector3 position)
    {
        surgeTimer = 0f;
        base.ResetForRound(position);
        if (axePivot != null)
        {
            axePivot.rotation = Quaternion.identity;
            axePivot.localScale = baseAxePivotScale;
        }

        if (axeHitbox != null)
        {
            axeHitbox.Configure(this, axeDamage, axeHitCooldown);
            axeHitbox.ResetCooldowns();
        }

        RefreshVisualColor();
    }

    protected override bool ExecuteSpecial()
    {
        surgeTimer = surgeDuration;
        if (axeHitbox != null)
        {
            axeHitbox.Configure(this, axeDamage, surgeHitCooldown);
            axeHitbox.ResetCooldowns();
        }

        RefreshVisualColor();
        return true;
    }

    protected override void Update()
    {
        base.Update();
        if (axePivot == null || !IsLaunched || IsDefeated)
        {
            return;
        }

        float dt = Time.deltaTime;
        if (surgeTimer > 0f)
        {
            surgeTimer = Mathf.Max(0f, surgeTimer - dt);
            SteerTowardEnemy(dt);
            if (surgeTimer <= 0f)
            {
                if (axeHitbox != null)
                {
                    axeHitbox.Configure(this, axeDamage, axeHitCooldown);
                }

                RefreshVisualColor();
            }
        }

        Vector3 targetScale = surgeTimer > 0f ? baseAxePivotScale * surgePivotScaleMultiplier : baseAxePivotScale;
        if ((axePivot.localScale - targetScale).sqrMagnitude > 0.0001f)
        {
            axePivot.localScale = Vector3.Lerp(axePivot.localScale, targetScale, 1f - Mathf.Exp(-scaleBlendSpeed * dt));
        }

        float radius = Mathf.Max(0.1f, bladeOrbitRadius);
        float degreesPerSecond = (CurrentSwingSpeed / radius) * Mathf.Rad2Deg;
        axePivot.Rotate(Vector3.up, degreesPerSecond * dt, Space.World);
    }

    private void SteerTowardEnemy(float dt)
    {
        if (rb == null)
        {
            return;
        }

        BallBase enemy = FindNearestEnemy();
        if (enemy == null)
        {
            return;
        }

        Vector3 toEnemy = enemy.transform.position - transform.position;
        toEnemy.y = 0f;
        if (toEnemy.sqrMagnitude < 0.04f)
        {
            return;
        }

        Vector3 currentDir = rb.linearVelocity;
        currentDir.y = 0f;
        Vector3 desired = toEnemy.normalized;
        Vector3 next = currentDir.sqrMagnitude > 0.01f
            ? Vector3.Slerp(currentDir.normalized, desired, surgeSteerRate * dt)
            : desired;
        SetDirection(next);
    }

    protected override Color GetActiveBaseColor()
    {
        Color baseColor = base.GetActiveBaseColor();
        return surgeTimer > 0f ? Color.Lerp(baseColor, new Color(1f, 0.72f, 0.30f, 1f), 0.55f) : baseColor;
    }
}
