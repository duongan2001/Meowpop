using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Analytics;
using Firebase.Extensions;
using Firebase.RemoteConfig;
using UnityEngine;

public class FirebaseManager : MonoBehaviour
{
    #region VARIABLES

    public static FirebaseManager Instance;

    // Remote Config đã có giá trị (lấy từ server hoặc dùng giá trị lưu lần trước / mặc định khi fetch lỗi)
    public static event Action OnRemoteConfigReady;

    [Header("--- FIREBASE ---")]
    public bool isFirebaseReady;

    [Header("--- REMOTE CONFIG ---")]
    public bool canShowOpenAd = false;
    public bool canShowInterstitialAd = false;
    public float interstitialAdCooldown = 50f;
    public float interstitialAdCooldown_ing;

    [Tooltip("Mở game là bắt đầu đếm cooldown luôn (không cho hiện interstitial ngay khi vừa vào game)")]
    public bool startCooldownOnLaunch = true;

    [Tooltip("Khoảng cách tối thiểu giữa 2 lần lấy data từ server (giờ). Trong khoảng này Firebase trả về data đã lưu, không gọi server")]
    public float fetchIntervalHours = 24f;

    [Tooltip("Bật khi test trong Unity Editor: mỗi lần Play đều lấy data mới từ Remote Config, bỏ qua giới hạn 1 ngày. " +
             "Chỉ có tác dụng trong Editor, bản build trên máy luôn 1 ngày 1 lần (lỡ quên tắt cũng không sao)")]
    public bool isEditorTesting;

    private const string OPEN_AD_KEY = "canShowOpenAd";
    private const string INTERSTITIAL_AD_KEY = "canShowInterstitialAd";
    private const string INTERSTITIAL_COOLDOWN_KEY = "interstitialAdCooldown";

    private const int MAX_PENDING_EVENTS = 50;

    private bool isRemoteConfigInitialized;
    private bool isFetchingRemoteConfig;
    private bool isRemoteConfigReady;

    // Event gọi trước khi Firebase sẵn sàng thì giữ lại, sẵn sàng rồi gửi bù
    private readonly List<KeyValuePair<string, Parameter[]>> pendingEvents = new List<KeyValuePair<string, Parameter[]>>();

    #endregion


    #region PROPERTIES

    public bool IsRemoteConfigReady => isRemoteConfigReady;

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

        if (startCooldownOnLaunch)
            ResetInterstitialAdCooldown();

        InitializeFirebase();
    }

    private void Update()
    {
        if (interstitialAdCooldown_ing > 0f)
            interstitialAdCooldown_ing = Mathf.Max(0f, interstitialAdCooldown_ing - Time.unscaledDeltaTime);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    #endregion


    #region FIREBASE INITIALIZATION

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

    private void InitializeFirebase()
    {
        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            if (this == null || Instance != this)
                return;

            if (task.IsCanceled || task.IsFaulted)
            {
                Debug.LogError("[Firebase] Dependency check failed: " + task.Exception);
                MarkRemoteConfigReady();
                return;
            }

            if (task.Result != DependencyStatus.Available)
            {
                Debug.LogError("[Firebase] Dependencies unavailable: " + task.Result);
                MarkRemoteConfigReady();
                return;
            }

            try
            {
                // Tạo app mặc định
                _ = FirebaseApp.DefaultInstance;
                FirebaseAnalytics.SetAnalyticsCollectionEnabled(true);
                isFirebaseReady = true;
                Debug.Log("[Firebase] Initialized successfully.");

                SendPendingEvents();
                InitializeRemoteConfig();
            }
            catch (Exception exception)
            {
                isFirebaseReady = false;
                Debug.LogError("[Firebase] Initialization failed: " + exception);
                MarkRemoteConfigReady();
            }
        });
    }

    #endregion


    #region ANALYTICS

    public void LogEvent(string eventName)
    {
        LogEvent(eventName, null);
    }

    public void LogEvent(string eventName, string parameterName, long value)
    {
        LogEvent(eventName, new[] { new Parameter(parameterName, value) });
    }

    public void LogEvent(string eventName, string parameterName, string value)
    {
        LogEvent(eventName, new[] { new Parameter(parameterName, value) });
    }

    /// <summary>
    /// Gửi event (tên event / tham số: chữ thường, số, gạch dưới, tối đa 40 ký tự).
    /// Firebase chưa sẵn sàng thì giữ lại, sẵn sàng rồi gửi bù.
    /// </summary>
    public void LogEvent(string eventName, Parameter[] parameters)
    {
        if (string.IsNullOrWhiteSpace(eventName))
            return;

        if (!isFirebaseReady)
        {
            if (pendingEvents.Count < MAX_PENDING_EVENTS)
                pendingEvents.Add(new KeyValuePair<string, Parameter[]>(eventName, parameters));

            return;
        }

        try
        {
            if (parameters == null || parameters.Length == 0)
                FirebaseAnalytics.LogEvent(eventName);
            else
                FirebaseAnalytics.LogEvent(eventName, parameters);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[Firebase] LogEvent failed: " + exception.Message);
        }
    }

    private void SendPendingEvents()
    {
        if (pendingEvents.Count == 0)
            return;

        List<KeyValuePair<string, Parameter[]>> events = new List<KeyValuePair<string, Parameter[]>>(pendingEvents);
        pendingEvents.Clear();

        foreach (KeyValuePair<string, Parameter[]> pendingEvent in events)
            LogEvent(pendingEvent.Key, pendingEvent.Value);
    }

    #endregion


    #region REMOTE CONFIG

    private void InitializeRemoteConfig()
    {
        if (!isFirebaseReady || isRemoteConfigInitialized)
            return;

        isRemoteConfigInitialized = true;

        var defaults = new Dictionary<string, object>
        {
            { OPEN_AD_KEY, canShowOpenAd },
            { INTERSTITIAL_AD_KEY, canShowInterstitialAd },
            { INTERSTITIAL_COOLDOWN_KEY, (double)Mathf.Max(0f, interstitialAdCooldown) }
        };

        FirebaseRemoteConfig.DefaultInstance.SetDefaultsAsync(defaults)
            .ContinueWithOnMainThread(task =>
            {
                if (this == null || Instance != this)
                    return;

                if (task.IsFaulted || task.IsCanceled)
                {
                    Debug.LogWarning("[Firebase] Remote Config defaults failed: " + task.Exception);
                    MarkRemoteConfigReady();
                    return;
                }

                // Giá trị đã activate từ lần mở game trước (hoặc mặc định)
                ApplyRemoteConfigValues();
                FetchRemoteConfigData();
            });
    }

    /// <summary>
    /// Lấy data Remote Config. Mặc định 1 ngày 1 lần (fetchIntervalHours): chưa đủ 24h kể từ lần lấy thành công trước
    /// thì Firebase dùng data đã lưu, không gọi server. forceFetch = true hoặc isEditorTesting (trong Editor): bỏ qua thời gian chờ.
    /// </summary>
    private void FetchRemoteConfigData(bool forceFetch = false)
    {
        if (!isFirebaseReady || isFetchingRemoteConfig)
            return;

        isFetchingRemoteConfig = true;

        bool ignoreInterval = forceFetch || (isEditorTesting && Application.isEditor);

        TimeSpan fetchInterval = ignoreInterval
            ? TimeSpan.Zero
            : TimeSpan.FromHours(Mathf.Max(0f, fetchIntervalHours));

        FirebaseRemoteConfig.DefaultInstance.FetchAsync(fetchInterval)
            .ContinueWithOnMainThread(fetchTask =>
            {
                if (this == null || Instance != this)
                    return;

                if (fetchTask.IsCanceled || fetchTask.IsFaulted)
                {
                    isFetchingRemoteConfig = false;
                    Debug.LogWarning("[Firebase] Remote Config fetch failed: " + fetchTask.Exception);
                    MarkRemoteConfigReady();
                    return;
                }

                FirebaseRemoteConfig.DefaultInstance.ActivateAsync()
                    .ContinueWithOnMainThread(activateTask =>
                    {
                        if (this == null || Instance != this)
                            return;

                        isFetchingRemoteConfig = false;

                        if (activateTask.IsCanceled || activateTask.IsFaulted)
                            Debug.LogWarning("[Firebase] Remote Config activation failed: " + activateTask.Exception);
                        else
                        {
                            ApplyRemoteConfigValues();
                            Debug.Log("[Firebase] Remote Config applied.");
                        }

                        MarkRemoteConfigReady();
                    });
            });
    }

    private void ApplyRemoteConfigValues()
    {
        if (!isFirebaseReady)
            return;

        FirebaseRemoteConfig config = FirebaseRemoteConfig.DefaultInstance;
        canShowOpenAd = config.GetValue(OPEN_AD_KEY).BooleanValue;
        canShowInterstitialAd = config.GetValue(INTERSTITIAL_AD_KEY).BooleanValue;
        interstitialAdCooldown = Mathf.Max(0f, (float)config.GetValue(INTERSTITIAL_COOLDOWN_KEY).DoubleValue);

        Debug.Log($"[Firebase] OpenAd={canShowOpenAd}, Interstitial={canShowInterstitialAd}, Cooldown={interstitialAdCooldown}s");
    }

    // Báo 1 lần duy nhất: dù fetch thành công hay lỗi, Ads vẫn biết để dùng giá trị hiện có
    private void MarkRemoteConfigReady()
    {
        if (isRemoteConfigReady)
            return;

        isRemoteConfigReady = true;
        OnRemoteConfigReady?.Invoke();
    }

    #endregion


    #region TEST METHODS

    [ContextMenu("Test Force Fetch Remote Config")]
    private void TestForceFetchRemoteConfig()
    {
        if (!Application.isPlaying || !isFirebaseReady)
        {
            Debug.LogWarning("[Firebase] Chỉ test được khi đang Play và Firebase đã sẵn sàng");
            return;
        }

        FetchRemoteConfigData(true);
    }

    #endregion


    #region INTERSTITIAL COOLDOWN

    public void ResetInterstitialAdCooldown()
    {
        interstitialAdCooldown_ing = Mathf.Max(0f, interstitialAdCooldown);
    }

    public bool IsDoneCooldownInterstitialAd()
    {
        return interstitialAdCooldown_ing <= 0f;
    }

    #endregion
}