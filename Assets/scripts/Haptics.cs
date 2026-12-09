using UnityEngine;

public enum HapticKind { Tick, LightImpact, MediumImpact, HeavyImpact, Success, Warning, Failure }

/// <summary>
/// Phone vibration through Android's own Vibrator API: no native plugin, so nothing in the APK
/// needs 16 KB page alignment (the Lofelt/NiceVibrations library this replaces did not have it).
/// Uses the system's predefined click effects where available (Android 10+), timed pulses before that.
/// </summary>
public static class Haptics
{
    /// <summary>Player setting (Settings > Vibration). Persisted by the settings menu as PlayerPrefs "vibration".</summary>
    public static bool Enabled = PlayerPrefs.GetInt("vibration", 1) == 1;

#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject _vibrator;
    private static AndroidJavaClass _effect;
    private static int _sdk;
    private static bool _ready, _failed, _amplitude;

    private static bool Init()
    {
        if (_ready) return true;
        if (_failed) return false;
        try
        {
            using (var version = new AndroidJavaClass("android.os.Build$VERSION")) _sdk = version.GetStatic<int>("SDK_INT");
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            if (_vibrator == null || !_vibrator.Call<bool>("hasVibrator")) { _failed = true; return false; }
            if (_sdk >= 26)
            {
                _effect = new AndroidJavaClass("android.os.VibrationEffect");
                _amplitude = _vibrator.Call<bool>("hasAmplitudeControl");
            }
            _ready = true;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[Haptics] unavailable: " + e.Message);
            _failed = true;
        }
        return _ready;
    }

    public static void Play(HapticKind kind)
    {
        if (!Enabled || !Init()) return;
        try
        {
            if (_sdk >= 29 && TryPredefined(kind)) return;
            switch (kind)
            {
                case HapticKind.Success: Pattern(new long[] { 0, 30, 70, 50 }, new[] { 0, 120, 0, 255 }); break;
                case HapticKind.Warning: Pattern(new long[] { 0, 60, 90, 60 }, new[] { 0, 200, 0, 200 }); break;
                case HapticKind.Failure: Pattern(new long[] { 0, 50, 60, 50, 60, 90 }, new[] { 0, 220, 0, 220, 0, 255 }); break;
                case HapticKind.Tick: OneShot(8, 60); break;
                case HapticKind.LightImpact: OneShot(15, 90); break;
                case HapticKind.MediumImpact: OneShot(25, 160); break;
                default: OneShot(40, 255); break;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[Haptics] " + e.Message);
            _failed = true;
            _ready = false;
        }
    }

    // VibrationEffect.EFFECT_*: CLICK 0, DOUBLE_CLICK 1, TICK 2, HEAVY_CLICK 5
    private static bool TryPredefined(HapticKind kind)
    {
        int id;
        switch (kind)
        {
            case HapticKind.Tick: id = 2; break;
            case HapticKind.LightImpact: id = 2; break;
            case HapticKind.MediumImpact: id = 0; break;
            case HapticKind.HeavyImpact: id = 5; break;
            case HapticKind.Success: id = 1; break;
            default: return false; // warning/failure use their longer patterns
        }
        using (var fx = _effect.CallStatic<AndroidJavaObject>("createPredefined", id)) _vibrator.Call("vibrate", fx);
        return true;
    }

    private static void OneShot(long ms, int amplitude)
    {
        if (_sdk >= 26)
        {
            using (var fx = _effect.CallStatic<AndroidJavaObject>("createOneShot", ms, _amplitude ? amplitude : -1))
                _vibrator.Call("vibrate", fx);
        }
        else _vibrator.Call("vibrate", ms);
    }

    private static void Pattern(long[] timings, int[] amplitudes)
    {
        if (_sdk >= 26)
        {
            using (var fx = _amplitude
                       ? _effect.CallStatic<AndroidJavaObject>("createWaveform", timings, amplitudes, -1)
                       : _effect.CallStatic<AndroidJavaObject>("createWaveform", timings, -1))
                _vibrator.Call("vibrate", fx);
        }
        else _vibrator.Call("vibrate", timings, -1);
    }

    // Never called: referencing Handheld.Vibrate makes Unity add the VIBRATE permission to the manifest.
    private static void KeepVibratePermission() => Handheld.Vibrate();
#else
    public static void Play(HapticKind kind) { }
#endif
}
