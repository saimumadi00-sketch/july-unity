using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Health))]
[DisallowMultipleComponent]
public sealed class PlayerHealthBar : MonoBehaviour
{
    Health health;
    Canvas overlay;
    Image fill;
    RectTransform damageTrail;
    float trailStart;

    void Awake()
    {
        health = GetComponent<Health>();
        var root = new GameObject("Player HUD", typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        overlay = root.GetComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var frame = Panel("Health", root.transform, new Color32(12, 22, 32, 225)).rectTransform;
        frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.up;
        frame.anchoredPosition = new Vector2(48, -48);
        frame.sizeDelta = new Vector2(326, 22);

        var track = Panel("Track", frame, new Color32(63, 70, 78, 255)).rectTransform;
        track.offsetMin = Vector2.one * 4f;
        track.offsetMax = Vector2.one * -4f;
        damageTrail = Panel("Recent damage", track, new Color32(255, 204, 139, 255)).rectTransform;
        fill = Panel("Remaining", track, Color.white);
    }

    static Image Panel(string label, Transform parent, Color color)
    {
        var image = new GameObject(label, typeof(Image)).GetComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        var rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return image;
    }

    void OnEnable()
    {
        overlay.enabled = true;
        health.Changed.AddListener(Refresh);
        Refresh(health.Current, health.Max);
        damageTrail.anchorMax = fill.rectTransform.anchorMax;
    }

    // Health.Awake may run after this component's first OnEnable.
    void Start() => Refresh(health.Current, health.Max);

    void OnDisable()
    {
        health.Changed.RemoveListener(Refresh);
        if (overlay) overlay.enabled = false;
    }

    void OnDestroy()
    {
        if (overlay) Destroy(overlay.gameObject);
    }

    void Refresh(float current, float max)
    {
        float fraction = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        if (fraction < fill.rectTransform.anchorMax.x)
            trailStart = Time.unscaledTime + 0.18f;
        else
            damageTrail.anchorMax = new Vector2(fraction, 1f);
        fill.rectTransform.anchorMax = new Vector2(fraction, 1f);
        fill.color = fraction <= 0.25f
            ? new Color32(255, 108, 82, 255)
            : new Color32(94, 228, 195, 255);
    }

    void Update()
    {
        if (Time.unscaledTime < trailStart) return;
        var target = fill.rectTransform.anchorMax;
        if (damageTrail.anchorMax != target)
            damageTrail.anchorMax = Vector2.MoveTowards(damageTrail.anchorMax, target, 0.6f * Time.unscaledDeltaTime);
    }
}
