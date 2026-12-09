using UnityEngine;

/// <summary>A colour palette for the whole game: background, board, text and the piece colours.</summary>
public enum UnlockBy { Free, Levels, Perfects, Streak, Supporter }

public sealed class Palette
{
    public string Name;
    public Color BgTop, BgBottom, Floor, Text, Accent, AccentText, Grey, Pad;
    public Color[] Pieces;
    public bool Dark;
    /// <summary>What unlocks it, and how many: levels solved, perfect solves, best daily streak (days), or the Supporter Pack.</summary>
    public UnlockBy By;
    public int Need;

    public Color TextDim => new Color(Text.r, Text.g, Text.b, 0.55f);
    public Color Card => Dark ? Color.Lerp(BgTop, Color.white, 0.07f) : Color.Lerp(Floor, Color.white, 0.4f);
    public Color Shadow => Dark ? new Color(0, 0, 0, 0.45f) : new Color(Text.r * 0.5f, Text.g * 0.4f, Text.b * 0.4f, 0.16f);
}

/// <summary>The palettes and which one is in use. Pieces use at most three colours at once, so each palette's
/// first three are chosen to stay distinct in hue AND lightness (colour-blind friendly), backed by optional glyphs.</summary>
public static class Theme
{
    static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }

    public static readonly Palette[] All =
    {
        new Palette { Name = "Sand", By = UnlockBy.Free,
            BgTop = H("F6EEE3"), BgBottom = H("EBDCCB"), Floor = H("FFFBF6"), Text = H("5A4636"),
            Accent = H("F26B60"), AccentText = H("FFFFFF"), Grey = H("8E8279"), Pad = H("D9CBBB"),
            Pieces = new[] { H("F26B60"), H("2AB2A0"), H("546EE0"), H("F2B33D") } },
        new Palette { Name = "Night", By = UnlockBy.Free, Dark = true,
            BgTop = H("22253A"), BgBottom = H("14151F"), Floor = H("2F3350"), Text = H("ECEDF7"),
            Accent = H("FF6B8A"), AccentText = H("FFFFFF"), Grey = H("6C7090"), Pad = H("464B70"),
            Pieces = new[] { H("FF6B8A"), H("4FD1C5"), H("FFC857"), H("8B7CFF") } },
        new Palette { Name = "Mint", By = UnlockBy.Levels, Need = 10,
            BgTop = H("E3F6EC"), BgBottom = H("CDEBDD"), Floor = H("F7FFFB"), Text = H("2D5244"),
            Accent = H("2F9E77"), AccentText = H("FFFFFF"), Grey = H("7E978C"), Pad = H("B9DACB"),
            Pieces = new[] { H("FF7A59"), H("3A86FF"), H("8E44AD"), H("F4C430") } },
        new Palette { Name = "Bubblegum", By = UnlockBy.Perfects, Need = 10,
            BgTop = H("FFE6EF"), BgBottom = H("FBCFE0"), Floor = H("FFF7FA"), Text = H("6B3550"),
            Accent = H("FF4D8D"), AccentText = H("FFFFFF"), Grey = H("A0899A"), Pad = H("F2BCD1"),
            Pieces = new[] { H("FF4D8D"), H("00A6D6"), H("FFB703"), H("7B61FF") } },
        new Palette { Name = "Ocean", By = UnlockBy.Levels, Need = 40, Dark = true,
            BgTop = H("12355A"), BgBottom = H("0A1E36"), Floor = H("1C4670"), Text = H("E2F1FF"),
            Accent = H("FF9F1C"), AccentText = H("0A1E36"), Grey = H("5E7EA0"), Pad = H("2D5C8A"),
            Pieces = new[] { H("FF9F1C"), H("2EC4B6"), H("FF5A6E"), H("C7F9CC") } },
        new Palette { Name = "Paper", By = UnlockBy.Perfects, Need = 30,
            BgTop = H("F5F5F2"), BgBottom = H("E7E7E2"), Floor = H("FFFFFF"), Text = H("2B2B2B"),
            Accent = H("E63946"), AccentText = H("FFFFFF"), Grey = H("9A9A96"), Pad = H("D6D6D0"),
            Pieces = new[] { H("E63946"), H("3D7EA6"), H("F2A541"), H("2B2B2B") } },
        new Palette { Name = "Sunset", By = UnlockBy.Levels, Need = 80,
            BgTop = H("FFC9A3"), BgBottom = H("F58A86"), Floor = H("FFEDE2"), Text = H("5A2A27"),
            Accent = H("6A4C93"), AccentText = H("FFFFFF"), Grey = H("A9817A"), Pad = H("F6C1AE"),
            Pieces = new[] { H("6A4C93"), H("1982C4"), H("FFCA3A"), H("2BB673") } },
        new Palette { Name = "Forest", By = UnlockBy.Perfects, Need = 60, Dark = true,
            BgTop = H("234536"), BgBottom = H("142A20"), Floor = H("30594A"), Text = H("EAF5DD"),
            Accent = H("F4A259"), AccentText = H("142A20"), Grey = H("6F8F7E"), Pad = H("3F6E5B"),
            Pieces = new[] { H("F4A259"), H("F25C54"), H("BCE784"), H("7FC8F8") } },
        new Palette { Name = "Retro", By = UnlockBy.Levels, Need = 150,
            BgTop = H("F7E8C3"), BgBottom = H("EDD6A2"), Floor = H("FFF8E6"), Text = H("3D3027"),
            Accent = H("D7263D"), AccentText = H("FFFFFF"), Grey = H("9C8B73"), Pad = H("E3CF9F"),
            Pieces = new[] { H("D7263D"), H("1B998B"), H("E9A23B"), H("2E294E") } },
        new Palette { Name = "Neon", By = UnlockBy.Streak, Need = 7, Dark = true,
            BgTop = H("15122B"), BgBottom = H("07060F"), Floor = H("221D40"), Text = H("F2F0FF"),
            Accent = H("39FF88"), AccentText = H("07060F"), Grey = H("5D5888"), Pad = H("383166"),
            Pieces = new[] { H("39FF88"), H("FF2BD6"), H("00E5FF"), H("FFE600") } },
        // Supporter Pack exclusive: near-black and gold with jewel-tone blocks. Appended last so saved indices keep their meaning.
        new Palette { Name = "Obsidian", By = UnlockBy.Supporter, Dark = true,
            BgTop = H("1C1B21"), BgBottom = H("0A0A0D"), Floor = H("2A2930"), Text = H("F4ECDC"),
            Accent = H("E2B84B"), AccentText = H("0A0A0D"), Grey = H("6F6A60"), Pad = H("403D36"),
            Pieces = new[] { H("E5485F"), H("2FC48D"), H("5B8CFF"), H("E2B84B") } },
    };

    /// <summary>Order of the cards in the Themes grid (the free pair, then the exclusive, then the unlockables).</summary>
    public static readonly int[] DisplayOrder = { 0, 1, 10, 2, 3, 4, 5, 6, 7, 8, 9 };
    public const int Obsidian = 10;

    const string Key = "palette";

    public static int Index
    {
        get { int i = PlayerPrefs.GetInt(Key, 0); return i >= 0 && i < All.Length ? i : 0; }
        set { PlayerPrefs.SetInt(Key, value); PlayerPrefs.Save(); Changed?.Invoke(); }
    }

    public static Palette Current => All[Index];

    public static event System.Action Changed;

    public static int LevelsSolved => Mathf.Max(PlayerPrefs.GetInt("solves", 0), PlayerPrefs.GetInt("level", 1) - 1);

    /// <summary>Levels solved in par moves without a hint.</summary>
    public static int Perfects => PlayerPrefs.GetInt("perfects", 0);

    static int Progress(UnlockBy by) =>
        by == UnlockBy.Levels ? LevelsSolved : by == UnlockBy.Perfects ? Perfects : by == UnlockBy.Streak ? DailyProgress.BestStreak : 0;

    public static bool IsUnlocked(Palette p) =>
        p.By == UnlockBy.Free || (p.By == UnlockBy.Supporter ? Ads.Removed : Progress(p.By) >= p.Need);

    public static string UnlockHint(Palette p)
    {
        int have = Mathf.Min(Progress(p.By), p.Need);
        switch (p.By)
        {
            case UnlockBy.Levels: return "SOLVE " + p.Need + " LEVELS";
            case UnlockBy.Perfects: return have + " / " + p.Need + " PERFECT";
            case UnlockBy.Streak: return p.Need + "-DAY STREAK";
            case UnlockBy.Supporter: return "SUPPORTER PACK" + (Shop.Price != null ? "  ·  " + Shop.Price : "");
            default: return "";
        }
    }

    /// <summary>Snapshot of unlock progress, to spot a theme unlocked by what just happened.</summary>
    public static bool[] UnlockedNow()
    {
        var r = new bool[All.Length];
        for (int i = 0; i < All.Length; i++) r[i] = IsUnlocked(All[i]);
        return r;
    }

    public static Palette NewlyUnlocked(bool[] before)
    {
        for (int i = 0; i < All.Length; i++) if (!before[i] && IsUnlocked(All[i])) return All[i];
        return null;
    }
}
