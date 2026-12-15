using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Melee: tap Attack for a 3-hit light combo, hold it for a heavy. Each strike damages every IDamageable
// in a sphere in front of the player (never itself), once each.
public class PlayerCombat : MonoBehaviour
{
    [SerializeField] float[] comboDamage = { 25f, 25f, 40f };
    [SerializeField] float comboWindow = 0.6f;   // next tap must come within this after a light hit
    [SerializeField] float lightRecovery = 0.25f;
    [SerializeField] float heavyHold = 0.4f;     // hold this long for a heavy
    [SerializeField] float heavyDamage = 50f;
    [SerializeField] float heavyRadius = 1.6f;
    [SerializeField] float heavyRecovery = 0.9f;
    [SerializeField] float range = 1.5f;
    [SerializeField] float radius = 1f;
    [SerializeField] Transform weapon;          // optional visual, swung through an arc
    [SerializeField] float swingTime = 0.15f;
    [SerializeField] float hitStop = 0.06f;     // real seconds of near-freeze on a hit

    InputAction attack;
    PlayerController controller;
    float nextAttackTime, pressTime, lastLightTime = -99f;
    bool charging;
    Coroutine swing;
    int comboStep;
    readonly Collider[] hits = new Collider[16];
    readonly HashSet<IDamageable> struck = new();

    void Awake()
    {
        attack = InputSystem.actions.FindAction("Player/Attack", true);
        controller = GetComponent<PlayerController>();
    }

    void OnDisable()
    {
        if (Time.timeScale < 1f) Time.timeScale = 1f; // never leave the game frozen
        charging = false; // a release missed while disabled must not fire a heavy later
    }

    void Update()
    {
        if (controller && controller.IsDodging) { charging = false; return; }
        if (attack.WasPressedThisFrame() && Time.time >= nextAttackTime) { charging = true; pressTime = Time.time; }
        if (!charging) return;

        // Release is checked first so a short tap on a slow frame is still a light.
        if (attack.WasReleasedThisFrame())
        {
            charging = false;
            if (Time.time - lastLightTime > comboWindow || comboStep >= comboDamage.Length) comboStep = 0;
            Strike(comboDamage[comboStep], radius, lightRecovery, swingTime);
            comboStep = (comboStep + 1) % comboDamage.Length;
            lastLightTime = Time.time;
        }
        else if (!attack.IsPressed()) charging = false;
        else if (Time.time - pressTime >= heavyHold)
        {
            charging = false;
            comboStep = 0;
            Strike(heavyDamage, heavyRadius, heavyRecovery, 0.3f);
        }
    }

    void Strike(float damage, float sphereRadius, float recovery, float swingDuration)
    {
        nextAttackTime = Time.time + recovery;
        if (weapon)
        {
            if (swing != null) StopCoroutine(swing);
            swing = StartCoroutine(Swing(swingDuration));
        }

        Vector3 center = transform.position + Vector3.up + transform.forward * range;
        int count = Physics.OverlapSphereNonAlloc(center, sphereRadius, hits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        struck.Clear();
        for (int i = 0; i < count; i++)
        {
            if (hits[i].transform.IsChildOf(transform)) continue;
            var target = hits[i].GetComponentInParent<IDamageable>();
            if (target != null && struck.Add(target)) target.TakeDamage(damage, gameObject);
        }
        if (struck.Count > 0 && hitStop > 0f) StartCoroutine(HitStop());
    }

    IEnumerator Swing(float duration)
    {
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            weapon.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-70f, 70f, t / duration), 0f);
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
