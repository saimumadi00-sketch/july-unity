using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(Health))]
[DisallowMultipleComponent]
public abstract class EnemyAgent : MonoBehaviour
{
    protected NavMeshAgent agent;
    protected Health player;
    protected float damageMultiplier = 1f;
    Health health;
    EnemyHitFlash flash;
    float nextSearch;
    float nextPath;
    float nextAttack;
    float strikeAt;
    bool defeated;

    public virtual void JoinWave(bool elite)
    {
        if (!elite) return;
        transform.localScale *= 1.4f;
        damageMultiplier = 1.5f;
        health.SetMax(health.Max * 2f);
    }

    protected virtual void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        health = GetComponent<Health>();
        flash = GetComponent<EnemyHitFlash>();
    }

    protected void OnEnable() => health.Died.AddListener(Die);

    protected void OnDisable()
    {
        health.Died.RemoveListener(Die);
        CancelAttack();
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

    protected void StopMoving()
    {
        if (!agent.isStopped) agent.isStopped = true;
        nextPath = 0f;
    }

    protected void MoveTo(Vector3 destination)
    {
        if (Time.time < nextPath) return;
        nextPath = Time.time + 0.2f;
        agent.isStopped = false;
        agent.SetDestination(destination);
    }

    protected void Update()
    {
        if (health.IsDead)
        {
            Die();
            return;
        }
        if (!agent.isActiveAndEnabled || !agent.isOnNavMesh)
        {
            CancelAttack();
            return;
        }

        if ((!player || !player.gameObject.activeInHierarchy) && Time.time >= nextSearch)
        {
            nextSearch = Time.time + 1f;
            var target = GameObject.FindWithTag("Player");
            player = target ? target.GetComponent<Health>() : null;
        }
        if (!player || !player.gameObject.activeInHierarchy || player.IsDead)
        {
            CancelAttack();
            StopMoving();
            return;
        }

        // Compare feet, since the capsule pivot is at its centre.
        Vector3 offset = player.transform.position - (transform.position - Vector3.up * agent.baseOffset);
        if (strikeAt > 0f)
        {
            if (Time.time < strikeAt) return;
            CancelAttack();
            Strike(offset);
            return;
        }
        Engage(offset);
    }

    protected abstract void Engage(Vector3 offset);
    protected abstract void Strike(Vector3 offset);

    protected void WindUp(Vector3 offset, float duration, float interval)
    {
        StopMoving();
        offset.y = 0f;
        if (offset.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(offset), agent.angularSpeed * Time.deltaTime);
            if (Vector3.Dot(transform.forward, offset.normalized) < 0.5f) return;
        }
        if (Time.time < nextAttack) return;
        nextAttack = Time.time + interval;
        strikeAt = Time.time + duration;
        if (flash) flash.SetWindUp(true);
    }

    void CancelAttack()
    {
        if (strikeAt <= 0f) return;
        strikeAt = 0f;
        if (flash) flash.SetWindUp(false);
    }

    protected bool CanReachPlayer()
    {
        return !Physics.Linecast(transform.position, player.transform.position + Vector3.up,
                   out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
               || hit.transform.IsChildOf(player.transform);
    }
}
