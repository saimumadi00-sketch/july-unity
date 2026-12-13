using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Melee: on Attack, damages every IDamageable in a sphere in front of the player (never itself), once each.
public class PlayerCombat : MonoBehaviour
{
    [SerializeField] float damage = 25f;
    [SerializeField] float range = 1.5f;
    [SerializeField] float radius = 1f;
    [SerializeField] float cooldown = 0.5f;
    [SerializeField] Transform weapon;          // optional visual, swung through an arc
    [SerializeField] float swingTime = 0.15f;
    [SerializeField] float hitStop = 0.06f;     // real seconds of near-freeze on a hit

    InputAction attack;
    float nextAttackTime;
    readonly Collider[] hits = new Collider[16];
    readonly HashSet<IDamageable> struck = new();

    void Awake() => attack = InputSystem.actions.FindAction("Player/Attack", true);

    void OnDisable()
    {
        if (Time.timeScale < 1f) Time.timeScale = 1f; // never leave the game frozen
    }

    void Update()
    {
        if (!attack.WasPressedThisFrame() || Time.time < nextAttackTime) return;
        nextAttackTime = Time.time + cooldown;
        if (weapon) StartCoroutine(Swing());

        Vector3 center = transform.position + Vector3.up + transform.forward * range;
        int count = Physics.OverlapSphereNonAlloc(center, radius, hits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        struck.Clear();
        for (int i = 0; i < count; i++)
        {
            if (hits[i].transform.IsChildOf(transform)) continue;
            var target = hits[i].GetComponentInParent<IDamageable>();
            if (target != null && struck.Add(target)) target.TakeDamage(damage, gameObject);
        }
        if (struck.Count > 0 && hitStop > 0f) StartCoroutine(HitStop());
    }

    IEnumerator Swing()
    {
        for (float t = 0f; t < swingTime; t += Time.deltaTime)
        {
            weapon.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-70f, 70f, t / swingTime), 0f);
            yield return null;
        }
        weapon.localRotation = Quaternion.identity;
    }

    IEnumerator HitStop()
    {
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(hitStop);
        Time.timeScale = 1f;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position + Vector3.up + transform.forward * range, radius);
    }
}
