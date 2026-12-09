using System;
using System.Text;
using UnityEngine;

/// <summary>Which puzzle the in-game scene should load. Set by the main menu before loading "ingame".</summary>
public static class GameSession
{
    public enum PlayMode { Levels, Daily }

    public static PlayMode Mode = PlayMode.Levels;

    /// <summary>The game's name everywhere in the UI and in shared results.</summary>
    public const string GameName = "Slidelock";
    /// <summary>The Play listing keeps its original, already-approved package id.</summary>
    public const string StoreUrl = "https://play.google.com/store/apps/details?id=com.totem.slide";
    public const string PrivacyUrl = "https://github.com/mynameisstilljordan/slide/blob/main/PRIVACY.md";
}

/// <summary>Daily puzzle results and streak, kept in PlayerPrefs, keyed by local calendar date.</summary>
public static class DailyProgress
{
    static string Key(DateTime d) => d.ToString("yyyyMMdd");

    public static bool IsSolved(DateTime d) => PlayerPrefs.HasKey("daily_" + Key(d) + "_moves");
    public static int Moves(DateTime d) => PlayerPrefs.GetInt("daily_" + Key(d) + "_moves", 0);
    public static bool Perfect(DateTime d) => PlayerPrefs.GetInt("daily_" + Key(d) + "_perfect", 0) == 1;

    /// <summary>Consecutive days solved, counting today if solved, else up to yesterday.</summary>
    public static int Streak
    {
        get
        {
            var last = PlayerPrefs.GetString("daily_last", "");
            var today = DateTime.Now.Date;
            if (last != Key(today) && last != Key(today.AddDays(-1))) return 0;
            return PlayerPrefs.GetInt("daily_streak", 0);
        }
    }

    public static int BestStreak => PlayerPrefs.GetInt("daily_best_streak", 0);

    /// <summary>Records a solve. Only the first solve of a day counts for the streak; a better replay improves the score.</summary>
    public static void Record(DateTime d, int moves, bool perfect)
    {
        string k = "daily_" + Key(d);
        bool first = !IsSolved(d);
        if (first || moves < Moves(d)) PlayerPrefs.SetInt(k + "_moves", moves);
        if (perfect) PlayerPrefs.SetInt(k + "_perfect", 1);
        if (first)
        {
            var last = PlayerPrefs.GetString("daily_last", "");
            int streak = last == Key(d.AddDays(-1)) ? PlayerPrefs.GetInt("daily_streak", 0) + 1 : 1;
            PlayerPrefs.SetInt("daily_streak", streak);
            PlayerPrefs.SetString("daily_last", Key(d));
            if (streak > BestStreak) PlayerPrefs.SetInt("daily_best_streak", streak);
        }
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Wordle-style result. Squares never reveal the solution: green per move up to par, yellow per
    /// extra move.
    /// </summary>
    public static string ShareText(int number, int moves, int par, bool perfect, bool usedHint, int streak)
    {
        var sb = new StringBuilder();
        sb.Append(GameSession.GameName).Append(" Daily #").Append(number);
        if (perfect) sb.Append(" ⭐ PERFECT");
        else if (usedHint) sb.Append(" 💡");
        sb.Append('\n');
        int shown = Math.Min(moves, 20);
        for (int i = 0; i < shown; i++) sb.Append(i < par ? "🟩" : "🟨");
        if (moves > shown) sb.Append('+').Append(moves - shown);
        sb.Append(' ').Append(moves).Append('/').Append(par).Append('\n');
        if (streak > 1) sb.Append("🔥 ").Append(streak).Append("-day streak\n");
        sb.Append(GameSession.StoreUrl);
        return sb.ToString();
    }
}

/// <summary>Opens the system share sheet with text (Android); copies to the clipboard elsewhere.</summary>
public static class Share
{
    public static void Text(string text, string title = "Share")
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var intentClass = new AndroidJavaClass("android.content.Intent"))
            using (var intent = new AndroidJavaObject("android.content.Intent"))
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                intent.Call<AndroidJavaObject>("setAction", intentClass.GetStatic<string>("ACTION_SEND"));
                intent.Call<AndroidJavaObject>("setType", "text/plain");
                intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_TEXT"), text);
                using (var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, title))
                    activity.Call("startActivity", chooser);
            }
            return;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Share] " + e.Message);
        }
#endif
        GUIUtility.systemCopyBuffer = text;
        Debug.Log("[Share] copied to clipboard:\n" + text);
    }
}
