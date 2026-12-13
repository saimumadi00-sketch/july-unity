using UnityEngine;

[RequireComponent(typeof(Health), typeof(Renderer))]
public sealed class EnemyHitFlash : MonoBehaviour
{
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    Health health;
    Renderer body;
    MaterialPropertyBlock properties;
    Color original;
    float until;

    void Awake()
    {
        health = GetComponent<Health>();
        body = GetComponent<Renderer>();
        properties = new MaterialPropertyBlock();
        original = body.sharedMaterial.GetColor(BaseColor);
    }

    void OnEnable() => health.Changed.AddListener(Flash);

    void Flash(float current, float max)
    {
        if (current >= max) return;
        until = Time.unscaledTime + 0.14f;
        Tint(Color.white);
    }

    void Update()
    {
        if (until <= 0f) return;
        float t = Mathf.Clamp01((until - Time.unscaledTime) / 0.14f);
        Tint(Color.Lerp(original, Color.white, t));
        if (t <= 0f) until = 0f;
    }

    void Tint(Color color)
    {
        body.GetPropertyBlock(properties);
        properties.SetColor(BaseColor, color);
        body.SetPropertyBlock(properties);
    }

    void OnDisable()
    {
        health.Changed.RemoveListener(Flash);
        if (until > 0f && body) Tint(original);
        until = 0f;
    }
}
