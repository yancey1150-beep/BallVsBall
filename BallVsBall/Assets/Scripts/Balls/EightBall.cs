using UnityEngine;
using UnityEngine.Rendering;

public class EightBall : BallBase
{
    private enum CueState
    {
        Idle,
        Aiming,
        Thrusting,
        Recovering
    }

    [SerializeField] private Transform cuePivot;
    [SerializeField] private Transform cueStick;
    [SerializeField] private float cueInterval = 3f;
    [SerializeField] private float cueDamage = 20f;
    [SerializeField] private float cueReach = 5.4f;
    [SerializeField] private float cueHitRadius = 0.65f;
    [SerializeField] private float aimDuration = 0.45f;
    [SerializeField] private float thrustDuration = 0.16f;
    [SerializeField] private float recoverDuration = 0.2f;
    [SerializeField] private float cueRestOffset = -1.6f;
    [SerializeField] private float cueWindupOffset = -2.35f;
    [SerializeField] private float cueThrustOffset = 1.35f;
    [SerializeField] private float breakCueDamage = 28f;
    [SerializeField] private float breakReachMultiplier = 1.4f;
    [SerializeField] private float breakAimDuration = 0.22f;
    [SerializeField] private float breakSpeedDuration = 1.3f;
    [SerializeField] private float breakSpeedMultiplier = 1.8f;
    [SerializeField] private Color breakColor = new Color(0.95f, 0.96f, 1f, 1f);
    [SerializeField] private Color sightlineColor = new Color(1f, 0.90f, 0.48f, 0.85f);

    protected override string DefaultSpecialName => "Power Break";
    protected override float DefaultSpecialCooldown => 5.5f;
    protected override float DefaultSpecialImmunityDuration => breakSpeedDuration;
    public override Color SpecialAccentColor => breakColor;
    public override string SpecialStatusNote => breakShotActive || breakBoostTimer > 0f ? "BREAK" : string.Empty;

    private readonly RaycastHit[] cueHitBuffer = new RaycastHit[16];
    private LineRenderer sightlineRenderer;
    private CueState cueState = CueState.Idle;
    private float cooldownTimer;
    private float phaseTimer;
    private float breakBoostTimer;
    private float activeCueDamage;
    private float activeCueReach;
    private float activeAimDuration;
    private bool breakShotActive;
    private Vector3 aimDirection = Vector3.forward;
    private bool hitThisThrust;

    protected override void OnDisable()
    {
        SetSightlineVisible(false);
        base.OnDisable();
    }

    public override void ResetForRound(Vector3 position)
    {
        base.ResetForRound(position);
        cueState = CueState.Idle;
        cooldownTimer = cueInterval;
        phaseTimer = 0f;
        breakBoostTimer = 0f;
        activeCueDamage = cueDamage;
        activeCueReach = cueReach;
        activeAimDuration = aimDuration;
        breakShotActive = false;
        hitThisThrust = false;
        SetCueVisible(false);
        SetSightlineVisible(false);
    }

    protected override bool ExecuteSpecial()
    {
        breakShotActive = true;
        breakBoostTimer = breakSpeedDuration;
        TrackEnemyDirection();
        SetDirection(aimDirection);

        activeCueDamage = breakCueDamage;
        activeCueReach = cueReach * breakReachMultiplier;
        activeAimDuration = breakAimDuration;
        cueState = CueState.Aiming;
        phaseTimer = 0f;
        hitThisThrust = false;
        SetCueOffset(cueRestOffset);
        SetCueVisible(true);
        UpdateSightline();
        return true;
    }

    protected override float GetCurrentMoveSpeed()
    {
        return breakBoostTimer > 0f ? moveSpeed * breakSpeedMultiplier : moveSpeed;
    }

    protected override void Update()
    {
        base.Update();
        if (!IsLaunched || IsDefeated)
        {
            SetSightlineVisible(false);
            return;
        }

        if (breakBoostTimer > 0f)
        {
            breakBoostTimer = Mathf.Max(0f, breakBoostTimer - Time.deltaTime);
        }

        switch (cueState)
        {
            case CueState.Idle:
                cooldownTimer -= Time.deltaTime;
                if (cooldownTimer <= 0f)
                {
                    BeginCueAim();
                }
                break;

            case CueState.Aiming:
                phaseTimer += Time.deltaTime;
                TrackEnemyDirection();
                if (breakShotActive)
                {
                    SetDirection(aimDirection);
                    UpdateSightline();
                }
                float aimT = activeAimDuration > 0f ? Mathf.Clamp01(phaseTimer / activeAimDuration) : 1f;
                SetCueOffset(Mathf.Lerp(cueRestOffset, cueWindupOffset, aimT));
                if (phaseTimer >= activeAimDuration)
                {
                    cueState = CueState.Thrusting;
                    phaseTimer = 0f;
                    hitThisThrust = false;
                    SetSightlineVisible(false);
                }
                break;

            case CueState.Thrusting:
                phaseTimer += Time.deltaTime;
                float thrustT = thrustDuration > 0f ? Mathf.Clamp01(phaseTimer / thrustDuration) : 1f;
                float targetOffset = breakShotActive ? cueThrustOffset * 1.45f : cueThrustOffset;
                SetCueOffset(Mathf.Lerp(cueWindupOffset, targetOffset, thrustT));
                if (!hitThisThrust)
                {
                    TryHitWithCue();
                }
                if (phaseTimer >= thrustDuration)
                {
                    cueState = CueState.Recovering;
                    phaseTimer = 0f;
                }
                break;

            case CueState.Recovering:
                phaseTimer += Time.deltaTime;
                float recT = recoverDuration > 0f ? Mathf.Clamp01(phaseTimer / recoverDuration) : 1f;
                float fromOffset = breakShotActive ? cueThrustOffset * 1.45f : cueThrustOffset;
                SetCueOffset(Mathf.Lerp(fromOffset, cueRestOffset, recT));
                if (phaseTimer >= recoverDuration)
                {
                    cueState = CueState.Idle;
                    cooldownTimer = cueInterval;
                    activeCueDamage = cueDamage;
                    activeCueReach = cueReach;
                    activeAimDuration = aimDuration;
                    breakShotActive = false;
                    SetCueVisible(false);
                }
                break;
        }
    }

    protected override void LateUpdate()
    {
        base.LateUpdate();
        if (cuePivot != null && cuePivot.gameObject.activeSelf && aimDirection.sqrMagnitude >= 0.0001f)
        {
            cuePivot.rotation = Quaternion.LookRotation(aimDirection, Vector3.up);
        }
    }

    private void BeginCueAim()
    {
        BallBase enemy = FindNearestEnemy();
        if (enemy == null)
        {
            cooldownTimer = 0.5f;
            return;
        }

        breakShotActive = false;
        activeCueDamage = cueDamage;
        activeCueReach = cueReach;
        activeAimDuration = aimDuration;
        cueState = CueState.Aiming;
        phaseTimer = 0f;
        TrackEnemyDirection();
        SetCueOffset(cueRestOffset);
        SetCueVisible(true);
    }

    private void TrackEnemyDirection()
    {
        BallBase enemy = FindNearestEnemy();
        if (enemy == null)
        {
            return;
        }

        Vector3 delta = enemy.transform.position - transform.position;
        delta.y = 0f;
        if (delta.sqrMagnitude >= 0.0001f)
        {
            aimDirection = delta.normalized;
        }
    }

    private void TryHitWithCue()
    {
        Vector3 origin = transform.position;
        float reach = activeCueReach > 0f ? activeCueReach : cueReach;
        int hitCount = Physics.SphereCastNonAlloc(origin, cueHitRadius, aimDirection, cueHitBuffer, reach);

        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = cueHitBuffer[i].collider;
            if (hitCollider == null || !hitCollider.TryGetComponent(out BallBase enemy) || enemy == this || enemy.IsDefeated || enemy.TeamId == TeamId)
            {
                continue;
            }

            hitThisThrust = true;
            if (breakShotActive)
            {
                enemy.ApplyExternalDirection(aimDirection);
            }

            Vector3 hitPoint = cueHitBuffer[i].point.sqrMagnitude > 0.0001f ? cueHitBuffer[i].point : enemy.transform.position;
            if (debugCombatLogs)
            {
                Debug.Log($"[{name}] cue strike hit {enemy.name} for {activeCueDamage:F0} dmg");
            }

            float dealt = enemy.TakeDamage(activeCueDamage, hitPoint, this, true);
            NotifyExternalHit(enemy, dealt);
            return;
        }
    }

    private void UpdateSightline()
    {
        if (sightlineRenderer == null)
        {
            GameObject obj = new GameObject("PowerBreakSightline");
            obj.transform.SetParent(transform, false);
            sightlineRenderer = obj.AddComponent<LineRenderer>();
            sightlineRenderer.useWorldSpace = true;
            sightlineRenderer.positionCount = 2;
            sightlineRenderer.startWidth = 0.14f;
            sightlineRenderer.endWidth = 0.05f;
            sightlineRenderer.startColor = sightlineColor;
            sightlineRenderer.endColor = new Color(sightlineColor.r, sightlineColor.g, sightlineColor.b, 0.12f);
            sightlineRenderer.shadowCastingMode = ShadowCastingMode.Off;
            sightlineRenderer.receiveShadows = false;
            sightlineRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        sightlineRenderer.sharedMaterial = ShockwaveEffect.SharedRingMaterial;
        Vector3 start = transform.position + Vector3.up * 0.08f;
        sightlineRenderer.SetPosition(0, start);
        sightlineRenderer.SetPosition(1, start + aimDirection * activeCueReach);
        sightlineRenderer.enabled = true;
    }

    private void SetSightlineVisible(bool visible)
    {
        if (sightlineRenderer != null && sightlineRenderer.enabled != visible)
        {
            sightlineRenderer.enabled = visible;
        }
    }

    private void SetCueOffset(float localZ)
    {
        if (cueStick != null)
        {
            Vector3 pos = cueStick.localPosition;
            pos.z = localZ;
            cueStick.localPosition = pos;
        }
    }

    private void SetCueVisible(bool visible)
    {
        if (cuePivot != null)
        {
            cuePivot.gameObject.SetActive(visible);
        }
    }
}
