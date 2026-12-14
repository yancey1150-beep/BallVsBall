using System;
using System.Collections.Generic;
using UnityEngine;

public class HazardMine : MonoBehaviour
{
    [SerializeField] private float armDelay = 0.25f;
    [SerializeField] private float proximityBlastRadius = 2.8f;
    [SerializeField] private Renderer indicatorRenderer;
    [SerializeField] private float pulseSpeed = 6f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly Color ProximityBlastColor = new Color(1f, 0.42f, 0.14f, 1f);
    private static readonly Color PulseLowColor = new Color(0.55f, 0.08f, 0.06f, 1f);
    private static readonly Color PulseHighColor = new Color(1f, 0.28f, 0.14f, 1f);

    private BallBase owner;
    private int ownerTeamId;
    private float damage;
    private float elapsed;
    private bool detonated;
    private MaterialPropertyBlock propertyBlock;
    private Action<HazardMine> releaseCallback;

    public bool IsDetonated => detonated;

    private void Awake()
    {
        propertyBlock = new MaterialPropertyBlock();
    }

    public void Initialize(BallBase mineOwner, int teamId, float explosionDamage, Action<HazardMine> onRelease = null)
    {
        owner = mineOwner;
        ownerTeamId = teamId;
        damage = explosionDamage;
        elapsed = 0f;
        detonated = false;
        releaseCallback = onRelease;
    }

    public bool DetonateRemote(float blastRadius, float blastDamage, Color blastColor)
    {
        if (detonated)
        {
            return false;
        }

        detonated = true;
        Vector3 origin = transform.position;
        ShockwaveEffect.Spawn(origin, 0.28f, blastRadius, 0.34f, blastColor, 0.24f);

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

            Vector3 away = target.transform.position - origin;
            away.y = 0f;
            float reach = blastRadius + BallBase.GetHorizontalRadius(target);
            if (away.sqrMagnitude > reach * reach)
            {
                continue;
            }

            target.ApplyExternalDirection(away.sqrMagnitude >= 0.0001f ? away : Vector3.forward);
            float dealt = target.TakeDamage(blastDamage, target.transform.position + Vector3.up * 0.3f, owner, true);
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
        if (indicatorRenderer == null)
        {
            return;
        }

        float pulse = 0.5f + 0.5f * Mathf.Sin(elapsed * pulseSpeed);
        Color color = Color.Lerp(PulseLowColor, PulseHighColor, pulse);
        propertyBlock ??= new MaterialPropertyBlock();
        propertyBlock.SetColor(BaseColorId, color);
        indicatorRenderer.SetPropertyBlock(propertyBlock);
    }

    private void OnTriggerEnter(Collider other)
    {
        TryDetonate(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryDetonate(other);
    }

    private void TryDetonate(Collider other)
    {
        if (detonated || elapsed < armDelay)
        {
            return;
        }

        if (!other.TryGetComponent(out BallBase triggerTarget) || triggerTarget.IsDefeated || triggerTarget.TeamId == ownerTeamId)
        {
            return;
        }

        detonated = true;
        Vector3 origin = transform.position;
        float radius = Mathf.Max(0.5f, proximityBlastRadius);
        ShockwaveEffect.Spawn(origin, 0.25f, radius, 0.28f, ProximityBlastColor, 0.22f);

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

            Vector3 away = target.transform.position - origin;
            away.y = 0f;
            float reach = radius + BallBase.GetHorizontalRadius(target);
            if (target != triggerTarget && away.sqrMagnitude > reach * reach)
            {
                continue;
            }

            target.ApplyExternalDirection(away.sqrMagnitude >= 0.0001f ? away : Vector3.forward);
            float dealt = target.TakeDamage(damage, target.transform.position + Vector3.up * 0.3f, owner, true);
            if (owner != null)
            {
                owner.NotifyExternalHit(target, dealt);
            }
        }

        Release();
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
