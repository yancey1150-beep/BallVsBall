using UnityEngine;
using UnityEngine.Rendering;

public class VampireBall : BallBase
{
    private const int BeamSegments = 12;

    [SerializeField] private float lifestealRatio = 0.3f;
    [SerializeField] private float tetherCastRange = 10.5f;
    [SerializeField] private float tetherBreakRange = 13.5f;
    [SerializeField] private float tetherDuration = 2.8f;
    [SerializeField] private float drainDamagePerSecond = 8f;
    [SerializeField] private float drainTickInterval = 0.35f;
    [SerializeField] private float tetherHealRatio = 1.25f;
    [SerializeField] private float pullSteerRate = 3.2f;
    [SerializeField] private Color tetherColor = new Color(0.88f, 0.16f, 0.56f, 1f);
    [SerializeField] private Color tetherCoreColor = new Color(1f, 0.55f, 0.78f, 1f);

    private LineRenderer beamRenderer;
    private readonly Vector3[] beamPoints = new Vector3[BeamSegments];
    private BallBase tetheredTarget;
    private Rigidbody tetheredRb;
    private float tetherTimer;
    private float tickTimer;

    protected override string DefaultSpecialName => "Blood Tether";
    protected override float DefaultSpecialCooldown => 7f;
    protected override float DefaultSpecialImmunityDuration => tetherDuration;
    public override Color SpecialAccentColor => tetherColor;
    public override string SpecialStatusNote
    {
        get
        {
            if (tetherTimer > 0f && tetheredTarget != null)
            {
                return "DRAINING";
            }

            if (SpecialCooldownRemaining > 0.01f)
            {
                return string.Empty;
            }

            return FindTetherTarget() != null ? string.Empty : "TOO FAR";
        }
    }

    public override void ResetForRound(Vector3 position)
    {
        EndTether();
        base.ResetForRound(position);
    }

    protected override void OnDisable()
    {
        EndTether();
        base.OnDisable();
    }

    protected override bool CanUseSpecialEffect()
    {
        return tetherTimer <= 0f && FindTetherTarget() != null;
    }

    protected override bool ExecuteSpecial()
    {
        BallBase target = FindTetherTarget();
        if (target == null)
        {
            return false;
        }

        tetheredTarget = target;
        tetheredRb = target.GetComponent<Rigidbody>();
        tetherTimer = tetherDuration;
        tickTimer = 0f;
        EnsureBeamRenderer();
        beamRenderer.enabled = true;
        UpdateBeamVisual();
        RefreshVisualColor();
        return true;
    }

    protected override void Update()
    {
        base.Update();
        if (tetherTimer <= 0f)
        {
            return;
        }

        if (!IsLaunched || IsDefeated || tetheredTarget == null || tetheredTarget.IsDefeated || !tetheredTarget.gameObject.activeInHierarchy)
        {
            EndTether();
            return;
        }

        Vector3 toSelf = transform.position - tetheredTarget.transform.position;
        toSelf.y = 0f;
        if (toSelf.sqrMagnitude > tetherBreakRange * tetherBreakRange)
        {
            EndTether();
            return;
        }

        float dt = Time.deltaTime;
        tetherTimer -= dt;
        if (tetherTimer <= 0f)
        {
            EndTether();
            return;
        }

        if (!tetheredTarget.IsAbilityImmune && toSelf.sqrMagnitude > 0.25f)
        {
            if (tetheredRb != null)
            {
                Vector3 currentDir = tetheredRb.linearVelocity;
                currentDir.y = 0f;
                Vector3 pullDir = toSelf.normalized;
                Vector3 blended = currentDir.sqrMagnitude > 0.01f
                    ? Vector3.Slerp(currentDir.normalized, pullDir, pullSteerRate * dt)
                    : pullDir;
                tetheredTarget.ApplyExternalDirection(blended);
            }
        }

        tickTimer -= dt;
        if (tickTimer <= 0f)
        {
            tickTimer += drainTickInterval;
            float tickDamage = drainDamagePerSecond * drainTickInterval;
            float dealt = tetheredTarget.TakeDamage(tickDamage, tetheredTarget.transform.position + Vector3.up * 0.2f, this, false);
            if (dealt > 0f && !IsDefeated)
            {
                Heal(dealt * tetherHealRatio);
            }
        }

        UpdateBeamVisual();
    }

    protected override void OnHitEnemy(BallBase enemy, float damageDealt)
    {
        Heal(damageDealt * lifestealRatio);
    }

    protected override Color GetActiveBaseColor()
    {
        Color baseColor = base.GetActiveBaseColor();
        return tetherTimer > 0f ? Color.Lerp(baseColor, tetherColor, 0.5f) : baseColor;
    }

    private BallBase FindTetherTarget()
    {
        BallBase nearest = FindNearestEnemy();
        if (nearest == null)
        {
            return null;
        }

        Vector3 delta = nearest.transform.position - transform.position;
        delta.y = 0f;
        return delta.sqrMagnitude <= tetherCastRange * tetherCastRange ? nearest : null;
    }

    private void EndTether()
    {
        bool wasActive = tetherTimer > 0f || tetheredTarget != null;
        tetherTimer = 0f;
        tickTimer = 0f;
        tetheredTarget = null;
        tetheredRb = null;
        if (beamRenderer != null)
        {
            beamRenderer.enabled = false;
        }

        if (wasActive)
        {
            ClearAbilityImmunity();
            RefreshVisualColor();
        }
    }

    private void EnsureBeamRenderer()
    {
        if (beamRenderer != null)
        {
            beamRenderer.sharedMaterial = ShockwaveEffect.SharedRingMaterial;
            return;
        }

        GameObject beamObj = new GameObject("BloodTetherBeam");
        beamObj.transform.SetParent(transform, false);
        beamRenderer = beamObj.AddComponent<LineRenderer>();
        beamRenderer.useWorldSpace = true;
        beamRenderer.positionCount = BeamSegments;
        beamRenderer.shadowCastingMode = ShadowCastingMode.Off;
        beamRenderer.receiveShadows = false;
        beamRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        beamRenderer.startWidth = 0.22f;
        beamRenderer.endWidth = 0.14f;
        beamRenderer.startColor = tetherColor;
        beamRenderer.endColor = tetherCoreColor;
        beamRenderer.sharedMaterial = ShockwaveEffect.SharedRingMaterial;
        beamRenderer.enabled = false;
    }

    private void UpdateBeamVisual()
    {
        if (beamRenderer == null || tetheredTarget == null)
        {
            return;
        }

        Vector3 start = transform.position + Vector3.up * 0.12f;
        Vector3 end = tetheredTarget.transform.position + Vector3.up * 0.12f;
        Vector3 delta = end - start;
        Vector3 side = Vector3.Cross(Vector3.up, delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector3.forward);
        float time = Time.time * 16f;
        float pulse = 0.18f + 0.06f * Mathf.Sin(time * 0.7f);
        beamRenderer.startWidth = pulse;
        beamRenderer.endWidth = pulse * 0.65f;

        for (int i = 0; i < BeamSegments; i++)
        {
            float t = i / (float)(BeamSegments - 1);
            float envelope = Mathf.Sin(t * Mathf.PI);
            float wave = Mathf.Sin(t * 12f - time) * 0.22f * envelope;
            beamPoints[i] = Vector3.Lerp(start, end, t) + side * wave;
        }

        beamRenderer.SetPositions(beamPoints);
    }
}
