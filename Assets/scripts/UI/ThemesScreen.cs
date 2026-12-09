using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Palette picker: a scrolling grid of cards previewing each theme; locked ones say how to unlock.</summary>
public class ThemesScreen : UiScreen
{
    TMP_Text _premiumHint;

    protected override void Build()
    {
        var p = Theme.Current;
        Header.Build(Root, "THEMES", () => OnBack());

        // scroll view below the header
        var view = Ui.Rect("Scroll", Root);
        view.anchorMin = Vector2.zero; view.anchorMax = Vector2.one;
        view.offsetMin = new Vector2(0f, 0f); view.offsetMax = new Vector2(0f, -230f);
        view.gameObject.AddComponent<RectMask2D>();
        var hit = view.gameObject.AddComponent<Image>(); hit.color = Color.clear;
        var scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 40f;

        var content = Ui.Rect("Content", view);
        content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
        scroll.content = content;
        scroll.viewport = view;

        const float cardW = 470f, cardH = 330f, gap = 40f;
        int cols = 2;
        for (int i = 0; i < Theme.DisplayOrder.Length; i++)
        {
            int col = i % cols, row = i / cols;
            var card = Card(content, Theme.DisplayOrder[i]);
            card.At(new Vector2(0.5f, 1f), new Vector2((col - 0.5f) * (cardW + gap), -40f - row * (cardH + gap)), new Vector2(cardW, cardH), new Vector2(0.5f, 1f));
        }
        int rows = (Theme.DisplayOrder.Length + cols - 1) / cols;
        content.sizeDelta = new Vector2(0f, 80f + rows * (cardH + gap) + 60f);
    }

    public override void OnShow() { Ads.Changed += OnSupporter; Shop.Changed += OnSupporter; }
    public override void OnHide() { Ads.Changed -= OnSupporter; Shop.Changed -= OnSupporter; }

    /// <summary>Bought here: put the new theme on straight away (that rebuilds every screen). Price arrived: redraw.</summary>
    void OnSupporter()
    {
        if (Ads.Removed && Theme.Index != Theme.Obsidian) Theme.Index = Theme.Obsidian;
        else if (_premiumHint != null) _premiumHint.text = Theme.UnlockHint(Theme.All[Theme.Obsidian]);
    }

    RectTransform Card(Transform parent, int index)
    {
        var cur = Theme.Current;
        var p = Theme.All[index];
        bool unlocked = Theme.IsUnlocked(p);
        bool selected = index == Theme.Index;

        var rt = Ui.Rect(p.Name, parent);
        var sh = Ui.Image(rt, "Shadow", Art.Get("shadow"), cur.Shadow, true);
        sh.rectTransform.Fill(-34, -46, -34, -22); sh.pixelsPerUnitMultiplier = 0.6f;
        Ui.Panel(rt, "Bg", p.BgTop, 56f).rectTransform.Fill();

        // mini board: a row of floor tiles with the palette's pieces sitting on them
        var row = Ui.Rect("Preview", rt).At(new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(380f, 100f));
        for (int k = 0; k < 4; k++)
        {
            var tile = Ui.Image(row, "Tile", Art.Get("tile"), p.Floor);
            tile.rectTransform.At(new Vector2(0.5f, 0.5f), new Vector2((k - 1.5f) * 96f, 0f), new Vector2(84f, 84f));
            if (k < 3)
            {
                var piece = Ui.Image(tile.rectTransform, "Piece", Art.Get("piece"), p.Pieces[k]);
                piece.rectTransform.Fill(4, 4, 4, 4);
            }
            else
            {
                var target = Ui.Image(tile.rectTransform, "Target", Art.Get("target"), p.Pieces[0]);
                target.rectTransform.Fill(4, 4, 4, 4);
            }
        }
        var name = Ui.Text(rt, p.Name.ToUpperInvariant(), 46f, Art.Black, p.Text);
        name.rectTransform.At(new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(440f, 60f));
        var sub = Ui.Text(rt, unlocked ? (selected ? "IN USE" : "TAP TO USE") : Theme.UnlockHint(p), 30f, Art.Bold, p.TextDim);
        sub.rectTransform.At(new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(440f, 44f));

        if (!unlocked)
        {
            bool premium = p.By == UnlockBy.Supporter;
            if (premium)
            {
                // the exclusive card is shown at full colour (no veil) with a gold ring and badge, so it sells itself
                var ring = Ui.Panel(rt, "Premium", p.Accent, 66f, outline: true);
                ring.rectTransform.Fill(-8, -8, -8, -8);
                sub.text = Theme.UnlockHint(p);
                sub.color = p.Accent;
                _premiumHint = sub;
            }
            else
            {
                var veil = Ui.Panel(rt, "Locked", new Color(0f, 0f, 0f, 0.38f), 56f);
                veil.rectTransform.Fill();
                var hint = Ui.Text(rt, Theme.UnlockHint(p), 34f, Art.Black, Color.white);
                hint.rectTransform.At(new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(440f, 50f));
                name.enabled = false; sub.enabled = false;
            }
            var badge = Ui.Image(rt, "Lock Badge", Art.Get("circle"), premium ? p.Accent : new Color(0f, 0f, 0f, 0.55f));
            badge.rectTransform.At(new Vector2(1f, 1f), new Vector2(-14f, -14f), new Vector2(76f, 76f));
            var lockIcon = Ui.Image(badge.rectTransform, "Lock", Art.Icon("lock"), premium ? p.AccentText : Color.white);
            lockIcon.rectTransform.Fill(18, 18, 18, 18);
        }
        if (selected)
        {
            var ring = Ui.Panel(rt, "Selected", cur.Accent, 66f, outline: true);
            ring.rectTransform.Fill(-14, -14, -14, -14);
            var badge = Ui.Image(rt, "Badge", Art.Get("circle"), cur.Accent);
            badge.rectTransform.At(new Vector2(1f, 1f), new Vector2(-14f, -14f), new Vector2(76f, 76f));
            var check = Ui.Image(badge.rectTransform, "Check", Art.Icon("check"), cur.AccentText);
            check.rectTransform.Fill(16, 16, 16, 16);
        }

        Ui.Clickable(rt.gameObject, () =>
        {
            if (!Theme.IsUnlocked(p))
            {
                if (p.By == UnlockBy.Supporter) { Shop.BuyRemoveAds(); return; }
                Haptics.Play(HapticKind.Tick); StartCoroutine(Ui.Punch(rt, -0.06f, 0.2f)); return;
            }
            if (index != Theme.Index) Theme.Index = index; // App rebuilds every screen in the new colours
        });
        return rt;
    }
}

/// <summary>Back button and title used by the secondary screens.</summary>
public static class Header
{
    public static void Build(RectTransform root, string title, System.Action back)
    {
        var p = Theme.Current;
        Ui.IconButton(root, "back", 124f, p.Card, p.Text, back)
            .GetComponent<RectTransform>().At(new Vector2(0f, 1f), new Vector2(110f, -110f), Vector2.one * 124f);
        var t = Ui.Text(root, title, 72f, Art.Black, p.Text);
        t.rectTransform.At(new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(700f, 100f));
    }
}
