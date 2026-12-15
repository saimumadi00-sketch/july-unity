using UnityEngine;

[RequireComponent(typeof(Health), typeof(Renderer))]
public sealed class EnemyHitFlash : MonoBehaviour
{
    Health health;
    Renderer body;
    MaterialPropertyBlock tint;
    bool winding;
    float until;

    void Awake()
    {
        tint = new MaterialPropertyBlock();
        health = GetComponent<Health>();
        body = GetComponent<Renderer>();
    }

    void OnEnable() => health.Changed.AddListener(Flash);

    void Show(Color color)
    {
        tint.SetTexture("_BaseMap", Texture2D.whiteTexture);
        tint.SetColor("_BaseColor", color);
        body.SetPropertyBlock(tint);
    }

    public void SetWindUp(bool active)
    {
        winding = active;
        if (until > 0f) return;
        if (active) Show(new Color32(255, 212, 96, 255));
        else body.SetPropertyBlock(null);
    }

    void Flash(float current, float max)
    {
        if (current >= max) return;
        until = Time.unscaledTime + 0.14f;
        Show(new Color32(255, 248, 231, 255));
    }

    void Update()
    {
        if (until == 0f || Time.unscaledTime < until) return;
        until = 0f;
        SetWindUp(winding);
    }

    void OnDisable()
    {
        health.Changed.RemoveListener(Flash);
        until = 0f;
        if (body) SetWindUp(false);
    }
}
