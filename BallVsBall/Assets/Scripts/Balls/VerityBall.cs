using UnityEngine;
using UnityEngine.Rendering;

public class VerityBall : BallBase
{
    [SerializeField] private float transformChance = 0.3f;
    [SerializeField] private int maxTransforms = 2;
    [SerializeField] private float scaleIncreasePerTransform = 0.15f;
    [SerializeField] private float bonusDamagePerTransform = 20f;
    [SerializeField] private float bonusSpeedPerTransform = 1f;
    [SerializeField] private float arenaHalfExtent = 10f;
    [SerializeField] private float blinkDistance = 6f;
    [SerializeField] private float flankClearance = 2.8f;
    [SerializeField] private float phaseSpeedDuration = 1.4f;
    [SerializeField] private float phaseSpeedMultiplier = 1.4f;
    [SerializeField] private float overdriveDuration = 3.2f;
    [SerializeField] private float overdriveBonusDamage = 12f;
    [SerializeField] private Color stageOneColor = new Color(0.28f, 0.92f, 0.42f, 1f);
    [SerializeField] private Color stageTwoColor = new Color(0.95f, 0.32f, 0.78f, 1f);
    [SerializeField] private Color overdriveColor = new Color(0.42f, 1f, 0.92f, 1f);

    public int TransformCount => transformCount;

    protected override string DefaultSpecialName => "Phase Shift";
    protected override float DefaultSpecialCooldown => 6f;
    protected override float DefaultSpecialImmunityDuration => phaseSpeedDuration;
    public override Color SpecialAccentColor => overdriveTimer > 0f ? overdriveColor : (transformCount >= 1 ? stageTwoColor : stageOneColor);
    public override string SpecialStatusNote
    {
        get
        {
            if (overdriveTimer > 0f)
            {
                return "OVERDRIVE";
            }

            return transformCount >= maxTransforms ? "MAXED" : string.Empty;
        }
    }

    private Vector3 initialScale;
    private int transformCount;
    private float phaseSpeedTimer;
    private float overdriveTimer;
    private float blinkLineTimer;
    private LineRenderer blinkLine;

    protected override void Awake()
    {
        initialScale = transform.localScale;
        base.Awake();
    }

    protected override void OnDisable()
    {
        if (blinkLine != null)
        {
            blinkLine.enabled = false;
        }

        blinkLineTimer = 0f;
        base.OnDisable();
    }

    public override void ResetForRound(Vector3 position)
    {
        transformCount = 0;
        phaseSpeedTimer = 0f;
        overdriveTimer = 0f;
        blinkLineTimer = 0f;
        if (blinkLine != null)
        {
            blinkLine.enabled = false;
        }

        transform.localScale = initialScale;
        position.y = initialScale.y * 0.5f;
        base.ResetForRound(position);
        RefreshVisualColor();
    }

    protected override void Update()
    {
        base.Update();
        float dt = Time.deltaTime;
        bool colorDirty = false;

        if (phaseSpeedTimer > 0f && IsLaunched && !IsDefeated)
        {
            phaseSpeedTimer = Mathf.Max(0f, phaseSpeedTimer - dt);
        }

        if (overdriveTimer > 0f && IsLaunched && !IsDefeated)
        {
            overdriveTimer = Mathf.Max(0f, overdriveTimer - dt);
            if (overdriveTimer <= 0f)
            {
                colorDirty = true;
            }
        }

        if (blinkLineTimer > 0f && blinkLine != null)
        {
            blinkLineTimer = Mathf.Max(0f, blinkLineTimer - dt);
            float alpha = blinkLineTimer / 0.28f;
            Color c = SpecialAccentColor;
            blinkLine.startColor = new Color(c.r, c.g, c.b, alpha * 0.25f);
            blinkLine.endColor = new Color(1f, 1f, 1f, alpha * 0.95f);
            blinkLine.startWidth = 0.20f * alpha;
            blinkLine.endWidth = 0.58f * alpha;
            if (blinkLineTimer <= 0f)
            {
                blinkLine.enabled = false;
            }
        }

        if (colorDirty)
        {
            RefreshVisualColor();
        }
    }

    protected override bool ExecuteSpecial()
    {
        Vector3 startPos = transform.position;
        bool evolved = transformCount < maxTransforms;
        if (evolved)
        {
            ApplyTransform();
        }
        else
        {
            overdriveTimer = overdriveDuration;
        }

        BallBase enemy = FindNearestEnemy();
        Vector3 destination;
        Vector3 launchDir;
        float radius = transform.localScale.x * 0.5f;
        float limit = Mathf.Max(0.5f, arenaHalfExtent - radius);

        if (enemy != null)
        {
            Vector3 toEnemy = enemy.transform.position - startPos;
            toEnemy.y = 0f;
            Vector3 axis = toEnemy.sqrMagnitude > 0.0001f ? toEnemy.normalized : Vector3.forward;
            float clearance = flankClearance + radius + GetHorizontalRadius(enemy);
            Vector3 behindEnemy = enemy.transform.position + axis * clearance;
            destination = ClampToArena(behindEnemy, limit, transform.localScale.y * 0.5f);

            if ((destination - enemy.transform.position).sqrMagnitude < (radius + GetHorizontalRadius(enemy) + 0.35f) * (radius + GetHorizontalRadius(enemy) + 0.35f))
            {
                Vector3 side = Vector3.Cross(Vector3.up, axis);
                Vector3 sideA = ClampToArena(enemy.transform.position + side * clearance, limit, transform.localScale.y * 0.5f);
                Vector3 sideB = ClampToArena(enemy.transform.position - side * clearance, limit, transform.localScale.y * 0.5f);
                destination = (sideA - enemy.transform.position).sqrMagnitude >= (sideB - enemy.transform.position).sqrMagnitude ? sideA : sideB;
            }

            Vector3 backToEnemy = enemy.transform.position - destination;
            backToEnemy.y = 0f;
            launchDir = backToEnemy.sqrMagnitude > 0.0001f ? backToEnemy.normalized : -axis;
        }
        else
        {
            Vector3 vel = rb != null ? rb.linearVelocity : Vector3.forward;
            vel.y = 0f;
            launchDir = vel.sqrMagnitude > 0.0001f ? vel.normalized : Vector3.forward;
            destination = ClampToArena(startPos + launchDir * blinkDistance, limit, transform.localScale.y * 0.5f);
        }

        transform.position = destination;
        if (rb != null)
        {
            rb.position = destination;
        }

        phaseSpeedTimer = phaseSpeedDuration;
        SetDirection(launchDir);
        ShowBlinkStreak(startPos, destination);
        RefreshVisualColor();
        return true;
    }

    protected override float ModifyOutgoingDamage(float baseDmg)
    {
        float bonus = transformCount * bonusDamagePerTransform + (overdriveTimer > 0f ? overdriveBonusDamage : 0f);
        return baseDmg + bonus;
    }

    protected override float GetCurrentMoveSpeed()
    {
        float speed = moveSpeed + transformCount * bonusSpeedPerTransform;
        if (phaseSpeedTimer > 0f || overdriveTimer > 0f)
        {
            speed *= phaseSpeedMultiplier;
        }

        return speed;
    }

    protected override Color GetActiveBaseColor()
    {
        if (overdriveTimer > 0f)
        {
            return overdriveColor;
        }

        if (transformCount >= 2)
        {
            return stageTwoColor;
        }

        if (transformCount == 1)
        {
            return stageOneColor;
        }

        return base.GetActiveBaseColor();
    }

    protected override void OnTakeHit(BallBase attacker, float incomingDamage)
    {
        if (transformCount >= maxTransforms || currentHP <= 0f)
        {
            return;
        }

        if (Random.value <= transformChance)
        {
            ApplyTransform();
        }
    }

    public void ApplyTransform()
    {
        if (transformCount >= maxTransforms)
        {
            return;
        }

        transformCount++;
        float factor = 1f + transformCount * scaleIncreasePerTransform;
        Vector3 nextScale = initialScale * factor;
        transform.localScale = nextScale;

        float radius = nextScale.x * 0.5f;
        float limit = Mathf.Max(0f, arenaHalfExtent - radius);
        transform.position = ClampToArena(transform.position, limit, nextScale.y * 0.5f);

        RefreshVisualColor();

        if (debugCombatLogs)
        {
            Debug.Log($"[{name}] transformed ({transformCount}/{maxTransforms}) -> dmg {ModifyOutgoingDamage(baseDamage):F0}, spd {GetCurrentMoveSpeed():F1}");
        }
    }

    private void ShowBlinkStreak(Vector3 from, Vector3 to)
    {
        if (blinkLine == null)
        {
            GameObject obj = new GameObject("PhaseShiftStreak");
            obj.transform.SetParent(transform, false);
            blinkLine = obj.AddComponent<LineRenderer>();
            blinkLine.useWorldSpace = true;
            blinkLine.positionCount = 2;
            blinkLine.shadowCastingMode = ShadowCastingMode.Off;
            blinkLine.receiveShadows = false;
            blinkLine.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        blinkLine.sharedMaterial = ShockwaveEffect.SharedRingMaterial;
        blinkLine.SetPosition(0, from);
        blinkLine.SetPosition(1, to);
        Color c = SpecialAccentColor;
        blinkLine.startColor = new Color(c.r, c.g, c.b, 0.25f);
        blinkLine.endColor = Color.white;
        blinkLine.startWidth = 0.20f;
        blinkLine.endWidth = 0.58f;
        blinkLine.enabled = true;
        blinkLineTimer = 0.28f;
    }

    private static Vector3 ClampToArena(Vector3 pos, float limit, float y)
    {
        return new Vector3(
            Mathf.Clamp(pos.x, -limit, limit),
            y,
            Mathf.Clamp(pos.z, -limit, limit));
    }
}
