using UnityEngine;

public class SpikeBall : BallBase
{
    [SerializeField] private float reflectRatio = 0.25f;
    [SerializeField] private float fortifiedReflectRatio = 0.75f;
    [SerializeField] private float fortifyDuration = 2.2f;
    [SerializeField] private int quillCount = 8;
    [SerializeField] private float quillSpeed = 22f;
    [SerializeField] private float quillDamage = 6f;
    [SerializeField] private float quillSpawnOffset = 0.85f;
    [SerializeField] private float quillLifetime = 1.4f;
    [SerializeField] private Color quillColor = new Color(1f, 0.74f, 0.18f, 1f);

    private static readonly Vector3 QuillScale = new Vector3(0.20f, 0.16f, 0.78f);

    protected override string DefaultSpecialName => "Quill Volley";
    protected override float DefaultSpecialCooldown => 5f;
    protected override float DefaultSpecialImmunityDuration => 0.85f;
    public override Color SpecialAccentColor => quillColor;

    private float fortifyTimer;

    public override void ResetForRound(Vector3 position)
    {
        fortifyTimer = 0f;
        base.ResetForRound(position);
        RefreshVisualColor();
    }

    protected override void Update()
    {
        base.Update();
        if (fortifyTimer > 0f && IsLaunched && !IsDefeated)
        {
            fortifyTimer -= Time.deltaTime;
            if (fortifyTimer <= 0f)
            {
                RefreshVisualColor();
            }
        }
    }

    protected override bool ExecuteSpecial()
    {
        fortifyTimer = fortifyDuration;
        Vector3 baseDir = Vector3.forward;
        BallBase enemy = FindNearestEnemy();
        if (enemy != null)
        {
            Vector3 toEnemy = enemy.transform.position - transform.position;
            toEnemy.y = 0f;
            if (toEnemy.sqrMagnitude > 0.0001f)
            {
                baseDir = toEnemy.normalized;
            }
        }

        int count = Mathf.Max(3, quillCount);
        float stepDeg = 360f / count;
        Vector3 center = transform.position;

        for (int i = 0; i < count; i++)
        {
            Vector3 dir = Quaternion.AngleAxis(i * stepDeg, Vector3.up) * baseDir;
            Vector3 origin = new Vector3(center.x + dir.x * quillSpawnOffset, center.y, center.z + dir.z * quillSpawnOffset);
            BallProjectile.Spawn(
                this,
                TeamId,
                origin,
                dir,
                QuillScale,
                quillColor,
                quillSpeed,
                quillDamage,
                0.30f,
                0f,
                0f,
                quillLifetime);
        }

        RefreshVisualColor();
        return true;
    }

    protected override void OnTakeHit(BallBase attacker, float incomingDamage)
    {
        float ratio = fortifyTimer > 0f ? fortifiedReflectRatio : reflectRatio;
        float reflected = incomingDamage * ratio;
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

    protected override Color GetActiveBaseColor()
    {
        Color baseColor = base.GetActiveBaseColor();
        return fortifyTimer > 0f ? Color.Lerp(baseColor, new Color(1f, 0.90f, 0.36f, 1f), 0.6f) : baseColor;
    }
}
