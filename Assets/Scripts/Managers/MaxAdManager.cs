using System;
using System.Collections;
using Firebase.Analytics;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MaxAdManager : MonoBehaviour
{
    #region VARIABLES

    public static MaxAdManager Instance;

    [Header("--- MAX AD UNIT IDS ---")]
    [SerializeField] private string interstitialAdUnitId;
    [SerializeField] private string rewardedAdUnitId;
    [SerializeField] private string bannerAdUnitId;
    [SerializeField] private string openAdUnitId;

    [Header("--- RETRY ---")]
    [Tooltip("Load lỗi thì thử lại sau baseDelay, 2 x baseDelay, 4 x baseDelay ... tối đa 64 giây")]
    [SerializeField] private float retryBaseDelay = 2f;

    [Header("--- BANNER ---")]
    [SerializeField] private bool showBannerOnInit = true;

    [Header("--- APP OPEN ---")]
    [Tooltip("Quay lại game từ nền thì hiện App Open")]
    [SerializeField] private bool showAppOpenOnResume = true;

    [Tooltip("Mở game: loading xong, vào scene này lần đầu thì hiện App Open (chỉ 1 lần mỗi lần mở game)")]
    [SerializeField] private string appOpenSceneName = "Gameplay";

    [Tooltip("Vào scene gameplay mà App Open / Remote Config chưa sẵn sàng thì chờ tối đa số giây này, quá thì bỏ qua (tránh quảng cáo bật lên giữa lúc đang chơi)")]
    [SerializeField] private float appOpenSceneWaitTimeout = 2f;

    [Tooltip("Vừa đóng quảng cáo full màn hình chưa quá số giây này thì không hiện App Open khi quay lại game " +
             "(đóng quảng cáo / bấm vào quảng cáo cũng làm app bị pause - resume)")]
    [SerializeField] private float appOpenGapAfterFullScreenAd = 3f;

    [Header("--- AUDIO ---")]
    [Tooltip("Tắt tiếng game trong lúc quảng cáo full màn hình đang hiện")]
    [SerializeField] private bool muteAudioDuringAds = true;

    private bool isInitialized;
    private bool initializationRequested;
    private bool callbacksRegistered;

    private bool fullScreenAdShowing;
    private float lastFullScreenAdClosedTime = float.NegativeInfinity;
    private bool bannerClickedLeftApp;

    // Interstitial
    private int interstitialRetryAttempt;
    private Coroutine interstitialRetryCoroutine;
    private Action interstitialClosedCallback;

    // Rewarded
    private int rewardedRetryAttempt;
    private Coroutine rewardedRetryCoroutine;
    private Action rewardedCallback;
    private Action rewardedClosedCallback;
    private bool rewardedEarned;

    // Banner
    private bool bannerCreated;
    private bool bannerWanted;
    private bool bannerSuppressed;   // Tạm ẩn khi mở panel che banner (VD Panel - Subscription)

    // App Open
    private int appOpenRetryAttempt;
    private Coroutine appOpenRetryCoroutine;
    private bool firstSceneAppOpenHandled;
    private bool startAppOpenPending;   // vào gameplay lần đầu, đang chờ App Open load để hiện

    #endregion


    #region PROPERTIES

    public bool IsInitialized => isInitialized;
    public bool IsFullScreenAdShowing => fullScreenAdShowing;

    /// <summary>
    /// Vừa vào gameplay lần đầu và đang chờ hiện App Open. Popup tự hiện lúc vào game (VD Subscription) chờ cái này xong.
    /// </summary>
    public bool IsStartAppOpenPending => startAppOpenPending;

    #endregion


    #region UNITY METHODS

    private void Awake()
    {
        SetupInstance();
    }

    private void Start()
    {
        if (Instance != this)
            return;

        InitializeMax();

        SceneManager.sceneLoaded += OnSceneLoaded;
        IAPManager.OnVipChanged += OnVipChanged;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused || Instance != this)
            return;

        // Quay lại từ việc bấm banner thì không hiện App Open
        if (bannerClickedLeftApp)
        {
            bannerClickedLeftApp = false;
            return;
        }

        if (showAppOpenOnResume)
            ShowAppOpenAd();
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        if (callbacksRegistered)
            UnregisterCallbacks();

        SceneManager.sceneLoaded -= OnSceneLoaded;
        IAPManager.OnVipChanged -= OnVipChanged;

        Instance = null;
    }

    #endregion


    #region INITIALIZATION

    private void SetupInstance()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void InitializeMax()
    {
        if (Instance != this || initializationRequested || isInitialized)
            return;

        initializationRequested = true;
        RegisterCallbacks();
        MaxSdk.InitializeSdk();
    }

    private void OnMaxInitialized(MaxSdkBase.SdkConfiguration configuration)
    {
        if (isInitialized)
            return;

        isInitialized = true;
        Debug.Log("[MAX] SDK initialized.");

        LoadInterstitial();
        LoadRewarded();
        LoadAppOpen();

        if (showBannerOnInit || bannerWanted)
            ShowBanner();
    }

    private void RegisterCallbacks()
    {
        if (callbacksRegistered)
            return;

        callbacksRegistered = true;

        MaxSdkCallbacks.OnSdkInitializedEvent += OnMaxInitialized;

        MaxSdkCallbacks.Interstitial.OnAdLoadedEvent += OnInterstitialLoaded;
        MaxSdkCallbacks.Interstitial.OnAdLoadFailedEvent += OnInterstitialLoadFailed;
        MaxSdkCallbacks.Interstitial.OnAdDisplayedEvent += OnInterstitialDisplayed;
        MaxSdkCallbacks.Interstitial.OnAdDisplayFailedEvent += OnInterstitialDisplayFailed;
        MaxSdkCallbacks.Interstitial.OnAdHiddenEvent += OnInterstitialHidden;
        MaxSdkCallbacks.Interstitial.OnAdRevenuePaidEvent += OnAdRevenuePaid;

        MaxSdkCallbacks.Rewarded.OnAdLoadedEvent += OnRewardedLoaded;
        MaxSdkCallbacks.Rewarded.OnAdLoadFailedEvent += OnRewardedLoadFailed;
        MaxSdkCallbacks.Rewarded.OnAdDisplayedEvent += OnRewardedDisplayed;
        MaxSdkCallbacks.Rewarded.OnAdDisplayFailedEvent += OnRewardedDisplayFailed;
        MaxSdkCallbacks.Rewarded.OnAdReceivedRewardEvent += OnRewardedReceived;
        MaxSdkCallbacks.Rewarded.OnAdHiddenEvent += OnRewardedHidden;
        MaxSdkCallbacks.Rewarded.OnAdRevenuePaidEvent += OnAdRevenuePaid;

        MaxSdkCallbacks.Banner.OnAdLoadedEvent += OnBannerLoaded;
        MaxSdkCallbacks.Banner.OnAdLoadFailedEvent += OnBannerLoadFailed;
        MaxSdkCallbacks.Banner.OnAdClickedEvent += OnBannerClicked;
        MaxSdkCallbacks.Banner.OnAdRevenuePaidEvent += OnAdRevenuePaid;

        MaxSdkCallbacks.AppOpen.OnAdLoadedEvent += OnAppOpenLoaded;
        MaxSdkCallbacks.AppOpen.OnAdLoadFailedEvent += OnAppOpenLoadFailed;
        MaxSdkCallbacks.AppOpen.OnAdDisplayedEvent += OnAppOpenDisplayed;
        MaxSdkCallbacks.AppOpen.OnAdDisplayFailedEvent += OnAppOpenDisplayFailed;
        MaxSdkCallbacks.AppOpen.OnAdHiddenEvent += OnAppOpenHidden;
        MaxSdkCallbacks.AppOpen.OnAdRevenuePaidEvent += OnAdRevenuePaid;
    }

    private void UnregisterCallbacks()
    {
        callbacksRegistered = false;

        MaxSdkCallbacks.OnSdkInitializedEvent -= OnMaxInitialized;

        MaxSdkCallbacks.Interstitial.OnAdLoadedEvent -= OnInterstitialLoaded;
        MaxSdkCallbacks.Interstitial.OnAdLoadFailedEvent -= OnInterstitialLoadFailed;
        MaxSdkCallbacks.Interstitial.OnAdDisplayedEvent -= OnInterstitialDisplayed;
        MaxSdkCallbacks.Interstitial.OnAdDisplayFailedEvent -= OnInterstitialDisplayFailed;
        MaxSdkCallbacks.Interstitial.OnAdHiddenEvent -= OnInterstitialHidden;
        MaxSdkCallbacks.Interstitial.OnAdRevenuePaidEvent -= OnAdRevenuePaid;

        MaxSdkCallbacks.Rewarded.OnAdLoadedEvent -= OnRewardedLoaded;
        MaxSdkCallbacks.Rewarded.OnAdLoadFailedEvent -= OnRewardedLoadFailed;
        MaxSdkCallbacks.Rewarded.OnAdDisplayedEvent -= OnRewardedDisplayed;
        MaxSdkCallbacks.Rewarded.OnAdDisplayFailedEvent -= OnRewardedDisplayFailed;
        MaxSdkCallbacks.Rewarded.OnAdReceivedRewardEvent -= OnRewardedReceived;
        MaxSdkCallbacks.Rewarded.OnAdHiddenEvent -= OnRewardedHidden;
        MaxSdkCallbacks.Rewarded.OnAdRevenuePaidEvent -= OnAdRevenuePaid;

        MaxSdkCallbacks.Banner.OnAdLoadedEvent -= OnBannerLoaded;
        MaxSdkCallbacks.Banner.OnAdLoadFailedEvent -= OnBannerLoadFailed;
        MaxSdkCallbacks.Banner.OnAdClickedEvent -= OnBannerClicked;
        MaxSdkCallbacks.Banner.OnAdRevenuePaidEvent -= OnAdRevenuePaid;

        MaxSdkCallbacks.AppOpen.OnAdLoadedEvent -= OnAppOpenLoaded;
        MaxSdkCallbacks.AppOpen.OnAdLoadFailedEvent -= OnAppOpenLoadFailed;
        MaxSdkCallbacks.AppOpen.OnAdDisplayedEvent -= OnAppOpenDisplayed;
        MaxSdkCallbacks.AppOpen.OnAdDisplayFailedEvent -= OnAppOpenDisplayFailed;
        MaxSdkCallbacks.AppOpen.OnAdHiddenEvent -= OnAppOpenHidden;
        MaxSdkCallbacks.AppOpen.OnAdRevenuePaidEvent -= OnAdRevenuePaid;
    }

    #endregion


    #region INTERSTITIAL

    public void LoadInterstitial()
    {
        if (!isInitialized || string.IsNullOrEmpty(interstitialAdUnitId))
            return;

        MaxSdk.LoadInterstitial(interstitialAdUnitId);
    }

    public bool IsInterstitialReady()
    {
        return isInitialized && !string.IsNullOrEmpty(interstitialAdUnitId)
               && MaxSdk.IsInterstitialReady(interstitialAdUnitId);
    }

    /// <summary>
    /// Đủ điều kiện hiện interstitial: đã load, không có quảng cáo full màn hình khác,
    /// Remote Config cho phép (canShowInterstitialAd) và đã hết cooldown.
    /// </summary>
    public bool CanShowInterstitial()
    {
        if (IsVip || !IsInterstitialReady() || fullScreenAdShowing)
            return false;

        FirebaseManager firebase = FirebaseManager.Instance;

        return firebase == null
               || (firebase.canShowInterstitialAd && firebase.IsDoneCooldownInterstitialAd());
    }

    /// <summary>
    /// Hiện interstitial. onClosed LUÔN được gọi: lúc quảng cáo đóng, hoặc gọi ngay nếu không hiện được,
    /// nên cứ đặt việc tiếp theo của game (VD qua level) vào onClosed.
    /// </summary>
    public bool ShowInterstitial(Action onClosed = null)
    {
        if (!CanShowInterstitial())
        {
            onClosed?.Invoke();
            return false;
        }

        interstitialClosedCallback = onClosed;
        SetFullScreenAdShowing(true);
        MaxSdk.ShowInterstitial(interstitialAdUnitId);
        return true;
    }

    private void OnInterstitialLoaded(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        if (adUnitId != interstitialAdUnitId)
            return;

        interstitialRetryAttempt = 0;
        StopRetry(ref interstitialRetryCoroutine);
    }

    private void OnInterstitialLoadFailed(string adUnitId, MaxSdkBase.ErrorInfo errorInfo)
    {
        if (adUnitId != interstitialAdUnitId)
            return;

        Debug.LogWarning("[MAX] Interstitial load failed: " + errorInfo.Message);
        interstitialRetryAttempt++;
        ScheduleRetry(ref interstitialRetryCoroutine, interstitialRetryAttempt, LoadInterstitial);
    }

    private void OnInterstitialDisplayed(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        if (adUnitId != interstitialAdUnitId)
            return;

        FirebaseManager.Instance?.ResetInterstitialAdCooldown();
    }

    private void OnInterstitialDisplayFailed(string adUnitId, MaxSdkBase.ErrorInfo errorInfo, MaxSdkBase.AdInfo adInfo)
    {
        if (adUnitId != interstitialAdUnitId)
            return;

        Debug.LogWarning("[MAX] Interstitial display failed: " + errorInfo.Message);
        FinishInterstitial();
    }

    private void OnInterstitialHidden(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        if (adUnitId != interstitialAdUnitId)
            return;

        FinishInterstitial();
    }

    private void FinishInterstitial()
    {
        SetFullScreenAdShowing(false);
        LoadInterstitial();

        Action callback = interstitialClosedCallback;
        interstitialClosedCallback = null;
        callback?.Invoke();
    }

    #endregion


    #region REWARDED

    public void LoadRewarded()
    {
        if (!isInitialized || string.IsNullOrEmpty(rewardedAdUnitId))
            return;

        MaxSdk.LoadRewardedAd(rewardedAdUnitId);
    }

    public bool IsRewardedReady()
    {
        return isInitialized && !string.IsNullOrEmpty(rewardedAdUnitId)
               && MaxSdk.IsRewardedAdReady(rewardedAdUnitId);
    }

    /// <summary>
    /// Hiện rewarded. Trả về false nếu chưa có quảng cáo (không gọi callback nào, tự báo "chưa có quảng cáo").
    /// onRewarded: gọi SAU KHI quảng cáo đóng và người chơi đã xem đủ, để hiệu ứng nhận thưởng hiện ra cho người chơi thấy.
    /// onClosed: gọi khi quảng cáo đóng (sau onRewarded nếu có thưởng), kể cả khi không xem đủ / hiện lỗi.
    /// </summary>
    public bool ShowRewarded(Action onRewarded = null, Action onClosed = null)
    {
        if (!IsRewardedReady() || fullScreenAdShowing)
            return false;

        rewardedCallback = onRewarded;
        rewardedClosedCallback = onClosed;
        rewardedEarned = false;

        SetFullScreenAdShowing(true);
        MaxSdk.ShowRewardedAd(rewardedAdUnitId);
        return true;
    }

    private void OnRewardedLoaded(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        if (adUnitId != rewardedAdUnitId)
            return;

        rewardedRetryAttempt = 0;
        StopRetry(ref rewardedRetryCoroutine);
    }

    private void OnRewardedLoadFailed(string adUnitId, MaxSdkBase.ErrorInfo errorInfo)
    {
        if (adUnitId != rewardedAdUnitId)
            return;

        Debug.LogWarning("[MAX] Rewarded load failed: " + errorInfo.Message);
        rewardedRetryAttempt++;
        ScheduleRetry(ref rewardedRetryCoroutine, rewardedRetryAttempt, LoadRewarded);
    }

    private void OnRewardedDisplayed(string adUnitId, MaxSdkBase.AdInfo adInfo) { }

    private void OnRewardedDisplayFailed(string adUnitId, MaxSdkBase.ErrorInfo errorInfo, MaxSdkBase.AdInfo adInfo)
    {
        if (adUnitId != rewardedAdUnitId)
            return;

        Debug.LogWarning("[MAX] Rewarded display failed: " + errorInfo.Message);
        rewardedEarned = false;
        FinishRewarded();
    }

    // Chỉ ghi nhận, phần thưởng trao lúc quảng cáo đóng
    private void OnRewardedReceived(string adUnitId, MaxSdkBase.Reward reward, MaxSdkBase.AdInfo adInfo)
    {
        if (adUnitId != rewardedAdUnitId)
            return;

        rewardedEarned = true;
    }

    private void OnRewardedHidden(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        if (adUnitId != rewardedAdUnitId)
            return;

        FinishRewarded();
    }

    private void FinishRewarded()
    {
        SetFullScreenAdShowing(false);
        LoadRewarded();

        // Nhiệm vụ hằng ngày: xem đủ quảng cáo thưởng
        if (rewardedEarned)
            DailyTaskManager.AddProgress(DailyTaskType.WatchAds);

        Action onRewarded = rewardedEarned ? rewardedCallback : null;
        Action onClosed = rewardedClosedCallback;

        rewardedCallback = null;
        rewardedClosedCallback = null;
        rewardedEarned = false;

        onRewarded?.Invoke();
        onClosed?.Invoke();
    }

    #endregion


    #region BANNER

    public void ShowBanner()
    {
        bannerWanted = true;

        // VIP không có banner
        if (IsVip)
        {
            if (bannerCreated)
                MaxSdk.HideBanner(bannerAdUnitId);

            return;
        }

        if (!isInitialized || string.IsNullOrEmpty(bannerAdUnitId))
            return;

        if (!bannerCreated)
        {
            MaxSdk.CreateBanner(bannerAdUnitId, new MaxSdkBase.AdViewConfiguration(MaxSdkBase.AdViewPosition.BottomCenter));
            MaxSdk.SetBannerBackgroundColor(bannerAdUnitId, Color.clear);
            bannerCreated = true;
        }

        if (!bannerSuppressed)
            MaxSdk.ShowBanner(bannerAdUnitId);
    }

    /// <summary>
    /// Tạm ẩn banner (true) / hiện lại (false). Không đổi trạng thái bannerWanted,
    /// nên khi hiện lại chỉ hiện nếu trước đó banner đang được bật và không phải VIP.
    /// </summary>
    public void SetBannerSuppressed(bool suppressed)
    {
        bannerSuppressed = suppressed;

        if (!bannerCreated)
        {
            if (!suppressed && bannerWanted)
                ShowBanner();

            return;
        }

        if (suppressed || IsVip || !bannerWanted)
            MaxSdk.HideBanner(bannerAdUnitId);
        else
            MaxSdk.ShowBanner(bannerAdUnitId);
    }

    public void HideBanner()
    {
        bannerWanted = false;

        if (bannerCreated)
            MaxSdk.HideBanner(bannerAdUnitId);
    }

    public void DestroyBanner()
    {
        bannerWanted = false;

        if (!bannerCreated)
            return;

        MaxSdk.DestroyBanner(bannerAdUnitId);
        bannerCreated = false;
    }

    private void OnBannerLoaded(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        if (adUnitId != bannerAdUnitId)
            return;

        if (bannerWanted && !IsVip && !bannerSuppressed)
            MaxSdk.ShowBanner(bannerAdUnitId);
        else
            MaxSdk.HideBanner(bannerAdUnitId);
    }

    // Banner tự load lại, chỉ cần log
    private void OnBannerLoadFailed(string adUnitId, MaxSdkBase.ErrorInfo errorInfo)
    {
        if (adUnitId != bannerAdUnitId)
            return;

        Debug.LogWarning("[MAX] Banner load failed: " + errorInfo.Message);
    }

    // Bấm banner thì rời app, lúc quay lại không hiện App Open
    private void OnBannerClicked(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        if (adUnitId == bannerAdUnitId)
            bannerClickedLeftApp = true;
    }

    #endregion


    #region APP OPEN

    public void LoadAppOpen()
    {
        if (!isInitialized || string.IsNullOrEmpty(openAdUnitId))
            return;

        MaxSdk.LoadAppOpenAd(openAdUnitId);
    }

    public bool IsAppOpenReady()
    {
        return isInitialized && !string.IsNullOrEmpty(openAdUnitId)
               && MaxSdk.IsAppOpenAdReady(openAdUnitId);
    }

    /// <summary>
    /// Hiện App Open nếu đã load, Remote Config cho phép (canShowOpenAd)
    /// và không vừa đóng quảng cáo full màn hình khác.
    /// Mở game: tự hiện 1 lần khi scene appOpenSceneName bật lên lần đầu (OnSceneLoaded).
    /// </summary>
    public bool ShowAppOpenAd()
    {
        if (IsVip || !IsAppOpenReady() || fullScreenAdShowing)
            return false;

        if (Time.realtimeSinceStartup - lastFullScreenAdClosedTime < appOpenGapAfterFullScreenAd)
            return false;

        FirebaseManager firebase = FirebaseManager.Instance;
        if (firebase != null && !firebase.canShowOpenAd)
            return false;

        SetFullScreenAdShowing(true);
        MaxSdk.ShowAppOpenAd(openAdUnitId);
        return true;
    }

    // Loading xong, scene gameplay vừa bật lần đầu thì hiện App Open
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (firstSceneAppOpenHandled || scene.name != appOpenSceneName)
            return;

        firstSceneAppOpenHandled = true;
        startAppOpenPending = true;
        StartCoroutine(ShowAppOpenAfterSceneRoutine());
    }

    /// <summary>
    /// Chờ Remote Config có giá trị + App Open load xong (tối đa appOpenSceneWaitTimeout giây) rồi hiện.
    /// Remote Config tắt App Open thì thôi.
    /// </summary>
    private IEnumerator ShowAppOpenAfterSceneRoutine()
    {
        float startTime = Time.realtimeSinceStartup;

        while (Time.realtimeSinceStartup - startTime <= appOpenSceneWaitTimeout)
        {
            FirebaseManager firebase = FirebaseManager.Instance;
            bool remoteConfigReady = firebase == null || firebase.IsRemoteConfigReady;

            if (remoteConfigReady && firebase != null && !firebase.canShowOpenAd)
            {
                startAppOpenPending = false;
                yield break;
            }

            if (remoteConfigReady && IsAppOpenReady())
            {
                // Hiện được thì IsFullScreenAdShowing bật trước khi tắt cờ chờ
                ShowAppOpenAd();
                startAppOpenPending = false;
                yield break;
            }

            yield return null;
        }

        startAppOpenPending = false;
        Debug.Log("[MAX] App Open chưa sẵn sàng khi vào gameplay, bỏ qua");
    }

    private void OnAppOpenLoaded(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        if (adUnitId != openAdUnitId)
            return;

        appOpenRetryAttempt = 0;
        StopRetry(ref appOpenRetryCoroutine);
    }

    private void OnAppOpenLoadFailed(string adUnitId, MaxSdkBase.ErrorInfo errorInfo)
    {
        if (adUnitId != openAdUnitId)
            return;

        Debug.LogWarning("[MAX] App Open load failed: " + errorInfo.Message);
        appOpenRetryAttempt++;
        ScheduleRetry(ref appOpenRetryCoroutine, appOpenRetryAttempt, LoadAppOpen);
    }

    private void OnAppOpenDisplayed(string adUnitId, MaxSdkBase.AdInfo adInfo) { }

    private void OnAppOpenDisplayFailed(string adUnitId, MaxSdkBase.ErrorInfo errorInfo, MaxSdkBase.AdInfo adInfo)
    {
        if (adUnitId != openAdUnitId)
            return;

        Debug.LogWarning("[MAX] App Open display failed: " + errorInfo.Message);
        SetFullScreenAdShowing(false);
        LoadAppOpen();
    }

    private void OnAppOpenHidden(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        if (adUnitId != openAdUnitId)
            return;

        SetFullScreenAdShowing(false);
        LoadAppOpen();
    }

    #endregion


    #region VIP

    // VIP (gói Subscription): không interstitial, không App Open, không banner. Rewarded vẫn xem được.
    bool IsVip => IAPManager.Instance != null && IAPManager.Instance.IsVip;

    void OnVipChanged(bool isVip)
    {
        if (!bannerCreated)
        {
            if (!isVip && bannerWanted)
                ShowBanner();

            return;
        }

        if (isVip)
            MaxSdk.HideBanner(bannerAdUnitId);
        else if (bannerWanted && !bannerSuppressed)
            MaxSdk.ShowBanner(bannerAdUnitId);
    }

    #endregion


    #region FULL SCREEN STATE

    private void SetFullScreenAdShowing(bool showing)
    {
        if (!showing && fullScreenAdShowing)
            lastFullScreenAdClosedTime = Time.realtimeSinceStartup;

        fullScreenAdShowing = showing;

        if (muteAudioDuringAds)
            AudioListener.pause = showing;
    }

    #endregion


    #region RETRY AND REVENUE

    private void ScheduleRetry(ref Coroutine routine, int attempt, Action loadAction)
    {
        StopRetry(ref routine);

        float delay = Mathf.Min(64f, Mathf.Max(1f, retryBaseDelay) * Mathf.Pow(2f, Mathf.Min(attempt - 1, 6)));
        routine = StartCoroutine(RetryAfterDelay(delay, loadAction));
    }

    private IEnumerator RetryAfterDelay(float delay, Action loadAction)
    {
        yield return new WaitForSecondsRealtime(delay);
        loadAction?.Invoke();
    }

    private void StopRetry(ref Coroutine routine)
    {
        if (routine == null)
            return;

        StopCoroutine(routine);
        routine = null;
    }

    /// <summary>
    /// Gửi doanh thu quảng cáo lên Firebase (event chuẩn ad_impression).
    /// Đi qua FirebaseManager nên Firebase chưa sẵn sàng thì được giữ lại gửi bù.
    /// </summary>
    private void OnAdRevenuePaid(string adUnitId, MaxSdkBase.AdInfo adInfo)
    {
        if (adInfo == null || FirebaseManager.Instance == null)
            return;

        FirebaseManager.Instance.LogEvent("ad_impression", new[]
        {
            new Parameter("ad_platform", "AppLovin"),
            new Parameter("ad_source", adInfo.NetworkName ?? ""),
            new Parameter("ad_unit_name", adUnitId ?? ""),
            new Parameter("ad_format", adInfo.AdFormat ?? ""),
            new Parameter("value", adInfo.Revenue),
            new Parameter("currency", "USD")
        });
    }

    #endregion
}