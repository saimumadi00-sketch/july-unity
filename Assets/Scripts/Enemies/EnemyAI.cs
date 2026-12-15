using UnityEngine;

public sealed class EnemyAI : EnemyAgent
{
    [SerializeField, Min(0f)] float detectionRadius = 12f;
    [SerializeField, Min(0.1f)] float attackRange = 1.8f;
    [SerializeField, Min(0.1f)] float attackInterval = 1.2f;
    [SerializeField, Min(0f)] float damage = 10f;

    public override void JoinWave(bool elite)
    {
        detectionRadius = float.PositiveInfinity;
        base.JoinWave(elite);
    }

    protected override void Awake()
    {
        base.Awake();
        agent.stoppingDistance = attackRange * 0.75f;
    }

    bool InReach(Vector3 offset) => offset.sqrMagnitude <= attackRange * attackRange && CanReachPlayer();

    protected override void Engage(Vector3 offset)
    {
        if (offset.sqrMagnitude > detectionRadius * detectionRadius) StopMoving();
        else if (InReach(offset)) WindUp(offset, 0.5f, attackInterval);
        else MoveTo(player.transform.position);
    }

    protected override void Strike(Vector3 offset)
    {
        if (InReach(offset)) player.TakeDamage(damage * damageMultiplier, gameObject);
    }
}
