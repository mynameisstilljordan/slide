using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>A full-screen page of the UI. Screens are built in code and rebuilt when the theme changes.</summary>
public abstract class UiScreen : MonoBehaviour
{
    public CanvasGroup Group { get; private set; }
    public RectTransform Root => (RectTransform)transform;

    public void Init()
    {
        Group = gameObject.AddComponent<CanvasGroup>();
        Build();
    }

    protected abstract void Build();
    public virtual void OnShow() { }
    public virtual void OnHide() { }
    /// <summary>Android back. Return true if handled.</summary>
    public virtual bool OnBack() { App.I.Show(App.I.Home); return true; }
}

/// <summary>
/// The whole game lives in one scene: this object builds the camera background, the canvas and every
/// screen, and switches between them with short fades. The board (<see cref="BoardView"/>) is shared.
/// </summary>
public class App : MonoBehaviour
{
    public static App I { get; private set; }

    public Camera Cam { get; private set; }
    public Canvas Canvas { get; private set; }
    public RectTransform Safe { get; private set; }
    public BoardView Board { get; private set; }

    public HomeScreen Home { get; private set; }
    public GameScreen Game { get; private set; }
    public ThemesScreen Themes { get; private set; }
    public SettingsScreen Settings { get; private set; }
    public UiScreen Current { get; private set; }

    SpriteRenderer _bg;
    Rect _lastSafe;
    Vector2Int _lastSize;
    bool _switching;

    void Awake()
    {
        I = this;
        Application.targetFrameRate = Mathf.Clamp(Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value), 60, 120);
        Input.multiTouchEnabled = false;

        Cam = Camera.main;
        Cam.orthographic = true;
        Cam.clearFlags = CameraClearFlags.SolidColor;
        Cam.transform.position = new Vector3(0f, 0f, -10f);

        gameObject.AddComponent<AudioSource>().playOnAwake = false;
        gameObject.AddComponent<SoundManager>();
        gameObject.AddComponent<Ads>();
        Shop.Init();

        if (FindAnyObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        _bg = new GameObject("Background").AddComponent<SpriteRenderer>();
        _bg.sortingOrder = -100;

        Board = new GameObject("Board View").AddComponent<BoardView>();

        BuildCanvas();
        BuildScreens();
        ApplyTheme();
        Theme.Changed += OnThemeChanged;
    }

    void OnDestroy() => Theme.Changed -= OnThemeChanged;

    void Start() => Show(Home, instant: true);

    void BuildCanvas()
    {
        var go = new GameObject("Canvas", typeof(RectTransform));
        Canvas = go.AddComponent<Canvas>();
        Canvas.renderMode = RenderMode.ScreenSpaceCamera;
        Canvas.worldCamera = Cam;
        Canvas.planeDistance = 5f;
        Canvas.sortingOrder = 10; // above the board sprites (0-6), below the confetti (20)
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        Safe = Ui.Rect("Safe Area", go.transform);
        FitSafeArea();
    }

    void BuildScreens()
    {
        Home = Make<HomeScreen>("Home");
        Game = Make<GameScreen>("Game");
        Themes = Make<ThemesScreen>("Themes");
        Settings = Make<SettingsScreen>("Settings");
    }

    T Make<T>(string name) where T : UiScreen
    {
        var rt = Ui.Rect(name, Safe).Fill();
        var s = rt.gameObject.AddComponent<T>();
        s.Init();
        rt.gameObject.SetActive(false);
        return s;
    }

    void ApplyTheme()
    {
        var p = Theme.Current;
        Cam.backgroundColor = p.BgBottom;
        var tex = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < 64; y++) tex.SetPixel(0, y, Color.Lerp(p.BgBottom, p.BgTop, y / 63f));
        tex.Apply();
        if (_bg.sprite) { Destroy(_bg.sprite.texture); Destroy(_bg.sprite); }
        _bg.sprite = Sprite.Create(tex, new Rect(0, 0, 1, 64), new Vector2(0.5f, 0.5f), 1f);
        FitBackground();

        Board.TileSprite = Art.Get("tile");
        Board.PieceSprite = Art.Get("piece");
        Board.TargetSprite = Art.Get("target");
        Board.RingSprite = Art.Get("ring");
        Board.DotSprite = Art.Get("dot");
        Board.TraySprite = Art.Get("round");
        Board.TrayColor = p.Dark ? new Color(0f, 0f, 0f, 0.22f) : new Color(p.Text.r, p.Text.g, p.Text.b, 0.07f);
        Board.Glyphs = new[] { Art.Get("glyph0"), Art.Get("glyph1"), Art.Get("glyph2"), Art.Get("glyph3") };
        Board.ShowGlyphs = Prefs.Shapes;
        Board.FloorColor = p.Floor;
        Board.PieceColors = p.Pieces;
        Board.NeutralColor = p.Grey;
        Board.PadColor = p.Pad;
    }

    void FitBackground()
    {
        float h = Cam.orthographicSize * 2f, w = h * Cam.aspect;
        _bg.transform.localScale = new Vector3(w * 1.02f, h * 1.02f / 64f, 1f);
    }

    /// <summary>Theme picked: rebuild every screen in the new colours and stay on the current one.</summary>
    void OnThemeChanged()
    {
        var wasOn = Current;
        ApplyTheme();
        var oldHome = Home; var oldGame = Game; var oldThemes = Themes; var oldSettings = Settings;
        foreach (var s in new UiScreen[] { oldHome, oldGame, oldThemes, oldSettings }) { s.OnHide(); Destroy(s.gameObject); }
        BuildScreens();
        UiScreen next = wasOn == oldThemes ? Themes : wasOn == oldSettings ? (UiScreen)Settings : Home;
        Current = null;
        Show(next, instant: true);
    }

    public void Show(UiScreen next, bool instant = false)
    {
        if (next == Current || _switching) return;
        StartCoroutine(Switch(next, instant));
    }

    IEnumerator Switch(UiScreen next, bool instant)
    {
        _switching = true;
        var prev = Current;
        Current = next;
        if (prev != null)
        {
            prev.Group.interactable = false;
            prev.OnHide();
            if (!instant) yield return Ui.Fade(prev.Group, 0f, 0.14f);
            prev.gameObject.SetActive(false);
        }
        next.gameObject.SetActive(true);
        next.Group.interactable = true;
        next.Group.alpha = instant ? 1f : 0f;
        next.OnShow();
        _switching = false;
        if (!instant)
        {
            var rt = next.Root;
            StartCoroutine(Ui.Move(rt, new Vector2(0f, -40f), Vector2.zero, 0.25f));
            yield return Ui.Fade(next.Group, 1f, 0.2f);
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape) && !_switching && Current != null)
        {
            if (Current == Home) Application.Quit();
            else Current.OnBack();
        }
        if (Screen.safeArea != _lastSafe || Screen.width != _lastSize.x || Screen.height != _lastSize.y)
        {
            FitSafeArea();
            FitBackground();
        }
    }

    void FitSafeArea()
    {
        _lastSafe = Screen.safeArea;
        _lastSize = new Vector2Int(Screen.width, Screen.height);
        // clamp: the editor can report a safe area from another device profile, wider than the screen
        var s = Screen.safeArea;
        var sa = Rect.MinMaxRect(Mathf.Max(0f, s.xMin), Mathf.Max(0f, s.yMin), Mathf.Min(Screen.width, s.xMax), Mathf.Min(Screen.height, s.yMax));
        if (sa.width < 1f || sa.height < 1f) sa = new Rect(0f, 0f, Screen.width, Screen.height);
        Safe.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
        Safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
        Safe.offsetMin = Safe.offsetMax = Vector2.zero;
    }

    /// <summary>World-space rect covered by a UI rect (the canvas and the board share one orthographic camera).</summary>
    public Rect WorldRect(RectTransform rt)
    {
        Canvas.ForceUpdateCanvases();
        var c = new Vector3[4];
        rt.GetWorldCorners(c);
        return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
    }

    public void OpenUrl(string url) => Application.OpenURL(url);
}

/// <summary>Player settings (PlayerPrefs keys kept from the original game where they existed).</summary>
public static class Prefs
{
    public static bool Sound { get => PlayerPrefs.GetInt("sound", 1) == 1; set { PlayerPrefs.SetInt("sound", value ? 1 : 0); PlayerPrefs.Save(); } }
    public static bool Vibration
    {
        get => PlayerPrefs.GetInt("vibration", 1) == 1;
        set { PlayerPrefs.SetInt("vibration", value ? 1 : 0); PlayerPrefs.Save(); Haptics.Enabled = value; }
    }
    public static bool Shapes { get => PlayerPrefs.GetInt("shapes", 0) == 1; set { PlayerPrefs.SetInt("shapes", value ? 1 : 0); PlayerPrefs.Save(); } }
    public static int Level { get => Mathf.Max(1, PlayerPrefs.GetInt("level", 1)); set { PlayerPrefs.SetInt("level", value); PlayerPrefs.Save(); } }
}
