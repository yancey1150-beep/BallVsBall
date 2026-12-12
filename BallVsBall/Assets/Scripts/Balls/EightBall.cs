using UnityEngine;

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

    private CueState cueState = CueState.Idle;
    private float cooldownTimer;
    private float phaseTimer;
    private Vector3 aimDirection = Vector3.forward;
    private bool hitThisThrust;

    public override void ResetForRound(Vector3 position)
    {
        base.ResetForRound(position);
        cueState = CueState.Idle;
        cooldownTimer = cueInterval;
        phaseTimer = 0f;
        hitThisThrust = false;
        SetCueVisible(false);
    }

    private void Update()
    {
        if (!IsLaunched || IsDefeated || IsFrozen)
        {
            return;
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
                float aimT = aimDuration > 0f ? Mathf.Clamp01(phaseTimer / aimDuration) : 1f;
                SetCueOffset(Mathf.Lerp(cueRestOffset, cueWindupOffset, aimT));
                if (phaseTimer >= aimDuration)
                {
                    cueState = CueState.Thrusting;
                    phaseTimer = 0f;
                    hitThisThrust = false;
                }
                break;

            case CueState.Thrusting:
                phaseTimer += Time.deltaTime;
                float thrustT = thrustDuration > 0f ? Mathf.Clamp01(phaseTimer / thrustDuration) : 1f;
                SetCueOffset(Mathf.Lerp(cueWindupOffset, cueThrustOffset, thrustT));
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
                SetCueOffset(Mathf.Lerp(cueThrustOffset, cueRestOffset, recT));
                if (phaseTimer >= recoverDuration)
                {
                    cueState = CueState.Idle;
                    cooldownTimer = cueInterval;
                    SetCueVisible(false);
                }
                break;
        }
    }

    private void LateUpdate()
    {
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
        RaycastHit[] hits = Physics.SphereCastAll(origin, cueHitRadius, aimDirection, cueReach);

        for (int i = 0; i < hits.Length; i++)
        {
            BallBase enemy = hits[i].collider.GetComponent<BallBase>();
            if (enemy == null || enemy == this || enemy.IsDefeated || enemy.TeamId == TeamId)
            {
                continue;
            }

            hitThisThrust = true;
            Vector3 hitPoint = hits[i].point.sqrMagnitude > 0.0001f ? hits[i].point : enemy.transform.position;
            if (debugCombatLogs)
            {
                Debug.Log($"[{name}] cue strike hit {enemy.name} for {cueDamage:F0} dmg");
            }

            float dealt = enemy.TakeDamage(cueDamage, hitPoint, this, true);
            NotifyExternalHit(enemy, dealt);
            return;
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
