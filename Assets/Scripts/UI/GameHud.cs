using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class GameHud : MonoBehaviour
{
    static readonly Color Ink = new Color32(12, 22, 32, 235);
    static readonly Color Mint = new Color32(94, 228, 195, 255);
    Canvas overlay;
    Font font;
    Text stats;
    Text summary;
    GameObject gameOver;
    Button restart;
    CanvasGroup waveBanner, endPanel;
    Text announcement;
    float waveStart, endStart;
    int wave = -1, kills = -1, best = -1;

    void Awake()
    {
        var root = new GameObject("Game HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        overlay = root.GetComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = 10;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var strip = ImagePanel("Score", root.transform, Ink);
        var rect = strip.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.sizeDelta = new Vector2(570, 58);
        rect.anchoredPosition = new Vector2(-48, -48);
        strip.raycastTarget = false;
        stats = Label("Stats", rect, 26, Color.white);

        var notice = ImagePanel("Wave announcement", root.transform, Ink);
        notice.raycastTarget = false;
        Center(notice.rectTransform, 0, 290, 70);
        notice.rectTransform.anchorMin = notice.rectTransform.anchorMax = new Vector2(0.5f, 0.78f);
        waveBanner = notice.gameObject.AddComponent<CanvasGroup>();
        waveBanner.alpha = 0;
        announcement = Label("Wave", notice.transform, 34, Mint);

        var shade = ImagePanel("Game Over", root.transform, Ink).rectTransform;
        gameOver = shade.gameObject;
        endPanel = gameOver.AddComponent<CanvasGroup>();
        endPanel.alpha = 0;
        var title = Label("Title", shade, 72, Color.white);
        title.text = "GAME OVER";
        Center(title.rectTransform, 115, 650, 100);
        summary = Label("Results", shade, 30, Mint);
        Center(summary.rectTransform, 12, 750, 60);

        var face = ImagePanel("Restart", shade, Mint);
        Center(face.rectTransform, -110, 280, 76);
        restart = face.gameObject.AddComponent<Button>();
        restart.targetGraphic = face;
        restart.onClick.AddListener(() => GameManager.Instance.Restart());
        Label("Caption", face.transform, 32, Ink).text = "Restart";
        gameOver.SetActive(false);
    }

    void OnEnable() => overlay.gameObject.SetActive(true);

    void OnDisable()
    {
        if (overlay) overlay.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (overlay) Destroy(overlay.gameObject);
    }

    // Read after event handlers run. BestWave can also change after an async load.
    void LateUpdate()
    {
        var game = GameManager.Instance;
        if (!game) return;
        float now = Time.unscaledTime;
        if (wave != game.Wave)
        {
            waveStart = now;
            announcement.text = $"WAVE  {game.Wave:00}";
        }
        if (wave != game.Wave || kills != game.Kills || best != game.BestWave)
        {
            wave = game.Wave;
            kills = game.Kills;
            best = game.BestWave;
            stats.text = $"WAVE  {wave}      KILLS  {kills}      BEST  {best}";
            summary.text = stats.text;
        }

        float elapsed = now - waveStart;
        waveBanner.alpha = game.IsGameOver || wave == 0 ? 0 :
            Mathf.Clamp01(elapsed * 6f) * Mathf.Clamp01((2f - elapsed) * 2f);
        if (gameOver.activeSelf != game.IsGameOver)
        {
            stats.transform.parent.gameObject.SetActive(!game.IsGameOver);
            gameOver.SetActive(game.IsGameOver);
            endStart = now;
            if (game.IsGameOver) restart.Select();
        }
        if (game.IsGameOver) endPanel.alpha = Mathf.Clamp01((now - endStart) * 4f);
    }

    static T GraphicChild<T>(string name, Transform parent, Color color) where T : Graphic
    {
        var graphic = new GameObject(name, typeof(RectTransform), typeof(T)).GetComponent<T>();
        graphic.color = color;
        var rect = graphic.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return graphic;
    }

    static Image ImagePanel(string name, Transform parent, Color color) =>
        GraphicChild<Image>(name, parent, color);

    Text Label(string name, Transform parent, int size, Color color)
    {
        var label = GraphicChild<Text>(name, parent, color);
        label.font = font;
        label.fontSize = size;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.raycastTarget = false;
        return label;
    }

    static void Center(RectTransform rect, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = Vector2.one * 0.5f;
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(0, y);
    }
}
