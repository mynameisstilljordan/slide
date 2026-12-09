using System;
using System.Collections;
using Slide.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Title, a little board that solves itself, PLAY (current level) and the daily puzzle.</summary>
public class HomeScreen : UiScreen
{
    TMP_Text _playLabel, _dailyTitle, _dailySub;
    Image _dailyCheck;
    RectTransform _demoSlot, _logo;
    Coroutine _demo;

    protected override void Build()
    {
        var p = Theme.Current;

        Ui.IconButton(Root, "themes", 124f, p.Card, p.Text, () => App.I.Show(App.I.Themes))
            .GetComponent<RectTransform>().At(new Vector2(0f, 1f), new Vector2(110f, -110f), Vector2.one * 124f);
        Ui.IconButton(Root, "settings", 124f, p.Card, p.Text, () => App.I.Show(App.I.Settings))
            .GetComponent<RectTransform>().At(new Vector2(1f, 1f), new Vector2(-110f, -110f), Vector2.one * 124f);

        _logo = Ui.Rect("Logo", Root).At(new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(1000f, 220f));
        var title = Ui.Text(_logo, GameSession.GameName.ToLowerInvariant(), 156f, Art.Black, p.Text);
        title.rectTransform.Fill();
        title.characterSpacing = -4f;
        var tag = Ui.Text(Root, "TILT  ·  SLIDE  ·  LOCK", 36f, Art.Bold, p.TextDim);
        tag.characterSpacing = 12f;
        tag.rectTransform.At(new Vector2(0.5f, 1f), new Vector2(0f, -450f), new Vector2(900f, 60f));

        _demoSlot = Ui.Rect("Demo Slot", Root);
        _demoSlot.anchorMin = new Vector2(0f, 0f); _demoSlot.anchorMax = new Vector2(1f, 1f);
        _demoSlot.offsetMin = new Vector2(230f, 640f); _demoSlot.offsetMax = new Vector2(-230f, -560f);

        // PLAY: big pill with the current level
        var play = Ui.Pill(Root, "LEVEL 1", p.Accent, p.AccentText, () => StartGame(GameSession.PlayMode.Levels), 64f, "play");
        play.GetComponent<RectTransform>().At(new Vector2(0.5f, 0f), new Vector2(0f, 430f), new Vector2(720f, 176f));
        _playLabel = play.GetComponentInChildren<TMP_Text>();

        // DAILY card
        var daily = Ui.Rect("Daily", Root).At(new Vector2(0.5f, 0f), new Vector2(0f, 210f), new Vector2(720f, 160f));
        var sh = Ui.Image(daily, "Shadow", Art.Get("shadow"), p.Shadow, true);
        sh.rectTransform.Fill(-34, -46, -34, -22); sh.pixelsPerUnitMultiplier = 0.6f;
        Ui.Panel(daily, "Bg", p.Card, 60f).rectTransform.Fill();
        var cal = Ui.Image(daily, "Icon", Art.Icon("calendar"), p.Accent);
        cal.rectTransform.At(new Vector2(0f, 0.5f), new Vector2(86f, 0f), new Vector2(76f, 76f));
        _dailyTitle = Ui.Text(daily, "DAILY", 50f, Art.Black, p.Text, TextAlignmentOptions.Left);
        _dailyTitle.rectTransform.At(new Vector2(0f, 0.5f), new Vector2(160f, 20f), new Vector2(480f, 64f), new Vector2(0f, 0.5f));
        _dailySub = Ui.Text(daily, "", 30f, Art.Semi, p.TextDim, TextAlignmentOptions.Left);
        _dailySub.rectTransform.At(new Vector2(0f, 0.5f), new Vector2(162f, -30f), new Vector2(520f, 44f), new Vector2(0f, 0.5f));
        _dailyCheck = Ui.Image(daily, "Done", Art.Icon("check"), p.Accent);
        _dailyCheck.rectTransform.At(new Vector2(1f, 0.5f), new Vector2(-80f, 0f), new Vector2(64f, 64f));
        Ui.Clickable(daily.gameObject, () => StartGame(GameSession.PlayMode.Daily));
    }

    void StartGame(GameSession.PlayMode mode)
    {
        GameSession.Mode = mode;
        App.I.Show(App.I.Game);
    }

    public override void OnShow()
    {
        _playLabel.text = "LEVEL " + Prefs.Level;
        _playLabel.rectTransform.sizeDelta = new Vector2(_playLabel.preferredWidth, _playLabel.rectTransform.sizeDelta.y);
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)_playLabel.transform.parent);

        var today = DateTime.Now.Date;
        int streak = DailyProgress.Streak;
        bool done = DailyProgress.IsSolved(today);
        _dailyTitle.text = "DAILY #" + LevelGenerator.DailyNumber(today);
        _dailySub.text = done
            ? (streak > 1 ? streak + "-DAY STREAK  ·  " : "") + "NEW ONE TOMORROW"
            : streak > 0 ? "KEEP YOUR " + streak + "-DAY STREAK GOING" : "SAME PUZZLE FOR EVERYONE";
        _dailyCheck.enabled = done;

        _demo = StartCoroutine(DemoLoop());
        StartCoroutine(Ui.Scale(_logo, 0.85f, 1f, 0.45f));
    }

    public override void OnHide()
    {
        if (_demo != null) StopCoroutine(_demo);
        _demo = null;
        App.I.Board.Clear();
    }

    public override bool OnBack() => false;

    /// <summary>Early levels, played by the solver, forever. Shows what the game is before the first tap.</summary>
    IEnumerator DemoLoop()
    {
        yield return null; // let the layout settle
        var board = App.I.Board;
        int[] demos = { 3, 6, 9, 4, 11, 7 };
        for (int n = 0; ; n++)
        {
            var lvl = LevelGenerator.Generate(demos[n % demos.Length]);
            var state = lvl.Board.NewState();
            var area = App.I.WorldRect(_demoSlot);
            float size = Mathf.Min(area.width, area.height);
            board.Build(lvl.Board, state, new Rect(area.center.x - size / 2f, area.center.y - size / 2f, size, size));
            yield return new WaitForSeconds(1.1f);
            foreach (var d in lvl.Solution)
            {
                var next = new int[state.Length];
                lvl.Board.Move(state, d, next);
                board.AnimateMove(state, next, d);
                state = next;
                while (board.Animating) yield return null;
                yield return new WaitForSeconds(0.45f);
            }
            yield return new WaitForSeconds(0.6f * board.Celebrate(null) + 1.2f);
            yield return new WaitForSeconds(board.PlayOutro() + 0.2f);
        }
    }
}
