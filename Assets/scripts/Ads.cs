using System;
using System.Collections.Generic;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

/// <summary>
/// AdMob: consent (UMP) first, then a banner on the game screen only, an occasional interstitial between
/// levels and a rewarded ad for extra hints. Everything except the rewarded hint goes away with Remove Ads.
/// The editor and development builds always use Google's test units, never the real ones.
/// </summary>
public class Ads : MonoBehaviour
{
    // real units (release builds only)
    const string BannerId = "ca-app-pub-8559921247440230/7861482067";
    const string InterstitialId = "ca-app-pub-8559921247440230/3200182327";
    const string RewardedId = "ca-app-pub-8559921247440230/5235318720";
    // Google's public test units
    const string TestBanner = "ca-app-pub-3940256099942544/9214589741";
    const string TestInterstitial = "ca-app-pub-3940256099942544/1033173712";
    const string TestRewarded = "ca-app-pub-3940256099942544/5224354917";

    // interstitial pacing
    const int FirstLevel = 8;       // nothing before level 8
    const int EveryLevels = 3;      // at most once per 3 levels
    const float MinSeconds = 90f;   // and at least 90 s apart

    static bool Test => Application.isEditor || Debug.isDebugBuild;

    public static Ads I { get; private set; }

    /// <summary>Remove Ads was bought: no banner, no interstitials, hints are free.</summary>
    public static bool Removed => PlayerPrefs.GetInt("no_ads", 0) == 1;

    /// <summary>Raised when Remove Ads is bought or restored.</summary>
    public static event Action Changed;

    readonly Queue<Action> _main = new Queue<Action>();
    bool _ready, _wantBanner;
    BannerView _banner;
    AdSize _bannerSize;
    InterstitialAd _interstitial;
    RewardedAd _rewarded;
    int _levelsSinceAd;
    float _lastAdTime = -999f;

    void Awake()
    {
        I = this;
        MobileAds.RaiseAdEventsOnUnityMainThread = true;
        var cfg = new RequestConfiguration { MaxAdContentRating = MaxAdContentRating.PG };
        MobileAds.SetRequestConfiguration(cfg);
        RequestConsent();
    }

    void Update()
    {
        lock (_main)
            while (_main.Count > 0) _main.Dequeue()();
    }

    /// <summary>SDK callbacks may arrive on another thread: hop to Unity's.</summary>
    void Post(Action a) { lock (_main) _main.Enqueue(a); }

    // ------------------------------------------------------------------ consent and init

    void RequestConsent()
    {
        var req = new ConsentRequestParameters { TagForUnderAgeOfConsent = false };
        ConsentInformation.Update(req, err => Post(() =>
        {
            if (err != null) Debug.LogWarning("Consent update failed: " + err.Message);
            ConsentForm.LoadAndShowConsentFormIfRequired(formErr => Post(() =>
            {
                if (formErr != null) Debug.LogWarning("Consent form failed: " + formErr.Message);
                // CanRequestAds is also true when a previous session already gathered consent
                if (ConsentInformation.CanRequestAds()) Init();
            }));
        }));
        // returning users with consent on record: start loading without waiting for the update
        if (ConsentInformation.CanRequestAds()) Init();
    }

    void Init()
    {
        if (_ready) return;
        _ready = true;
        MobileAds.Initialize(_ => Post(() =>
        {
            LoadInterstitial();
            LoadRewarded();
            if (_wantBanner) ShowBanner(true);
        }));
    }

    /// <summary>The "privacy choices" entry Google requires in settings where consent applies (EEA, UK...).</summary>
    public static bool PrivacyOptionsRequired =>
        ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;

    public static void ShowPrivacyOptions() =>
        ConsentForm.ShowPrivacyOptionsForm(err => { if (err != null) Debug.LogWarning(err.Message); });

    // ------------------------------------------------------------------ banner

    /// <summary>Banner size for this device: adaptive, full width, anchored to the bottom.</summary>
    AdSize BannerSize => _bannerSize ??= AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(AdSize.FullWidth);

    /// <summary>Screen pixels at the bottom the game screen keeps free for the banner (0 once ads are removed).
    /// Known before the ad loads, so the layout never jumps.</summary>
    public static float BannerReservePx
    {
        get
        {
            if (Removed || I == null) return 0f;
            float dp = Mathf.Max(50f, I.BannerSize.Height);
            float density = (Screen.dpi > 0 ? Screen.dpi : 420f) / 160f;
            return dp * density;
        }
    }

    public static void ShowBanner(bool on)
    {
        if (I == null) return;
        I._wantBanner = on;
        if (!on || Removed) { I.DestroyBanner(); return; }
        if (!I._ready || I._banner != null) return;
        I._banner = new BannerView(Test ? TestBanner : BannerId, I.BannerSize, AdPosition.Bottom);
        I._banner.OnBannerAdLoadFailed += e => Debug.LogWarning("Banner failed: " + e.GetMessage());
        I._banner.LoadAd(new AdRequest());
    }

    void DestroyBanner()
    {
        if (_banner == null) return;
        _banner.Destroy();
        _banner = null;
    }

    // ------------------------------------------------------------------ interstitial

    void LoadInterstitial()
    {
        if (Removed) return;
        InterstitialAd.Load(Test ? TestInterstitial : InterstitialId, new AdRequest(), (ad, err) =>
        {
            if (ad == null) { Debug.LogWarning("Interstitial failed: " + err?.GetMessage()); return; }
            _interstitial = ad;
        });
    }

    /// <summary>Call when the player taps NEXT after solving <paramref name="level"/>. Shows an interstitial if
    /// pacing allows and one is loaded, then runs <paramref name="done"/>. Returns false (and does not call
    /// done) if no ad is shown.</summary>
    public static bool MaybeInterstitial(int level, Action done)
    {
        if (I == null || Removed) return false;
        I._levelsSinceAd++;
        if (level < FirstLevel || I._levelsSinceAd < EveryLevels || Time.realtimeSinceStartup - I._lastAdTime < MinSeconds)
            return false;
        var ad = I._interstitial;
        if (ad == null || !ad.CanShowAd()) return false;

        I._interstitial = null;
        I._levelsSinceAd = 0;
        Action finish = null;
        finish = () =>
        {
            if (finish == null) return;
            finish = null;
            I._lastAdTime = Time.realtimeSinceStartup;
            AudioListener.pause = false;
            ad.Destroy();
            I.LoadInterstitial();
            done?.Invoke();
        };
        ad.OnAdFullScreenContentClosed += () => I.Post(() => finish?.Invoke());
        ad.OnAdFullScreenContentFailed += _ => I.Post(() => finish?.Invoke());
        AudioListener.pause = true;
        ad.Show();
        return true;
    }

    // ------------------------------------------------------------------ rewarded

    void LoadRewarded()
    {
        RewardedAd.Load(Test ? TestRewarded : RewardedId, new AdRequest(), (ad, err) =>
        {
            if (ad == null) { Debug.LogWarning("Rewarded failed: " + err?.GetMessage()); return; }
            _rewarded = ad;
        });
    }

    /// <summary>Shows a rewarded ad; <paramref name="done"/> gets whether to grant the reward. If no ad can be
    /// shown (offline, no fill, ads removed) the reward is granted anyway: players never get stuck waiting for one.</summary>
    public static void ShowRewarded(Action<bool> done)
    {
        var ad = I != null ? I._rewarded : null;
        if (Removed || ad == null || !ad.CanShowAd())
        {
            if (I != null && I._ready && I._rewarded == null) I.LoadRewarded();
            done(true);
            return;
        }
        I._rewarded = null;
        bool earned = false;
        Action finish = null;
        finish = () =>
        {
            if (finish == null) return;
            finish = null;
            AudioListener.pause = false;
            ad.Destroy();
            I.LoadRewarded();
            done(earned);
        };
        ad.OnAdFullScreenContentClosed += () => I.Post(() => finish?.Invoke());
        ad.OnAdFullScreenContentFailed += _ => I.Post(() => { earned = true; finish?.Invoke(); });
        AudioListener.pause = true;
        ad.Show(_ => earned = true);
    }

    // ------------------------------------------------------------------ remove ads

    /// <summary>Called by the store when Remove Ads is bought or restored.</summary>
    public static void SetRemoved()
    {
        if (Removed) return;
        PlayerPrefs.SetInt("no_ads", 1);
        PlayerPrefs.Save();
        if (I != null)
        {
            I.DestroyBanner();
            if (I._interstitial != null) { I._interstitial.Destroy(); I._interstitial = null; }
        }
        Changed?.Invoke();
    }
}
