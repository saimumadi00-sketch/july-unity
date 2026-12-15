using UnityEngine;
using UnityEngine.AI;

public sealed class RangedEnemyAI : EnemyAgent
{
    protected override void Engage(Vector3 offset)
    {
        offset.y = 0f;
        if (offset.sqrMagnitude < 49f)
        {
            Vector3 away = offset.sqrMagnitude > 0.001f ? -offset.normalized : -transform.forward;
            // Try both flanks when a wall blocks a straight retreat.
            for (int i = 0; i < 3; i++)
            {
                float angle = i == 0 ? 0f : i == 1 ? 75f : -75f;
                Vector3 goal = player.transform.position + Quaternion.Euler(0, angle, 0) * away * 8.5f;
                if (NavMesh.SamplePosition(goal, out var hit, 1f, agent.areaMask) &&
                    !agent.Raycast(hit.position, out _))
                {
                    MoveTo(hit.position);
                    return;
                }
            }
        }
        // Other enemies don't block shots, so check arena cover on the NavMesh.
        if (offset.sqrMagnitude > 100f || agent.Raycast(player.transform.position, out _))
            MoveTo(player.transform.position);
        else
            WindUp(offset, 0.4f, 2f);
    }

    protected override void Strike(Vector3 offset)
    {
        EnemyProjectile.Fire(gameObject, player.transform.position + Vector3.up, 8f * damageMultiplier);
    }
}
