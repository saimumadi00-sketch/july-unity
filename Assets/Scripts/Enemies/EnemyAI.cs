using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(Health))]
[DisallowMultipleComponent]
public sealed class EnemyAI : MonoBehaviour
{
    [SerializeField, Min(0f)] float detectionRadius = 12f;
    [SerializeField, Min(0.1f)] float attackRange = 1.8f;
    [SerializeField, Min(0.1f)] float attackInterval = 1.2f;
    [SerializeField, Min(0f)] float damage = 10f;

    NavMeshAgent agent;
    Health health;
    Health player;
    float nextSearch;
    float nextPath;
    float nextAttack;
    bool defeated;

    public void JoinWave(bool elite)
    {
        detectionRadius = float.PositiveInfinity;
        if (!elite) return;
        transform.localScale *= 1.4f;
        damage *= 1.5f;
        health.SetMax(health.Max * 2f);
    }

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        health = GetComponent<Health>();
        agent.stoppingDistance = attackRange * 0.75f;
    }

    void OnEnable() => health.Died.AddListener(Die);

    void OnDisable()
    {
        health.Died.RemoveListener(Die);
        if (agent.isActiveAndEnabled && agent.isOnNavMesh) StopMoving();
    }

    void Die()
    {
        if (defeated) return;
        defeated = true;
        gameObject.SetActive(false);
        GameEvents.RaiseEnemyKilled();
        Destroy(gameObject);
    }

    void StopMoving()
    {
        if (!agent.isStopped) agent.isStopped = true;
        nextPath = 0f;
    }

    void Update()
    {
        if (health.IsDead)
        {
            Die();
            return;
        }
        if (!agent.isActiveAndEnabled || !agent.isOnNavMesh) return;

        if ((!player || !player.gameObject.activeInHierarchy) && Time.time >= nextSearch)
        {
            nextSearch = Time.time + 1f;
            var target = GameObject.FindWithTag("Player");
            player = target ? target.GetComponent<Health>() : null;
        }

        if (!player || !player.gameObject.activeInHierarchy || player.IsDead)
        {
            StopMoving();
            return;
        }

        // Compare feet, since the capsule pivot is at its centre.
        Vector3 offset = player.transform.position - (transform.position - Vector3.up * agent.baseOffset);
        if (offset.sqrMagnitude > detectionRadius * detectionRadius)
        {
            StopMoving();
            return;
        }

        if (offset.sqrMagnitude <= attackRange * attackRange && CanReachPlayer())
        {
            StopMoving();
            offset.y = 0f;
            if (offset.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(offset), agent.angularSpeed * Time.deltaTime);

            if (Time.time >= nextAttack && (offset.sqrMagnitude < 0.001f ||
                Vector3.Dot(transform.forward, offset.normalized) >= 0.5f))
            {
                nextAttack = Time.time + attackInterval;
                IDamageable target = player;
                target.TakeDamage(damage, gameObject);
            }
            return;
        }

        if (Time.time < nextPath) return;
        nextPath = Time.time + 0.2f;
        agent.isStopped = false;
        agent.SetDestination(player.transform.position);
    }

    bool CanReachPlayer()
    {
        return !Physics.Linecast(transform.position, player.transform.position + Vector3.up,
                   out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
               || hit.transform.IsChildOf(player.transform);
    }
}
