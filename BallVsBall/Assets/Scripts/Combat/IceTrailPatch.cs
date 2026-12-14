using System;
using System.Collections.Generic;
using UnityEngine;

public class IceTrailPatch : MonoBehaviour
{
    private BallBase owner;
    private int ownerTeamId;
    private float damage;
    private float freezeDuration;
    private float lifetime;
    private float elapsed;
    private bool consumed;
    private bool hasInitialScale;
    private Vector3 initialScale;
    private Action<IceTrailPatch> releaseCallback;

    public bool IsConsumed => consumed;

    private void Awake()
    {
        EnsureInitialScale();
    }

    public void Initialize(
        BallBase patchOwner,
        int teamId,
        float hitDamage,
        float freezeSeconds,
        float duration,
        Action<IceTrailPatch> onRelease = null)
    {
        EnsureInitialScale();
        owner = patchOwner;
        ownerTeamId = teamId;
        damage = hitDamage;
        freezeDuration = freezeSeconds;
        lifetime = duration;
        elapsed = 0f;
        consumed = false;
        releaseCallback = onRelease;
        transform.localScale = initialScale;
    }

    public bool Shatter(float blastRadius, float shatterDamage, float shatterFreezeSeconds, Color ringColor)
    {
        if (consumed)
        {
            return false;
        }

        consumed = true;
        Vector3 origin = transform.position;
        ShockwaveEffect.Spawn(origin, 0.22f, blastRadius, 0.30f, ringColor, 0.18f);

        IReadOnlyList<BallBase> balls = BallBase.ActiveBalls;
        for (int i = balls.Count - 1; i >= 0; i--)
        {
            if (i >= balls.Count)
            {
                continue;
            }

            BallBase target = balls[i];
            if (target == null || target.IsDefeated || target.TeamId == ownerTeamId || !target.gameObject.activeInHierarchy)
            {
                continue;
            }

            Vector3 delta = target.transform.position - origin;
            delta.y = 0f;
            float reach = blastRadius + BallBase.GetHorizontalRadius(target);
            if (delta.sqrMagnitude > reach * reach)
            {
                continue;
            }

            if (shatterFreezeSeconds > 0f)
            {
                target.ApplyFreeze(shatterFreezeSeconds);
            }

            float dealt = target.TakeDamage(shatterDamage, target.transform.position, owner, true);
            if (owner != null)
            {
                owner.NotifyExternalHit(target, dealt);
            }
        }

        Release();
        return true;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float remainingRatio = lifetime > 0f ? 1f - Mathf.Clamp01(elapsed / lifetime) : 0f;
        if (remainingRatio < 0.25f)
        {
            float s = remainingRatio / 0.25f;
            transform.localScale = new Vector3(initialScale.x * s, initialScale.y, initialScale.z * s);
        }

        if (elapsed >= lifetime)
        {
            consumed = true;
            Release();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (consumed)
        {
            return;
        }

        if (!other.TryGetComponent(out BallBase target) || target.IsDefeated || target.TeamId == ownerTeamId || target.IsFrozen)
        {
            return;
        }

        consumed = true;
        target.ApplyFreeze(freezeDuration);
        float dealt = target.TakeDamage(damage, target.transform.position, owner, true);
        if (owner != null)
        {
            owner.NotifyExternalHit(target, dealt);
        }

        Release();
    }

    private void EnsureInitialScale()
    {
        if (!hasInitialScale)
        {
            initialScale = transform.localScale;
            hasInitialScale = true;
        }
    }

    private void Release()
    {
        if (releaseCallback != null)
        {
            releaseCallback(this);
            return;
        }

        Destroy(gameObject);
    }
}
