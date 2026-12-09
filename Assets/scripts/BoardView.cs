using System;
using System.Collections;
using System.Collections.Generic;
using Slide.Core;
using UnityEngine;

/// <summary>
/// Draws a <see cref="Board"/> with sprites and makes it feel good: eased slides with streaks,
/// squash and chips on impact, ring bursts on targets, a board that reacts (shake, bump, nudge),
/// and staggered intro/outro/win sequences. Holds no game rules.
/// </summary>
public class BoardView : MonoBehaviour
{
    public Sprite TileSprite, TargetSprite;
    /// <summary>Optional: a block sprite for pieces (falls back to the tile), a ring for bursts, a dot for pads.</summary>
    public Sprite PieceSprite, RingSprite, DotSprite;
    /// <summary>Colour-blind assist: one shape per piece colour, drawn on pieces and their targets.</summary>
    public Sprite[] Glyphs;
    public bool ShowGlyphs;
    /// <summary>Optional 9-sliced rounded sprite drawn behind the whole board.</summary>
    public Sprite TraySprite;
    public Color TrayColor = new Color(0f, 0f, 0f, 0.06f);
    public Color FloorColor = new Color32(211, 204, 198, 255);
    public Color[] PieceColors;
    /// <summary>Grey blocks: no home, they just get in the way.</summary>
    public Color NeutralColor = new Color32(120, 116, 124, 255);
    /// <summary>Stop pads: a dot set into the floor.</summary>
    public Color PadColor = new Color32(150, 142, 136, 255);

    [Header("Timing")]
    public float SecondsPerCell = 0.035f, MinSlide = 0.08f, MaxSlide = 0.26f;
    [Header("Feel")]
    [Range(0f, 1f)] public float ShakeStrength = 1f;

    // sorting orders
    const int OrderTray = -1, OrderFloor = 0, OrderPad = 1, OrderTarget = 2, OrderTargetGlyph = 3, OrderTrail = 3, OrderPiece = 4, OrderGlyph = 5, OrderFx = 6;
    const float Fill = 0.9f, PadFill = 0.3f;

    Sprite Block => PieceSprite ? PieceSprite : TileSprite;
    Sprite Burst => RingSprite ? RingSprite : TargetSprite;

    public bool Animating => _running > 0;
    public float CellSize { get; private set; }

    /// <summary>A sliding piece stopped. Args: piece, cells travelled, landing order within this move (0-based).</summary>
    public event Action<int, int, int> PieceLanded;

    Board _board;
    Transform _content;
    Transform[] _pieces = new Transform[0];
    SpriteRenderer[] _pieceRenderers = new SpriteRenderer[0];
    SpriteRenderer[] _targets = new SpriteRenderer[0];
    readonly List<SpriteRenderer> _tiles = new List<SpriteRenderer>();
    readonly List<int> _tileCells = new List<int>();
    readonly List<SpriteRenderer> _pads = new List<SpriteRenderer>();
    SpriteRenderer _tray;
    float _trayScale = 1f;
    readonly List<GameObject> _spawned = new List<GameObject>();
    readonly List<SpriteRenderer> _trails = new List<SpriteRenderer>();
    int _running, _landedThisMove;
    float _spriteWorld = 1f;
    Vector3 _home;

    // board offsets: combined every frame
    Vector3 _nudge, _bump;
    float _trauma;
    float _seed;

    void Awake()
    {
        _content = new GameObject("content").transform;
        _content.SetParent(transform, false);
        _seed = UnityEngine.Random.value * 100f;
    }

    // ------------------------------------------------------------------ building

    public void Build(Board board, int[] state, Rect worldArea, bool intro = true)
    {
        Clear();
        StopAllCoroutines();
        _running = 0;
        _nudge = _bump = Vector3.zero;
        _trauma = 0f;
        _board = board;

        CellSize = Mathf.Min(worldArea.width / board.Width, worldArea.height / board.Height);
        _spriteWorld = TileSprite.bounds.size.x;
        _home = new Vector3(worldArea.center.x, worldArea.center.y, 0f);
        transform.position = _home;

        if (TraySprite)
        {
            _tray = Spawn("tray", TraySprite, TrayColor, OrderTray, Vector3.zero, 1f);
            _tray.drawMode = SpriteDrawMode.Sliced;
            // corner radius = 0.3 cells: the sliced corner is a fixed world size, so scale the renderer instead
            _trayScale = 0.3f * CellSize / (TraySprite.border.x * 48f / 56f / TraySprite.pixelsPerUnit);
            float pad = CellSize * 0.2f;
            _tray.size = new Vector2(board.Width * CellSize + pad * 2f, board.Height * CellSize + pad * 2f) / _trayScale;
            ScaleTray(1f);
        }

        for (int c = 0; c < board.CellCount; c++)
        {
            if (board.Wall[c]) continue;
            var tile = Spawn("tile", TileSprite, FloorColor, OrderFloor, CellPos(c), Fill);
            _tiles.Add(tile);
            _tileCells.Add(c);
            if (board.IsStop(c))
            {
                var pad = DotSprite
                    ? Spawn("pad", DotSprite, PadColor, OrderPad, CellPos(c), PadFill)
                    : Spawn("pad", TileSprite, PadColor, OrderPad, CellPos(c), PadFill);
                if (!DotSprite) pad.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                _pads.Add(pad);
            }
        }

        // grey blocks have no target; keep the array indexed by piece with null holes
        _targets = new SpriteRenderer[board.PieceCount];
        for (int i = 0; i < board.PieceCount; i++)
            if (!board.IsNeutral(i))
            {
                _targets[i] = Spawn("target " + i, TargetSprite, ColorFor(i), OrderTarget, CellPos(board.Targets[i]), Fill);
                AddGlyph(_targets[i], i, WithAlpha(ColorFor(i), 0.7f), OrderTargetGlyph);
            }

        _pieces = new Transform[board.PieceCount];
        _pieceRenderers = new SpriteRenderer[board.PieceCount];
        for (int i = 0; i < board.PieceCount; i++)
        {
            var sr = Spawn("piece " + i, Block, ColorFor(i), OrderPiece, CellPos(state[i]), Fill);
            if (!board.IsNeutral(i)) AddGlyph(sr, i, Color.Lerp(ColorFor(i), Color.black, 0.35f), OrderGlyph, 0.045f);
            _pieceRenderers[i] = sr;
            _pieces[i] = sr.transform;
        }

        if (intro) StartCoroutine(Intro());
    }

    void AddGlyph(SpriteRenderer parent, int piece, Color color, int order, float lift = 0f)
    {
        if (!ShowGlyphs || Glyphs == null || Glyphs.Length == 0) return;
        var go = new GameObject("glyph");
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = new Vector3(0f, lift * _spriteWorld, 0f);
        go.transform.localScale = Vector3.one * 0.75f;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Glyphs[piece % Glyphs.Length];
        sr.color = color;
        sr.sortingOrder = order;
    }

    public void Clear()
    {
        foreach (var go in _spawned) if (go) Destroy(go);
        _spawned.Clear();
        _trails.Clear();
        _tiles.Clear();
        _tileCells.Clear();
        _pads.Clear();
        _tray = null;
        foreach (var f in _fx) if (f.Sr) Destroy(f.Sr.gameObject);
        _fx.Clear();
        _pieces = new Transform[0];
        _pieceRenderers = new SpriteRenderer[0];
        _targets = new SpriteRenderer[0];
    }

    public Color ColorFor(int piece)
    {
        if (_board != null && piece < _board.PieceCount && _board.IsNeutral(piece)) return NeutralColor;
        return PieceColors != null && PieceColors.Length > 0 ? PieceColors[piece % PieceColors.Length] : Color.white;
    }

    float PadScale => CellSize * PadFill / _spriteWorld;

    /// <summary>Scales every pad by k (1 = resting size).</summary>
    void ScalePads(float k) { foreach (var p in _pads) if (p) p.transform.localScale = Vector3.one * PadScale * k; }

    void ScaleTray(float k) { if (_tray) _tray.transform.localScale = new Vector3(k, k, 1f) * _trayScale; }

    /// <summary>Scales every target by k. Grey blocks leave holes in the array.</summary>
    void ScaleTargets(float k) { foreach (var t in _targets) if (t) t.transform.localScale = Vector3.one * BaseScale * k; }

    public Vector3 CellPos(int cell)
    {
        float x = (_board.X(cell) - (_board.Width - 1) * 0.5f) * CellSize;
        float y = ((_board.Height - 1) * 0.5f - _board.Y(cell)) * CellSize; // row 0 is the top
        return new Vector3(x, y, 0f);
    }

    float BaseScale => CellSize * Fill / _spriteWorld;

    SpriteRenderer Spawn(string name, Sprite sprite, Color color, int order, Vector3 localPos, float fill)
    {
        var go = new GameObject(name);
        go.transform.SetParent(_content, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = Vector3.one * (CellSize * fill / _spriteWorld);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        _spawned.Add(go);
        return sr;
    }

    // ------------------------------------------------------------------ moves

    public void AnimateMove(int[] from, int[] to, Dir dir)
    {
        _landedThisMove = 0;
        Vector3 v = new Vector3(dir.Dx(), -dir.Dy(), 0f);
        for (int i = 0; i < _pieces.Length; i++)
        {
            if (from[i] == to[i]) continue;
            int cells = Mathf.Abs(_board.X(from[i]) - _board.X(to[i])) + Mathf.Abs(_board.Y(from[i]) - _board.Y(to[i]));
            float dur = Mathf.Min(MaxSlide, MinSlide + SecondsPerCell * cells);
            StartCoroutine(Slide(i, CellPos(to[i]), dur, v, cells));
        }
    }

    /// <summary>Snaps every piece to a state (restart / undo), with a short glide.</summary>
    public void ShowState(int[] state, float glide = 0.12f)
    {
        StopAllCoroutines();
        KillAllTrails();
        _running = 0;
        _nudge = _bump = Vector3.zero;
        for (int i = 0; i < _pieces.Length; i++)
        {
            _pieces[i].localScale = Vector3.one * BaseScale;
            if (glide <= 0f) _pieces[i].localPosition = CellPos(state[i]);
            else StartCoroutine(Glide(_pieces[i], CellPos(state[i]), glide));
        }
        ScaleTargets(1f);
    }

    /// <summary>Nothing could move: the board leans that way and springs back.</summary>
    public void Bump(Dir dir) => StartCoroutine(BumpRoutine(new Vector3(dir.Dx(), -dir.Dy(), 0f)));

    /// <summary>Hint: the whole board leans toward the suggested direction twice.</summary>
    public void Nudge(Dir dir) => StartCoroutine(NudgeRoutine(new Vector3(dir.Dx(), -dir.Dy(), 0f)));

    public void AddShake(float amount) => _trauma = Mathf.Min(1f, _trauma + amount * ShakeStrength);

    /// <summary>A piece reached its own target: bounce + ring burst.</summary>
    public void LockIn(int piece)
    {
        StartCoroutine(Pop(_pieces[piece], 1.14f, 0.18f));
        Ring(_pieces[piece].localPosition, ColorFor(piece), 1f, 1.6f, 0.35f);
    }

    // ------------------------------------------------------------------ sequences

    IEnumerator Intro()
    {
        _running++;
        float maxDist = MaxDistFromCenter();
        // hide everything, then grow tiles outward from the centre
        foreach (var t in _tiles) t.transform.localScale = Vector3.zero;
        ScaleTargets(0f);
        ScalePads(0f);
        foreach (var p in _pieces) p.localScale = Vector3.zero;
        ScaleTray(0f);

        const float spread = 0.28f, grow = 0.22f;
        float t0 = 0f;
        while (t0 < spread + grow + 0.25f)
        {
            t0 += Time.deltaTime;
            for (int i = 0; i < _tiles.Count; i++)
            {
                float delay = spread * DistFromCenter(_tileCells[i]) / maxDist;
                _tiles[i].transform.localScale = Vector3.one * BaseScale * BackOut(Mathf.Clamp01((t0 - delay) / grow));
            }
            ScaleTray(BackOut(Mathf.Clamp01(t0 / (grow + 0.1f))));
            float tp = Mathf.Clamp01((t0 - spread) / grow);
            ScaleTargets(BackOut(tp));
            ScalePads(BackOut(tp));
            for (int i = 0; i < _pieces.Length; i++)
                _pieces[i].localScale = Vector3.one * BaseScale * BackOut(Mathf.Clamp01((t0 - spread - 0.05f - 0.06f * i) / grow));
            yield return null;
        }
        foreach (var t in _tiles) t.transform.localScale = Vector3.one * BaseScale;
        ScaleTargets(1f);
        ScalePads(1f);
        ScaleTray(1f);
        foreach (var p in _pieces) p.localScale = Vector3.one * BaseScale;
        _running--;
    }

    /// <summary>Folds the board away (tiles shrink toward the centre). Returns its duration.</summary>
    public float PlayOutro()
    {
        StopAllCoroutines();
        _running = 0;
        StartCoroutine(Outro());
        return 0.38f;
    }

    IEnumerator Outro()
    {
        _running++;
        float maxDist = MaxDistFromCenter();
        const float spread = 0.18f, shrink = 0.2f;
        for (float t0 = 0f; t0 < spread + shrink; t0 += Time.deltaTime)
        {
            for (int i = 0; i < _tiles.Count; i++)
            {
                float delay = spread * (1f - DistFromCenter(_tileCells[i]) / maxDist);
                float k = Mathf.Clamp01((t0 - delay) / shrink);
                _tiles[i].transform.localScale = Vector3.one * BaseScale * (1f - k * k);
            }
            float kp = Mathf.Clamp01(t0 / shrink);
            foreach (var p in _pieces) p.localScale = Vector3.one * BaseScale * (1f - kp * kp);
            ScaleTargets(1f - kp * kp);
            ScalePads(1f - kp * kp);
            float kt = Mathf.Clamp01((t0 - spread * 0.5f) / shrink);
            ScaleTray(1f - kt * kt);
            yield return null;
        }
        Clear();
        _running--;
    }

    /// <summary>Win: pieces pop in turn, then a wave rolls across the floor. Calls back per pop. Returns duration.</summary>
    public float Celebrate(Action<int> onPop)
    {
        StartCoroutine(CelebrateRoutine(onPop));
        return 0.16f * _board.ColoredCount + 0.55f;
    }

    IEnumerator CelebrateRoutine(Action<int> onPop)
    {
        for (int i = 0; i < _pieces.Length; i++)
        {
            if (_board.IsNeutral(i)) continue;
            onPop?.Invoke(i);
            StartCoroutine(Pop(_pieces[i], 1.22f, 0.22f));
            Ring(_pieces[i].localPosition, ColorFor(i), 1f, 2.3f, 0.5f);
            Chips(_pieces[i].localPosition, Vector3.up, ColorFor(i), 10, 360f);
            yield return new WaitForSeconds(0.16f);
        }
        // floor wave from the centre outwards
        float maxDist = MaxDistFromCenter();
        const float spread = 0.32f, bump = 0.22f;
        for (float t0 = 0f; t0 < spread + bump; t0 += Time.deltaTime)
        {
            for (int i = 0; i < _tiles.Count; i++)
            {
                float k = Mathf.Clamp01((t0 - spread * DistFromCenter(_tileCells[i]) / maxDist) / bump);
                _tiles[i].transform.localScale = Vector3.one * BaseScale * (1f + 0.12f * Mathf.Sin(k * Mathf.PI));
            }
            yield return null;
        }
        foreach (var t in _tiles) t.transform.localScale = Vector3.one * BaseScale;
    }

    float DistFromCenter(int cell)
    {
        float cx = (_board.Width - 1) * 0.5f, cy = (_board.Height - 1) * 0.5f;
        return Mathf.Sqrt((_board.X(cell) - cx) * (_board.X(cell) - cx) + (_board.Y(cell) - cy) * (_board.Y(cell) - cy));
    }

    float MaxDistFromCenter() => Mathf.Max(0.01f, Mathf.Sqrt(Sq((_board.Width - 1) * 0.5f) + Sq((_board.Height - 1) * 0.5f)));
    static float Sq(float v) => v * v;

    static float BackOut(float k)
    {
        const float s = 1.70158f;
        k -= 1f;
        return k * k * ((s + 1f) * k + s) + 1f;
    }

    // ------------------------------------------------------------------ coroutines

    IEnumerator Slide(int i, Vector3 target, float duration, Vector3 dir, int cells)
    {
        _running++;
        var t = _pieces[i];
        Vector3 start = t.localPosition;
        float baseScale = BaseScale;
        Vector3 stretch = new Vector3(1f + 0.10f * Mathf.Abs(dir.x) - 0.06f * Mathf.Abs(dir.y),
                                      1f + 0.10f * Mathf.Abs(dir.y) - 0.06f * Mathf.Abs(dir.x), 1f);

        // streak: a translucent copy stretched between where the piece left and where it is now
        var trail = Spawn("trail", TileSprite, WithAlpha(ColorFor(i), 0.3f), OrderTrail, start, Fill);
        _trails.Add(trail);
        float thick = 0.55f;

        for (float e = 0f; e < duration; e += Time.deltaTime)
        {
            float k = e / duration;
            float eased = k * k * (3f - 2f * k) * 0.35f + (1f - (1f - k) * (1f - k) * (1f - k)) * 0.65f;
            t.localPosition = Vector3.LerpUnclamped(start, target, eased);
            t.localScale = Vector3.Lerp(stretch, Vector3.one, k) * baseScale;
            SetTrail(trail, start, t.localPosition, dir, thick, 0.35f);
            yield return null;
        }
        t.localPosition = target;
        _running--;

        int order = _landedThisMove++;
        PieceLanded?.Invoke(i, cells, order);
        Dust(target + dir * CellSize * 0.42f, dir, ColorFor(i), cells);
        AddShake(Mathf.Clamp(0.06f + 0.035f * cells, 0f, 0.22f));
        StartCoroutine(FadeTrail(trail, start, target, dir, thick));

        Vector3 squash = new Vector3(1f - 0.16f * Mathf.Abs(dir.x) + 0.08f * Mathf.Abs(dir.y),
                                     1f - 0.16f * Mathf.Abs(dir.y) + 0.08f * Mathf.Abs(dir.x), 1f);
        const float back = 0.14f;
        for (float e = 0f; e < back; e += Time.deltaTime)
        {
            float k = e / back;
            t.localScale = Vector3.LerpUnclamped(squash, Vector3.one, ElasticOut(k)) * baseScale;
            yield return null;
        }
        t.localScale = Vector3.one * baseScale;
    }

    void SetTrail(SpriteRenderer trail, Vector3 from, Vector3 to, Vector3 dir, float thick, float alpha)
    {
        if (!trail) return;
        Vector3 back = to - dir * CellSize * 0.3f; // keep the streak behind the piece's body
        float len = Mathf.Max(0f, Vector3.Dot(back - from, dir));
        trail.transform.localPosition = (from + back) * 0.5f;
        float along = (len + CellSize * Fill * 0.4f) / _spriteWorld;
        float across = CellSize * Fill * thick / _spriteWorld;
        trail.transform.localScale = new Vector3(Mathf.Abs(dir.x) > 0 ? along : across, Mathf.Abs(dir.y) > 0 ? along : across, 1f);
        var c = trail.color; c.a = alpha; trail.color = c;
    }

    IEnumerator FadeTrail(SpriteRenderer trail, Vector3 from, Vector3 to, Vector3 dir, float thick)
    {
        const float dur = 0.16f;
        for (float e = 0f; e < dur; e += Time.deltaTime)
        {
            float k = e / dur;
            // the tail catches up to the piece while fading
            SetTrail(trail, Vector3.Lerp(from, to, k), to, dir, thick * (1f - 0.4f * k), 0.35f * (1f - k));
            yield return null;
        }
        KillTrail(trail);
    }

    void KillTrail(SpriteRenderer trail)
    {
        _trails.Remove(trail);
        if (trail) { _spawned.Remove(trail.gameObject); Destroy(trail.gameObject); }
    }

    void KillAllTrails()
    {
        for (int i = _trails.Count - 1; i >= 0; i--) KillTrail(_trails[i]);
    }

    static float ElasticOut(float k) => k >= 1f ? 1f : Mathf.Pow(2f, -10f * k) * Mathf.Sin((k * 10f - 0.75f) * (2f * Mathf.PI / 3f)) + 1f;

    IEnumerator Glide(Transform t, Vector3 target, float duration)
    {
        _running++;
        Vector3 start = t.localPosition;
        for (float e = 0f; e < duration; e += Time.deltaTime)
        {
            float k = e / duration;
            t.localPosition = Vector3.Lerp(start, target, 1f - (1f - k) * (1f - k));
            yield return null;
        }
        t.localPosition = target;
        _running--;
    }

    IEnumerator NudgeRoutine(Vector3 dir)
    {
        float amp = CellSize * 0.18f;
        for (int rep = 0; rep < 2; rep++)
        {
            const float dur = 0.22f;
            for (float e = 0f; e < dur; e += Time.deltaTime)
            {
                _nudge = dir * amp * Mathf.Sin(e / dur * Mathf.PI);
                yield return null;
            }
        }
        _nudge = Vector3.zero;
    }

    IEnumerator BumpRoutine(Vector3 dir)
    {
        float amp = CellSize * 0.07f;
        const float dur = 0.16f;
        for (float e = 0f; e < dur; e += Time.deltaTime)
        {
            float k = e / dur;
            _bump = dir * amp * Mathf.Sin(k * Mathf.PI) * (1f - k * 0.5f);
            yield return null;
        }
        _bump = Vector3.zero;
    }

    IEnumerator Pop(Transform t, float peak, float duration)
    {
        float baseScale = BaseScale;
        for (float e = 0f; e < duration; e += Time.deltaTime)
        {
            float k = e / duration;
            if (t) t.localScale = Vector3.one * baseScale * (1f + (peak - 1f) * Mathf.Sin(k * Mathf.PI));
            yield return null;
        }
        if (t) t.localScale = Vector3.one * baseScale;
    }

    // ------------------------------------------------------------------ fx particles

    struct Fx
    {
        public SpriteRenderer Sr;
        public Vector3 Vel;
        public float Life, MaxLife, Scale0, Scale1, Alpha0, Spin, Drag;
        public Vector2 Aspect; // non-zero: stretch x/y by these factors (for flat shapes)
    }
    readonly List<Fx> _fx = new List<Fx>();

    /// <summary>Small square chips thrown back from an impact.</summary>
    void Chips(Vector3 pos, Vector3 away, Color color, int count, float spreadDeg)
    {
        float baseAngle = Mathf.Atan2(away.y, away.x) * Mathf.Rad2Deg;
        for (int n = 0; n < count; n++)
        {
            float a = (baseAngle + UnityEngine.Random.Range(-spreadDeg, spreadDeg) * 0.5f) * Mathf.Deg2Rad;
            float speed = CellSize * UnityEngine.Random.Range(1.6f, 3.4f);
            var sr = Spawn("chip", TileSprite, Color.Lerp(color, Color.white, 0.25f), OrderFx, pos, UnityEngine.Random.Range(0.08f, 0.15f));
            _spawned.Remove(sr.gameObject);
            _fx.Add(new Fx
            {
                Sr = sr, Vel = new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * speed,
                Life = 0f, MaxLife = UnityEngine.Random.Range(0.25f, 0.4f),
                Scale0 = sr.transform.localScale.x, Scale1 = 0f, Alpha0 = 1f,
                Spin = UnityEngine.Random.Range(-540f, 540f), Drag = 6f
            });
        }
    }

    /// <summary>Wall impact: one soft flattened smear on the contact face that widens along the wall and fades
    /// fast. Drawn under the piece, so only its edges show: reads as a soft thud, not debris.</summary>
    void Dust(Vector3 pos, Vector3 dir, Color color, int cells)
    {
        var sprite = DotSprite != null ? DotSprite : TileSprite;
        float power = Mathf.Clamp01(0.4f + 0.15f * cells);
        var sr = Spawn("impact", sprite, Color.Lerp(color, Color.white, 0.5f), OrderTrail, pos + dir * CellSize * 0.04f, 1f);
        _spawned.Remove(sr.gameObject);
        float s0 = sr.transform.localScale.x;
        bool horizontalWall = Mathf.Abs(dir.y) > 0f; // moving up/down: the wall runs left-right
        var fx = new Fx
        {
            Sr = sr, Vel = Vector3.zero,
            Life = 0f, MaxLife = 0.22f,
            Scale0 = s0 * 0.75f, Scale1 = s0 * (1.05f + 0.15f * power),
            Aspect = horizontalWall ? new Vector2(1f, 0.16f) : new Vector2(0.16f, 1f),
            Alpha0 = 0.3f * power, Spin = 0f, Drag = 0f
        };
        // apply the first frame's look now: Update only runs next frame, and a full-size opaque dot would flash
        sr.transform.localScale = new Vector3(fx.Aspect.x * fx.Scale0, fx.Aspect.y * fx.Scale0, 1f);
        sr.color = WithAlpha(sr.color, fx.Alpha0);
        _fx.Add(fx);
    }

    /// <summary>An outline that grows and fades.</summary>
    void Ring(Vector3 pos, Color color, float from, float to, float duration)
    {
        var sr = Spawn("ring", Burst, color, OrderFx, pos, Fill);
        _spawned.Remove(sr.gameObject);
        float s = sr.transform.localScale.x;
        _fx.Add(new Fx { Sr = sr, Vel = Vector3.zero, Life = 0f, MaxLife = duration, Scale0 = s * from, Scale1 = s * to, Alpha0 = 0.9f, Spin = 0f, Drag = 0f });
    }

    static Color WithAlpha(Color c, float a) { c.a = a; return c; }

    void Update()
    {
        for (int i = _fx.Count - 1; i >= 0; i--)
        {
            var f = _fx[i];
            f.Life += Time.deltaTime;
            if (f.Sr == null || f.Life >= f.MaxLife)
            {
                if (f.Sr) Destroy(f.Sr.gameObject);
                _fx.RemoveAt(i);
                continue;
            }
            float k = f.Life / f.MaxLife;
            f.Vel *= Mathf.Exp(-f.Drag * Time.deltaTime);
            f.Sr.transform.localPosition += f.Vel * Time.deltaTime;
            f.Sr.transform.Rotate(0f, 0f, f.Spin * Time.deltaTime);
            float ease = 1f - (1f - k) * (1f - k);
            float sc = Mathf.Lerp(f.Scale0, f.Scale1, ease);
            f.Sr.transform.localScale = f.Aspect == Vector2.zero ? Vector3.one * sc : new Vector3(f.Aspect.x * sc, f.Aspect.y * sc, 1f);
            var c = f.Sr.color; c.a = f.Alpha0 * (1f - k); f.Sr.color = c;
            _fx[i] = f;
        }
    }

    void LateUpdate()
    {
        _trauma = Mathf.Max(0f, _trauma - Time.deltaTime * 2.2f);
        float shake = _trauma * _trauma * CellSize * 0.22f;
        float tm = Time.time * 32f;
        Vector3 shakeOffset = new Vector3(Mathf.PerlinNoise(_seed, tm) - 0.5f, Mathf.PerlinNoise(_seed + 7f, tm) - 0.5f, 0f) * 2f * shake;
        if (_content) _content.localPosition = _nudge + _bump + shakeOffset;
    }
}
