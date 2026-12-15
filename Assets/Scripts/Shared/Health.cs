using UnityEngine;
using UnityEngine.Events;

// Shared contract between Player (Claude) and Enemies/HUD (Codex). Change only by agreement in COLLABORATION.md.
public interface IDamageable
{
    void TakeDamage(float amount, GameObject source);
}

public class Health : MonoBehaviour, IDamageable
{
    [SerializeField] float max = 100f;

    public float Max => max;
    public float Current { get; private set; }
    public bool IsDead => Current <= 0f;
    public bool Invulnerable { get; set; } // dodge i-frames: TakeDamage is ignored while true

    public UnityEvent<float, float> Changed = new(); // (current, max)
    public UnityEvent Died = new();

    void Awake() => Current = max;

    // Resets to full at the new max (used for elite enemies at spawn).
    public void SetMax(float value)
    {
        max = Mathf.Max(1f, value);
        Current = max;
        Changed.Invoke(Current, max);
    }

    public void TakeDamage(float amount, GameObject source)
    {
        if (IsDead || Invulnerable || amount <= 0f) return;
        Current = Mathf.Max(0f, Current - amount);
        Changed.Invoke(Current, max);
        if (IsDead) Died.Invoke();
    }
}
