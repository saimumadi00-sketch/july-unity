using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Health))]
[DisallowMultipleComponent]
public sealed class PlayerHealthBar : MonoBehaviour
{
    Health health;
    Canvas overlay;
    Image fill;
    PlayerController player;
    RectTransform dodge;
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

        var frame = Panel("Health", root.transform, new Color32(22, 33, 62, 255)).rectTransform;
        frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.up;
        frame.anchoredPosition = new Vector2(48, -48);
        frame.sizeDelta = new Vector2(326, 22);

        var track = Panel("Track", frame, new Color32(192, 57, 43, 255)).rectTransform;
        track.offsetMin = Vector2.one * 4f;
        track.offsetMax = Vector2.one * -4f;
        damageTrail = Panel("Recent damage", track, new Color32(255, 248, 231, 255)).rectTransform;
        fill = Panel("Remaining", track, new Color32(255, 248, 231, 255));

        if (TryGetComponent(out player))
        {
            var bar = Panel("Dodge", frame, new Color32(22, 33, 62, 255)).rectTransform;
            bar.anchorMin = bar.anchorMax = bar.pivot = Vector2.zero;
            bar.anchoredPosition = new Vector2(0, -18);
            bar.sizeDelta = new Vector2(160, 10);
            dodge = Panel("Ready", bar, new Color32(255, 212, 96, 255)).rectTransform;
        }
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
            ? new Color32(255, 46, 99, 255)
            : new Color32(8, 217, 214, 255);
    }

    void Update()
    {
        if (player) dodge.anchorMax = new Vector2(1f - player.DodgeCooldown01, 1f);
        if (Time.unscaledTime < trailStart) return;
        var target = fill.rectTransform.anchorMax;
        if (damageTrail.anchorMax != target)
            damageTrail.anchorMax = Vector2.MoveTowards(damageTrail.anchorMax, target, 0.6f * Time.unscaledDeltaTime);
    }
}
