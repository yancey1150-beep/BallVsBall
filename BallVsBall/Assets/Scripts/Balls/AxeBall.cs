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

    public float CurrentSwingSpeed
    {
        get
        {
            float missing = Mathf.Max(0f, maxHP - currentHP);
            float steps = hpLostPerStep > 0f ? Mathf.Floor(missing / hpLostPerStep) : 0f;
            return baseSwingSpeed + steps * swingSpeedBonusPerStep;
        }
    }

    protected override void Awake()
    {
        base.Awake();
        if (axeHitbox != null)
        {
            axeHitbox.Configure(this, axeDamage, axeHitCooldown);
        }
    }

    public override void ResetForRound(Vector3 position)
    {
        base.ResetForRound(position);
        if (axePivot != null)
        {
            axePivot.rotation = Quaternion.identity;
        }

        if (axeHitbox != null)
        {
            axeHitbox.Configure(this, axeDamage, axeHitCooldown);
            axeHitbox.ResetCooldowns();
        }
    }

    private void Update()
    {
        if (axePivot == null || !IsLaunched || IsDefeated || IsFrozen)
        {
            return;
        }

        float radius = Mathf.Max(0.1f, bladeOrbitRadius);
        float degreesPerSecond = (CurrentSwingSpeed / radius) * Mathf.Rad2Deg;
        axePivot.Rotate(Vector3.up, degreesPerSecond * Time.deltaTime, Space.World);
    }
}
