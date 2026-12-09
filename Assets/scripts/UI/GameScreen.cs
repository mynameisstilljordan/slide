using System;
using System.Collections;
using System.Collections.Generic;
using Slide.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Playing a level or the daily: swipes become tilts, undo history, solver hints, live star meter,
/// and the win card. Rules live in Slide.Core; drawing lives in <see cref="BoardView"/>.
/// </summary>
public class GameScreen : UiScreen
{
    enum State { Ingame, Won, Replay }

    // UI
    TMP_Text _label, _number, _moves, _status;
    Image _parBadge, _parIcon;
    TMP_Text _parText;
    RectTransform _slot, _restart, _undoBtn, _hintBtn;
    GameObject _hintAd;
    CanvasGroup _win;
    RectTransform _card;
    TMP_Text _winTitle, _winStats, _winNote;
    Image _winBadge, _winBadgeIcon;
    Button _primary;
    TMP_Text _primaryLabel;
    Image _primaryIcon;
    ParticleSystem _confetti;

    // game
    State _state;
    Level _level;
    Board _board;
    int[] _current;
    readonly List<int[]> _history = new List<int[]>();
    Dir? _buffered;
    bool _stuck, _daily, _busy;
    int _hintsUsed;
    bool _lastPerfect;
    int? _replayLevel; // RETRY: play this level number again instead of the current one
    string _tip, _hintText;
    DateTime _dailyDate;
    float _idle;

    // swipe
    Vector2 _touchStart;
    bool _touchActive, _touchConsumed;
    float _swipeThreshold;

    BoardView View => App.I.Board;

    // ------------------------------------------------------------------ build

    protected override void Build()
    {
        var p = Theme.Current;
        float dpi = Screen.dpi > 0 ? Screen.dpi : 320f;
        _swipeThreshold = Mathf.Clamp(dpi * 0.16f, Screen.height * 0.02f, Screen.height * 0.06f);

        Ui.IconButton(Root, "back", 124f, p.Card, p.Text, () => OnBack())
            .GetComponent<RectTransform>().At(new Vector2(0f, 1f), new Vector2(110f, -110f), Vector2.one * 124f);
        _restart = Ui.IconButton(Root, "restart", 124f, p.Card, p.Text, Restart).GetComponent<RectTransform>()
            .At(new Vector2(1f, 1f), new Vector2(-110f, -110f), Vector2.one * 124f);

        _label = Ui.Text(Root, "LEVEL", 36f, Art.Bold, p.TextDim);
        _label.characterSpacing = 10f;
        _label.rectTransform.At(new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(500f, 50f));
        _number = Ui.Text(Root, "1", 112f, Art.Black, p.Text);
        _number.rectTransform.At(new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(600f, 130f));

        // par badge: lit while a perfect solve (par moves, no hint) is still possible
        _parBadge = Ui.Panel(Root, "Par", p.Accent, 36f);
        _parBadge.rectTransform.At(new Vector2(0.5f, 1f), new Vector2(0f, -268f), new Vector2(230f, 72f));
        _parIcon = Ui.Image(_parBadge.rectTransform, "Star", Art.Icon("star"), p.AccentText);
        _parIcon.rectTransform.At(new Vector2(0f, 0.5f), new Vector2(46f, 2f), new Vector2(42f, 42f));
        _parText = Ui.Text(_parBadge.rectTransform, "PAR 7", 38f, Art.Black, p.AccentText, TextAlignmentOptions.Left);
        _parText.rectTransform.At(new Vector2(0f, 0.5f), new Vector2(80f, 0f), new Vector2(150f, 60f), new Vector2(0f, 0.5f));
        _moves = Ui.Text(Root, "", 38f, Art.Bold, p.TextDim);
        _moves.rectTransform.At(new Vector2(0.5f, 1f), new Vector2(0f, -345f), new Vector2(800f, 50f));

        _slot = Ui.Rect("Board Slot", Root);
        _slot.anchorMin = Vector2.zero; _slot.anchorMax = Vector2.one;
        _slot.offsetMin = new Vector2(80f, 470f); _slot.offsetMax = new Vector2(-80f, -400f);

        _status = Ui.Text(Root, "", 44f, Art.Bold, p.Text);
        _status.lineSpacing = -8f;
        _status.rectTransform.At(new Vector2(0.5f, 0f), new Vector2(0f, 385f), new Vector2(1000f, 130f));

        _undoBtn = Ui.IconButton(Root, "undo", 150f, p.Card, p.Text, Undo, "UNDO", p.TextDim)
            .GetComponent<RectTransform>().At(new Vector2(0.5f, 0f), new Vector2(-200f, 190f), Vector2.one * 150f);
        _hintBtn = Ui.IconButton(Root, "hint", 150f, p.Card, p.Text, Hint, "HINT", p.TextDim)
            .GetComponent<RectTransform>().At(new Vector2(0.5f, 0f), new Vector2(200f, 190f), Vector2.one * 150f);
        // "AD" tag: after the first free hint, more hints come from a rewarded ad
        var tag = Ui.Panel(_hintBtn, "Ad Tag", p.Accent, 22f);
        tag.rectTransform.At(new Vector2(1f, 1f), new Vector2(-8f, -6f), new Vector2(76f, 44f));
        Ui.Text(tag.rectTransform, "AD", 26f, Art.Black, p.AccentText).rectTransform.Fill();
        _hintAd = tag.gameObject;
        _hintAd.SetActive(false);

        BuildWinCard(p);
        BuildConfetti(p);
    }

    void BuildWinCard(Palette p)
    {
        var overlay = Ui.Rect("Win", Root).Fill();
        // dim across the whole screen, not only the safe area
        var dim = Ui.Image(overlay, "Dim", null, new Color(0f, 0f, 0f, p.Dark ? 0.5f : 0.28f));
        dim.rectTransform.Fill(-400, -400, -400, -400);
        dim.raycastTarget = true; // blocks the board and HUD
        _win = overlay.gameObject.AddComponent<CanvasGroup>();

        _card = Ui.Rect("Card", overlay).At(new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(900f, 1020f));
        var sh = Ui.Image(_card, "Shadow", Art.Get("shadow"), p.Shadow, true);
        sh.rectTransform.Fill(-60, -80, -60, -40); sh.pixelsPerUnitMultiplier = 0.35f;
        Ui.Panel(_card, "Bg", p.Dark ? Color.Lerp(p.BgTop, Color.white, 0.1f) : p.Floor, 72f).rectTransform.Fill();

        _winTitle = Ui.Text(_card, "PERFECT!", 120f, Art.Black, p.Accent);
        _winTitle.rectTransform.At(new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(860f, 150f));
        _winBadge = Ui.Image(_card, "Badge", Art.Get("circle"), p.Accent);
        _winBadge.rectTransform.At(new Vector2(0.5f, 1f), new Vector2(0f, -305f), new Vector2(170f, 170f));
        _winBadgeIcon = Ui.Image(_winBadge.rectTransform, "Icon", Art.Icon("star"), p.AccentText);
        _winBadgeIcon.rectTransform.Fill(34, 36, 34, 32);
        _winStats = Ui.Text(_card, "", 48f, Art.Bold, p.Text);
        _winStats.rectTransform.At(new Vector2(0.5f, 1f), new Vector2(0f, -452f), new Vector2(860f, 60f));
        _winNote = Ui.Text(_card, "", 36f, Art.Bold, p.Accent);
        _winNote.rectTransform.At(new Vector2(0.5f, 1f), new Vector2(0f, -520f), new Vector2(860f, 50f));

        _primary = Ui.Pill(_card, "NEXT LEVEL", p.Accent, p.AccentText, OnPrimary, 60f, "play");
        _primary.GetComponent<RectTransform>().At(new Vector2(0.5f, 1f), new Vector2(0f, -680f), new Vector2(700f, 170f));
        _primaryLabel = _primary.GetComponentInChildren<TMP_Text>();
        _primaryIcon = _primary.transform.Find("Row/Icon").GetComponent<Image>();

        var secBg = p.Dark ? Color.Lerp(p.BgTop, Color.white, 0.18f) : Color.Lerp(p.Floor, p.Text, 0.08f);
        Ui.Pill(_card, "RETRY", secBg, p.Text, OnRetry, 34f, "restart", shadow: false)
            .GetComponent<RectTransform>().At(new Vector2(0.5f, 1f), new Vector2(-262f, -880f), new Vector2(240f, 120f));
        Ui.Pill(_card, "WATCH", secBg, p.Text, OnReplay, 34f, "play", shadow: false)
            .GetComponent<RectTransform>().At(new Vector2(0.5f, 1f), new Vector2(0f, -880f), new Vector2(240f, 120f));
        Ui.Pill(_card, "HOME", secBg, p.Text, () => App.I.Show(App.I.Home), 34f, "back", shadow: false)
            .GetComponent<RectTransform>().At(new Vector2(0.5f, 1f), new Vector2(262f, -880f), new Vector2(240f, 120f));

        overlay.gameObject.SetActive(false);
    }

    void BuildConfetti(Palette p)
    {
        var prefab = Resources.Load<ParticleSystem>("Confetti");
        if (prefab == null) return;
        _confetti = Instantiate(prefab, transform);
        var cam = App.I.Cam;
        _confetti.transform.position = new Vector3(0f, cam.orthographicSize + 0.5f, 0f);
        foreach (var r in _confetti.GetComponentsInChildren<ParticleSystemRenderer>()) r.sortingOrder = 20;
        int n = Mathf.Min(3, p.Pieces.Length) + 1;
        var keys = new GradientColorKey[n];
        for (int i = 0; i < n; i++) keys[i] = new GradientColorKey(i < n - 1 ? p.Pieces[i] : p.Floor, (i + 1f) / n);
        var g = new Gradient { mode = GradientMode.Fixed };
        g.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        var main = _confetti.main;
        main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
        main.playOnAwake = false;
        _confetti.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    // ------------------------------------------------------------------ lifecycle

    public override void OnShow()
    {
        _daily = GameSession.Mode == GameSession.PlayMode.Daily;
        View.PieceLanded += OnPieceLanded;
        Ads.ShowBanner(true);
        LayoutForBanner();
        StartCoroutine(LoadNextFrame());
    }

    IEnumerator LoadNextFrame()
    {
        yield return null; // layout first, so the board slot has its final size
        LoadLevel();
    }

    public override void OnHide()
    {
        View.PieceLanded -= OnPieceLanded;
        Ads.ShowBanner(false);
        StopAllCoroutines();
        _busy = false;
        if (_confetti) _confetti.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        View.Clear();
    }

    public override bool OnBack()
    {
        App.I.Show(App.I.Home);
        return true;
    }

    /// <summary>Lifts the bottom controls and board above the banner strip (nothing to lift once ads are removed).</summary>
    void LayoutForBanner()
    {
        var canvas = App.I.Canvas;
        float px = Ads.BannerReservePx;
        // full banner height plus a gap: whether the SDK puts it above the gesture bar or not, nothing overlaps
        float lift = px > 0f ? px / canvas.scaleFactor + 24f : 0f;
        _slot.offsetMin = new Vector2(80f, 470f + lift);
        _status.rectTransform.anchoredPosition = new Vector2(0f, 385f + lift);
        _undoBtn.anchoredPosition = new Vector2(-200f, 190f + lift);
        _hintBtn.anchoredPosition = new Vector2(200f, 190f + lift);
    }

    void LoadLevel()
    {
        if (_daily)
        {
            _dailyDate = DateTime.Now.Date;
            _level = LevelGenerator.Daily(_dailyDate);
        }
        else _level = LevelGenerator.Generate(_replayLevel ?? Prefs.Level);
        _replayLevel = null;
        _board = _level.Board;
        _current = _board.NewState();
        _history.Clear();
        _buffered = null;
        _stuck = false;
        _hintsUsed = 0;
        _hintText = null;
        _idle = 0f;
        _tip = TipFor(_level);
        _state = State.Ingame;
        _win.gameObject.SetActive(false);

        _label.text = _daily ? "DAILY" : "LEVEL";
        _number.text = _daily ? "#" + _level.Number : _level.Number.ToString();
        var area = App.I.WorldRect(_slot);
        float size = Mathf.Min(area.width, area.height);
        View.Build(_board, _current, new Rect(area.center.x - size / 2f, area.center.y - size / 2f, size, size));
        RefreshTexts();
    }

    static string TipFor(Level l)
    {
        if (l.Introduces == Mechanic.GreyBlocks) return "NEW: GREY BLOCKS\n<size=72%>THEY SLIDE TOO, BUT HAVE NO HOME</size>";
        if (l.Introduces == Mechanic.StopPads) return "NEW: STOP DOTS\n<size=72%>ANY BLOCK THAT SLIDES ONTO ONE STOPS</size>";
        if (GameSession.Mode == GameSession.PlayMode.Daily) return null;
        switch (l.Number)
        {
            case 1: return "SWIPE TO TILT\n<size=72%>SLIDE THE BLOCK INTO ITS OUTLINE</size>";
            case 2: return "PAR = FEWEST MOVES POSSIBLE\n<size=72%>MATCH IT FOR A PERFECT</size>";
            case 5: return "EVERY BLOCK MOVES AT ONCE\n<size=72%>THEY STOP AGAINST EACH OTHER</size>";
            default: return null;
        }
    }

    // ------------------------------------------------------------------ input

    void Update()
    {
        if (_state != State.Ingame || _level == null) return;
        ReadInput();
        if (_buffered.HasValue && !View.Animating)
        {
            var d = _buffered.Value;
            _buffered = null;
            Tilt(d);
        }
        // first levels: if the player hasn't moved yet, lean the board the right way now and then
        _idle += Time.deltaTime;
        if (!_daily && _level.Number <= 2 && _history.Count == 0 && _idle > 3f)
        {
            _idle = 0f;
            View.Nudge(_level.Solution[0]);
        }
    }

    void ReadInput()
    {
        if (Input.touchCount > 0)
        {
            var t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Began) { _touchStart = t.position; _touchActive = true; _touchConsumed = false; }
            else if (_touchActive && !_touchConsumed && (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Ended))
                TrySwipe(t.position);
            if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) _touchActive = false;
        }
#if UNITY_EDITOR || UNITY_STANDALONE || UNITY_WEBGL
        else
        {
            if (Input.GetMouseButtonDown(0)) { _touchStart = Input.mousePosition; _touchActive = true; _touchConsumed = false; }
            else if (_touchActive && !_touchConsumed && Input.GetMouseButton(0)) TrySwipe(Input.mousePosition);
            if (Input.GetMouseButtonUp(0)) _touchActive = false;
        }
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) Queue(Dir.Up);
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) Queue(Dir.Down);
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Queue(Dir.Left);
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Queue(Dir.Right);
        if (Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.Backspace)) Undo();
        if (Input.GetKeyDown(KeyCode.H)) Hint();
        if (Input.GetKeyDown(KeyCode.R)) Restart();
#endif
    }

    void TrySwipe(Vector2 pos)
    {
        Vector2 d = pos - _touchStart;
        if (d.magnitude < _swipeThreshold) return;
        _touchConsumed = true;
        if (Mathf.Abs(d.x) > Mathf.Abs(d.y)) Queue(d.x > 0 ? Dir.Right : Dir.Left);
        else Queue(d.y > 0 ? Dir.Up : Dir.Down);
    }

    void Queue(Dir d) => _buffered = d;

    // ------------------------------------------------------------------ moves

    /// <summary>Applies a tilt. Public so tooling can drive the game.</summary>
    public bool Tilt(Dir d)
    {
        if (_state != State.Ingame) return false;
        _idle = 0f;
        var next = new int[_current.Length];
        if (!_board.Move(_current, d, next))
        {
            View.Bump(d);
            SoundManager.PlayPitched("bump", 1f, 0.6f);
            Haptics.Play(HapticKind.Tick);
            return false;
        }
        _history.Add(_current);
        View.AnimateMove(_current, next, d);
        _current = next;
        _tip = null;
        _hintText = null;
        StartCoroutine(Ui.Punch(_moves.transform, 0.12f, 0.16f));

        if (_board.IsSolved(_current)) { _state = State.Won; StartCoroutine(WinAfterSlide()); }
        else UpdateStuck();
        RefreshTexts();
        return true;
    }

    void OnPieceLanded(int piece, int cells, int order)
    {
        float jitter = UnityEngine.Random.Range(-0.02f, 0.02f);
        SoundManager.PlayPitched("tap", 0.96f + 0.04f * order + jitter, 0.35f + 0.06f * Mathf.Min(cells, 4));
        if (order == 0) Haptics.Play(HapticKind.LightImpact);
        if (_board == null || _current == null || piece >= _current.Length) return;
        if (_current[piece] == _board.Targets[piece])
        {
            int filled = 0;
            for (int i = 0; i < _current.Length; i++) if (_current[i] == _board.Targets[i]) filled++;
            View.LockIn(piece);
            SoundManager.PlayPitched("lock", 1f + 0.12f * (filled - 1), 0.7f, 0.03f);
            Haptics.Play(HapticKind.MediumImpact);
        }
    }

    /// <summary>Tilts can't be reversed, so a board can become unsolvable: say so.</summary>
    void UpdateStuck()
    {
        bool was = _stuck;
        var r = Solver.Solve(_board, _current, maxStates: 60_000);
        _stuck = !r.Solvable && !r.Truncated;
        if (_stuck && !was) StartCoroutine(Ui.Punch(_restart, 0.25f, 0.3f));
    }

    public void Undo()
    {
        if (_state != State.Ingame || _history.Count == 0) return;
        _buffered = null;
        _current = _history[_history.Count - 1];
        _history.RemoveAt(_history.Count - 1);
        View.ShowState(_current);
        UpdateStuck();
        _hintText = null;
        SoundManager.PlayPitched("undo", 1f, 0.7f);
        RefreshTexts();
    }

    public void Restart()
    {
        if (_state != State.Ingame || _history.Count == 0) return;
        _buffered = null;
        _current = _board.NewState();
        _history.Clear();
        _stuck = false;
        _hintText = null;
        View.ShowState(_current, 0.18f);
        RefreshTexts();
    }

    /// <summary>First hint of a level is free; after that each one is a rewarded ad (free with Remove Ads).</summary>
    bool HintNeedsAd => _hintsUsed > 0 && !Ads.Removed && !_daily;

    public void Hint()
    {
        if (_state != State.Ingame || _busy) return;
        var r = Solver.Solve(_board, _current);
        if (!r.Solvable) { _stuck = true; RefreshTexts(); return; }
        if (HintNeedsAd)
        {
            _busy = true;
            Ads.ShowRewarded(ok =>
            {
                _busy = false;
                if (ok && _state == State.Ingame) GiveHint(r);
            });
            return;
        }
        GiveHint(r);
    }

    void GiveHint(SolveResult r)
    {
        _hintsUsed++;
        View.Nudge(r.Path[0]);
        _hintText = "SWIPE " + r.Path[0].ToString().ToUpperInvariant() + "\n<size=72%>" + r.Par + (r.Par == 1 ? " MOVE" : " MOVES") + " TO GO</size>";
        RefreshTexts();
    }

    void RefreshTexts()
    {
        int moves = _history.Count;
        var p = Theme.Current;
        _moves.text = moves + (moves == 1 ? " MOVE" : " MOVES");
        _parText.text = "PAR " + _level.Par;
        bool possible = PerfectPossible;
        var bg = possible ? p.Accent : new Color(p.Text.r, p.Text.g, p.Text.b, 0.12f);
        if (_parBadge.color != bg && !possible) StartCoroutine(Ui.Punch(_parBadge.transform, 0.18f, 0.25f));
        _parBadge.color = bg;
        _parIcon.color = _parText.color = possible ? p.AccentText : p.TextDim;
        _status.color = _stuck ? Theme.Current.Accent : Theme.Current.Text;
        _hintAd.SetActive(HintNeedsAd);
        _status.text = _stuck ? "STUCK!\n<size=72%>UNDO OR RESTART</size>"
            : _hintText ?? _tip ?? "";
    }

    /// <summary>Perfect = solved in par moves (the true optimum) without a hint.</summary>
    bool PerfectPossible => _history.Count <= _level.Par && _hintsUsed == 0;

    // ------------------------------------------------------------------ winning

    IEnumerator WinAfterSlide()
    {
        while (View.Animating) yield return null;
        yield return new WaitForSeconds(0.12f);
        if (_confetti) _confetti.Play();
        Haptics.Play(HapticKind.Success);
        float dur = View.Celebrate(i => SoundManager.PlayPitched("pop", 1f + 0.12f * i, 0.9f));
        yield return new WaitForSeconds(dur * 0.7f);
        Complete();
    }

    void Complete()
    {
        int moves = _history.Count;
        bool perfect = moves <= _level.Par && _hintsUsed == 0;
        _lastPerfect = perfect;
        var unlockedBefore = Theme.UnlockedNow();
        string note = "";
        if (_daily)
        {
            DailyProgress.Record(_dailyDate, moves, perfect);
            int streak = DailyProgress.Streak;
            note = streak > 1 ? streak + "-DAY STREAK!" : "NEW PUZZLE TOMORROW";
        }
        else
        {
            string key = "perfect_" + _level.Number;
            if (perfect && PlayerPrefs.GetInt(key, 0) == 0)
            {
                PlayerPrefs.SetInt(key, 1);
                PlayerPrefs.SetInt("perfects", Theme.Perfects + 1);
            }
            PlayerPrefs.SetInt("solves", Mathf.Max(PlayerPrefs.GetInt("solves", 0), _level.Number));
            if (_level.Number >= Prefs.Level) Prefs.Level = _level.Number + 1;
            PlayerPrefs.Save();
            if (!perfect) note = _hintsUsed > 0 ? "NO HINTS FOR A PERFECT" : "PAR IS " + _level.Par + ". RETRY FOR A PERFECT";
        }
        var unlocked = Theme.NewlyUnlocked(unlockedBefore);
        if (unlocked != null) note = "NEW THEME: " + unlocked.Name.ToUpperInvariant();

        var pal = Theme.Current;
        _winTitle.text = perfect ? "PERFECT!" : "SOLVED!";
        _winTitle.color = perfect ? pal.Accent : pal.Text;
        _winBadge.color = perfect ? pal.Accent : new Color(pal.Text.r, pal.Text.g, pal.Text.b, 0.12f);
        _winBadgeIcon.sprite = Art.Icon(perfect ? "star" : "check");
        _winBadgeIcon.color = perfect ? pal.AccentText : pal.Text;
        _winStats.text = moves + (moves == 1 ? " MOVE" : " MOVES") + "  ·  PAR " + _level.Par;
        _winNote.text = note;
        _primaryLabel.text = _daily ? "SHARE" : "NEXT LEVEL";
        _primaryIcon.sprite = Art.Icon(_daily ? "share" : "play");
        _primaryLabel.rectTransform.sizeDelta = new Vector2(_primaryLabel.preferredWidth, _primaryLabel.rectTransform.sizeDelta.y);
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)_primaryLabel.transform.parent);
        SoundManager.PlaySound("win");
        StartCoroutine(ShowWin(perfect));
    }

    IEnumerator ShowWin(bool perfect)
    {
        _win.gameObject.SetActive(true);
        _win.alpha = 0f;
        _win.interactable = false;
        _winBadge.transform.localScale = Vector3.zero;
        StartCoroutine(Ui.Fade(_win, 1f, 0.2f));
        StartCoroutine(Ui.Move(_card, new Vector2(0f, -260f), new Vector2(0f, -40f), 0.42f, Ease.OutBack));
        yield return Ui.Scale(_card, 0.9f, 1f, 0.35f);
        SoundManager.PlayPitched(perfect ? "lock" : "pop", perfect ? 1.25f : 1f, 1f);
        Haptics.Play(perfect ? HapticKind.MediumImpact : HapticKind.LightImpact);
        yield return Ui.Scale(_winBadge.transform, 0f, 1f, 0.34f);
        if (perfect) StartCoroutine(Ui.Punch(_winBadge.transform, 0.12f, 0.3f));
        _win.interactable = true;
        StartCoroutine(Ui.Punch(_primary.transform, 0.06f, 0.3f));
    }

    void OnRetry()
    {
        if (_busy) return;
        if (!_daily) _replayLevel = _level.Number;
        StartCoroutine(NextLevel());
    }

    void OnPrimary()
    {
        if (_busy) return;
        if (_daily)
        {
            Share.Text(DailyProgress.ShareText(_level.Number, _history.Count, _level.Par, _lastPerfect, _hintsUsed > 0, DailyProgress.Streak));
            return;
        }
        StartCoroutine(NextLevel(true));
    }

    IEnumerator NextLevel(bool mayShowAd = false)
    {
        _busy = true;
        _win.interactable = false;
        StartCoroutine(Ui.Fade(_win, 0f, 0.15f));
        if (_confetti) _confetti.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        bool adDone = false;
        if (mayShowAd && Ads.MaybeInterstitial(_level.Number, () => adDone = true))
            while (!adDone) yield return null;
        yield return new WaitForSeconds(View.PlayOutro());
        LoadLevel();
        _busy = false;
    }

    /// <summary>Plays the optimal solution from the start: satisfying to watch, made for screen recordings.</summary>
    void OnReplay()
    {
        if (_busy) return;
        StartCoroutine(Replay());
    }

    IEnumerator Replay()
    {
        _busy = true;
        _state = State.Replay;
        _win.interactable = false;
        yield return Ui.Fade(_win, 0f, 0.2f);
        _win.gameObject.SetActive(false);
        if (_confetti) _confetti.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var solved = _current;
        _current = _board.NewState();
        View.ShowState(_current, 0.25f);
        _status.color = Theme.Current.Text;
        _status.text = "BEST SOLVE\n<size=72%>" + _level.Par + " MOVES</size>";
        yield return new WaitForSeconds(0.6f);

        foreach (var d in _level.Solution)
        {
            var next = new int[_current.Length];
            _board.Move(_current, d, next);
            View.AnimateMove(_current, next, d);
            _current = next;
            while (View.Animating) yield return null;
            yield return new WaitForSeconds(0.22f);
        }
        _current = solved;
        if (_confetti) _confetti.Play();
        float dur = View.Celebrate(i => SoundManager.PlayPitched("pop", 1f + 0.12f * i, 0.9f));
        yield return new WaitForSeconds(dur * 0.7f);

        _status.text = "";
        _state = State.Won;
        _win.gameObject.SetActive(true);
        yield return Ui.Fade(_win, 1f, 0.25f);
        _win.interactable = true;
        _busy = false;
    }

    // ------------------------------------------------------------------ tooling
    public Level CurrentLevel => _level;
    public int[] CurrentState => (int[])_current.Clone();
    public int MovesMade => _history.Count;
    public bool IsComplete => _state != State.Ingame;
    public bool IsStuck => _stuck;
    public void Next() => OnPrimary();
    public void WatchBest() => OnReplay();
}
