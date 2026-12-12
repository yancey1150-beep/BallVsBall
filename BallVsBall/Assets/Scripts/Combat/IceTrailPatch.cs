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
    private Vector3 initialScale;

    private void Awake()
    {
        initialScale = transform.localScale;
    }

    public void Initialize(BallBase patchOwner, int teamId, float hitDamage, float freezeSeconds, float duration)
    {
        owner = patchOwner;
        ownerTeamId = teamId;
        damage = hitDamage;
        freezeDuration = freezeSeconds;
        lifetime = duration;
        elapsed = 0f;
        consumed = false;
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
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (consumed)
        {
            return;
        }

        BallBase target = other.GetComponent<BallBase>();
        if (target == null || target.IsDefeated || target.TeamId == ownerTeamId || target.IsFrozen)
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

        Destroy(gameObject);
    }
}
