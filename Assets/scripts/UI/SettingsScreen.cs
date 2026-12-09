using TMPro;
using UnityEngine;

/// <summary>Sound, vibration, colour-blind shapes, remove ads, privacy, version.</summary>
public class SettingsScreen : UiScreen
{
    TMP_Text _adsTitle, _adsSub;

    protected override void Build()
    {
        var p = Theme.Current;
        Header.Build(Root, "SETTINGS", () => OnBack());

        float y = -300f;
        Toggle(Row("sound", "SOUND", null, ref y), Prefs.Sound, v => Prefs.Sound = v);
        Toggle(Row("vibration", "VIBRATION", null, ref y), Prefs.Vibration, v => { Prefs.Vibration = v; if (v) Haptics.Play(HapticKind.MediumImpact); });
        Toggle(Row("shapes", "BLOCK SHAPES", "EXTRA SHAPES FOR COLOUR BLINDNESS", ref y), Prefs.Shapes, v => { Prefs.Shapes = v; App.I.Board.ShowGlyphs = v; });
        y -= 30f;

        var ads = Row("noads", "SUPPORTER PACK", "", ref y);
        _adsSub = ads.Find("Sub").GetComponent<TMP_Text>();
        _adsTitle = ads.GetComponentInChildren<TMP_Text>();
        Ui.Clickable(ads.gameObject, () =>
        {
            if (Ads.Removed) Shop.Restore();
            else Shop.BuyRemoveAds();
        });

        if (Ads.PrivacyOptionsRequired)
            Link(Row("privacy", "PRIVACY CHOICES", "AD PERSONALISATION", ref y), Ads.ShowPrivacyOptions);
        Link(Row("privacy", "PRIVACY POLICY", "WHAT THE GAME AND ITS ADS COLLECT", ref y), () => App.I.OpenUrl(GameSession.PrivacyUrl));

        var ver = Ui.Text(Root, GameSession.GameName.ToUpperInvariant() + "  " + Application.version, 32f, Art.Bold, p.TextDim);
        ver.characterSpacing = 6f;
        ver.rectTransform.At(new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(800f, 50f));
    }

    public override void OnShow()
    {
        Shop.Changed += RefreshAds;
        Ads.Changed += RefreshAds;
        RefreshAds();
    }

    public override void OnHide()
    {
        Shop.Changed -= RefreshAds;
        Ads.Changed -= RefreshAds;
    }

    void RefreshAds()
    {
        if (_adsSub == null) return;
        _adsTitle.text = Ads.Removed ? "THANK YOU, SUPPORTER!" : "SUPPORTER PACK";
        _adsSub.text = Ads.Removed ? "ADS REMOVED · TAP TO RESTORE ON A NEW DEVICE"
            : Shop.Error ?? ("NO ADS · FREE HINTS · OBSIDIAN THEME" + (Shop.Price != null ? "  ·  " + Shop.Price : ""));
    }

    static void Toggle(RectTransform row, bool on, System.Action<bool> changed) =>
        ((RectTransform)Ui.Switch(row, on, changed).transform).At(new Vector2(1f, 0.5f), new Vector2(-110f, 0f), new Vector2(150f, 86f));

    static void Link(RectTransform row, System.Action onClick)
    {
        var go = Ui.Image(row, "Go", Art.Icon("back"), Theme.Current.TextDim);
        go.rectTransform.At(new Vector2(1f, 0.5f), new Vector2(-70f, 0f), new Vector2(52f, 52f));
        go.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);
        Ui.Clickable(row.gameObject, onClick);
    }

    RectTransform Row(string icon, string label, string sub, ref float y)
    {
        var p = Theme.Current;
        var rt = Ui.Rect(label, Root).At(new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(920f, 170f), new Vector2(0.5f, 1f));
        y -= 200f;
        var sh = Ui.Image(rt, "Shadow", Art.Get("shadow"), p.Shadow, true);
        sh.rectTransform.Fill(-34, -46, -34, -22); sh.pixelsPerUnitMultiplier = 0.6f;
        Ui.Panel(rt, "Bg", p.Card, 56f).rectTransform.Fill();
        var ic = Ui.Image(rt, "Icon", Art.Icon(icon), p.Accent);
        ic.rectTransform.At(new Vector2(0f, 0.5f), new Vector2(90f, 0f), new Vector2(76f, 76f));
        var t = Ui.Text(rt, label, 46f, Art.Black, p.Text, TextAlignmentOptions.Left);
        t.rectTransform.At(new Vector2(0f, 0.5f), new Vector2(170f, sub != null ? 18f : 0f), new Vector2(680f, 60f), new Vector2(0f, 0.5f));
        if (sub != null)
        {
            var s = Ui.Text(rt, sub, 26f, Art.Bold, p.TextDim, TextAlignmentOptions.Left);
            s.name = "Sub";
            s.rectTransform.At(new Vector2(0f, 0.5f), new Vector2(172f, -30f), new Vector2(700f, 40f), new Vector2(0f, 0.5f));
        }
        return rt;
    }
}
