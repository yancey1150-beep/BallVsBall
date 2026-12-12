using UnityEngine;

public class VerityBall : BallBase
{
    [SerializeField] private float transformChance = 0.3f;
    [SerializeField] private int maxTransforms = 2;
    [SerializeField] private float scaleIncreasePerTransform = 0.15f;
    [SerializeField] private float bonusDamagePerTransform = 20f;
    [SerializeField] private float bonusSpeedPerTransform = 1f;
    [SerializeField] private float arenaHalfExtent = 10f;
    [SerializeField] private Color stageOneColor = new Color(0.28f, 0.92f, 0.42f, 1f);
    [SerializeField] private Color stageTwoColor = new Color(0.95f, 0.32f, 0.78f, 1f);

    public int TransformCount => transformCount;

    private Vector3 initialScale;
    private int transformCount;

    protected override void Awake()
    {
        initialScale = transform.localScale;
        base.Awake();
    }

    public override void ResetForRound(Vector3 position)
    {
        transformCount = 0;
        transform.localScale = initialScale;
        position.y = initialScale.y * 0.5f;
        base.ResetForRound(position);
        RefreshVisualColor();
    }

    protected override float ModifyOutgoingDamage(float baseDmg)
    {
        return baseDmg + transformCount * bonusDamagePerTransform;
    }

    protected override float GetCurrentMoveSpeed()
    {
        return moveSpeed + transformCount * bonusSpeedPerTransform;
    }

    protected override Color GetActiveBaseColor()
    {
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
        Vector3 pos = transform.position;
        pos.x = Mathf.Clamp(pos.x, -limit, limit);
        pos.y = nextScale.y * 0.5f;
        pos.z = Mathf.Clamp(pos.z, -limit, limit);
        transform.position = pos;

        RefreshVisualColor();

        if (debugCombatLogs)
        {
            Debug.Log($"[{name}] transformed ({transformCount}/{maxTransforms}) -> dmg {ModifyOutgoingDamage(baseDamage):F0}, spd {GetCurrentMoveSpeed():F1}");
        }
    }
}
