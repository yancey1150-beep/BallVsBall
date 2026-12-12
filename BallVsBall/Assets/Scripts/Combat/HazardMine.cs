using UnityEngine;

public class HazardMine : MonoBehaviour
{
    [SerializeField] private float armDelay = 0.25f;
    [SerializeField] private Renderer indicatorRenderer;
    [SerializeField] private float pulseSpeed = 6f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private BallBase owner;
    private int ownerTeamId;
    private float damage;
    private float elapsed;
    private bool detonated;
    private MaterialPropertyBlock propertyBlock;

    public void Initialize(BallBase mineOwner, int teamId, float explosionDamage)
    {
        owner = mineOwner;
        ownerTeamId = teamId;
        damage = explosionDamage;
        elapsed = 0f;
        detonated = false;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        if (indicatorRenderer == null)
        {
            return;
        }

        float pulse = 0.5f + 0.5f * Mathf.Sin(elapsed * pulseSpeed);
        Color color = Color.Lerp(new Color(0.55f, 0.08f, 0.06f, 1f), new Color(1f, 0.28f, 0.14f, 1f), pulse);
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

        BallBase target = other.GetComponent<BallBase>();
        if (target == null || target.IsDefeated || target.TeamId == ownerTeamId)
        {
            return;
        }

        detonated = true;
        Vector3 away = target.transform.position - transform.position;
        away.y = 0f;
        if (away.sqrMagnitude < 0.0001f)
        {
            away = Vector3.forward;
        }

        target.SetDirection(away);
        float dealt = target.TakeDamage(damage, transform.position + Vector3.up * 0.35f, owner, true);
        if (owner != null)
        {
            owner.NotifyExternalHit(target, dealt);
        }

        Destroy(gameObject);
    }
}
