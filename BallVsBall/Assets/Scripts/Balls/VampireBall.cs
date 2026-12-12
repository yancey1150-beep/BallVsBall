using UnityEngine;

public class VampireBall : BallBase
{
    [SerializeField] private float lifestealRatio = 0.3f;

    protected override void OnHitEnemy(BallBase enemy, float damageDealt)
    {
        Heal(damageDealt * lifestealRatio);
    }
}
