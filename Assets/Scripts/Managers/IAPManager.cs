using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Purchasing;

/// <summary>
/// Phần thưởng của 1 gói IAP.
/// </summary>
public class IAPReward
{
    public int coin;
    public int fillBed;
    public int clearTray;
    public int shuffleCats;
    public bool oneTimeOnly;    // chỉ mua được 1 lần (Starter Pack)

    public IAPReward(int coin, int fillBed = 0, int clearTray = 0, int shuffleCats = 0, bool oneTimeOnly = false)
    {
        this.coin = coin;
        this.fillBed = fillBed;
        this.clearTray = clearTray;
        this.shuffleCats = shuffleCats;
        this.oneTimeOnly = oneTimeOnly;
    }
}

/// <summary>
/// Quản lý mua hàng Unity IAP. Mọi gói là Consumable.
/// Phần thưởng được cộng NGAY trong ProcessPurchase (kể cả giao dịch treo được store trả lại lúc mở game),
/// sau đó mới gọi callback thành công để panel chạy hiệu ứng.
/// Nút mua dùng IAPPurchase (gắn lên nút) hoặc gọi thẳng PurchaseButtonClick(productId, ...).
/// </summary>
public class IAPManager : MonoBehaviour, IStoreListener
{
    #region VARIABLES

    public static IAPManager Instance;

    // Product ID khai báo trên Google Play Console / App Store Connect
    public const string STARTER_PACK = "starter_pack";

    public const string BUY_COIN_1000 = "buy_coin_1000";
    public const string BUY_COIN_5000 = "buy_coin_5000";
    public const string BUY_COIN_10000 = "buy_coin_10000";
    public const string BUY_COIN_20000 = "buy_coin_20000";
    public const string BUY_COIN_50000 = "buy_coin_50000";

    public const string BUY_FILL_BED_1 = "buy_fill_bed_1";
    public const string BUY_CLEAR_TRAY_1 = "buy_clear_tray_1";
    public const string BUY_SHUFFLE_CATS_1 = "buy_shuffle_cats_1";

    public const string BUY_POWER_UP_PACK_1 = "buy_power_up_pack_1";
    public const string BUY_POWER_UP_PACK_3 = "buy_power_up_pack_3";
    public const string BUY_POWER_UP_PACK_5 = "buy_power_up_pack_5";

    // Gói VIP (Subscription). Dùng thử 3 ngày của gói tuần cài trên store (Google Play: Free trial offer,
    // App Store: Introductory offer), code chỉ hiển thị.
    public const string SUB_WEEKLY = "vip_weekly";
    public const string SUB_YEARLY = "vip_yearly";

    const string VIP_EXPIRE_KEY = "vipExpireTicks";      // hạn VIP lưu offline (UTC ticks)
    const string VIP_EDITOR_KEY = "vipEditorActive";     // Editor: giả lập đã mua VIP

    const string ONE_TIME_KEY_PREFIX = "IAPPurchased_";

    [Tooltip("Chỉ trong Unity Editor: gói 1 lần (Starter Pack) mua lại được để test")]
    [SerializeField] bool allowRepurchaseInEditor = true;
    const string POWER_UP_COUNT_KEY_PREFIX = "PowerUpCount_";   // trùng key của PowerUpManager

    /// <summary>
    /// Phần thưởng từng gói: sửa số lượng ở đây. Giá đặt trên store (giá USD gợi ý ghi bên cạnh).
    /// </summary>
    public static readonly Dictionary<string, IAPReward> Rewards = new Dictionary<string, IAPReward>
    {
        { STARTER_PACK, new IAPReward(2000, 2, 2, 2, true) },          // $1.99 - mua 1 lần

        { BUY_COIN_1000, new IAPReward(1000) },                         // $0.99
        { BUY_COIN_5000, new IAPReward(5000) },                         // $4.99
        { BUY_COIN_10000, new IAPReward(10000) },                        // $9.99
        { BUY_COIN_20000, new IAPReward(20000) },                        // $19.99
        { BUY_COIN_50000, new IAPReward(50000) },                        // $49.99

        { BUY_FILL_BED_1, new IAPReward(0, fillBed: 1) },               // $0.99
        { BUY_CLEAR_TRAY_1, new IAPReward(0, clearTray: 1) },           // $0.99
        { BUY_SHUFFLE_CATS_1, new IAPReward(0, shuffleCats: 1) },       // $0.99

        { BUY_POWER_UP_PACK_1, new IAPReward(0, 1, 1, 1) },             // $1.99
        { BUY_POWER_UP_PACK_3, new IAPReward(0, 3, 3, 3) },             // $4.99
        { BUY_POWER_UP_PACK_5, new IAPReward(0, 5, 5, 5) },             // $7.99
    };

    /// <summary>
    /// Mua thành công và đã cộng thưởng (HUD / panel cập nhật xu, nút power-up, ẩn Starter Pack...).
    /// </summary>
    public static event Action<string, IAPReward> OnPurchaseCompleted;

    /// <summary>
    /// Store khởi tạo xong (đã có giá thật), các nút cập nhật lại text giá.
    /// </summary>
    public static event Action OnStoreInitialized;

    /// <summary>
    /// Trạng thái VIP thay đổi (mua xong / hết hạn) - Ads ẩn banner, Options ẩn nút VIP...
    /// </summary>
    public static event Action<bool> OnVipChanged;

    private IStoreController m_Controller;
    private IAppleExtensions m_AppleExtensions;

    private bool m_PurchaseInProgress;
    private string m_PendingProductId;

    private Action<PurchaseEventArgs> SucessEvent;
    private Action<Product, PurchaseFailureReason> FailEvent;

    #endregion


    #region PROPERTIES

    public bool isInitialized { get; private set; } = false;
    public bool IsPurchaseInProgress => m_PurchaseInProgress;

    // Starter Pack còn mua được (dùng để ẩn nút / panel Starter Pack)
    public bool CanBuyStarterPack => !IsOneTimePurchased(STARTER_PACK);

    #endregion


    #region UNITY METHODS

    public void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        InitializePurchasing();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    #endregion


    #region INITIALIZATION

    void InitializePurchasing()
    {
        var module = StandardPurchasingModule.Instance();

        // Editor dùng FakeStore: hiện hộp thoại chọn mua thành công / thất bại để test
        module.useFakeStoreUIMode = FakeStoreUIMode.StandardUser;

        var builder = ConfigurationBuilder.Instance(module);

        foreach (string productId in Rewards.Keys)
            builder.AddProduct(productId, ProductType.Consumable);

        builder.AddProduct(SUB_WEEKLY, ProductType.Subscription);
        builder.AddProduct(SUB_YEARLY, ProductType.Subscription);

        UnityPurchasing.Initialize(this, builder);
    }

    public void OnInitialized(IStoreController controller, IExtensionProvider extensions)
    {
        Debug.Log("[IAP] Initialized.");

        m_Controller = controller;
        m_AppleExtensions = extensions.GetExtension<IAppleExtensions>();

        // iOS "Ask to Buy": giao dịch chờ phụ huynh duyệt
        m_AppleExtensions.RegisterPurchaseDeferredListener(OnDeferred);

        isInitialized = true;

        // Đọc lại hạn VIP từ receipt của store (gia hạn / hủy / hết hạn khi đang offline)
        RefreshVipFromStore();

        OnStoreInitialized?.Invoke();
    }

    public void OnInitializeFailed(InitializationFailureReason error)
    {
        OnInitializeFailed(error, null);
    }

    public void OnInitializeFailed(InitializationFailureReason error, string message)
    {
        switch (error)
        {
            case InitializationFailureReason.AppNotKnown:
                Debug.LogError("[IAP] Is your App correctly uploaded on the relevant publisher console? " + message);
                break;
            case InitializationFailureReason.PurchasingUnavailable:
                Debug.LogWarning("[IAP] Billing disabled! " + message);
                break;
            case InitializationFailureReason.NoProductsAvailable:
                Debug.LogWarning("[IAP] No products available for purchase! " + message);
                break;
            default:
                Debug.LogWarning($"[IAP] Initialize failed: {error} {message}");
                break;
        }
    }

    private void OnDeferred(Product item)
    {
        Debug.Log("[IAP] Purchase deferred: " + item.definition.id);
    }

    #endregion


    #region PURCHASE METHODS

    /// <summary>
    /// Mua gói. sucessEvent gọi sau khi đã cộng thưởng, failEvent gọi khi lỗi / hủy / không mua được
    /// (luôn gọi 1 trong 2 để nút mở lại).
    /// </summary>
    public void PurchaseButtonClick(string productId, Action<PurchaseEventArgs> sucessEvent = null,
        Action<Product, PurchaseFailureReason> failEvent = null)
    {
        if (m_PurchaseInProgress)
        {
            Debug.Log("[IAP] Please wait, purchase in progress");
            failEvent?.Invoke(null, PurchaseFailureReason.ExistingPurchasePending);
            return;
        }

        if (IsSubscription(productId) && IsVip)
        {
            Debug.LogWarning("[IAP] Đã là VIP: " + productId);
            failEvent?.Invoke(null, PurchaseFailureReason.DuplicateTransaction);
            return;
        }

        if (!Rewards.ContainsKey(productId) && !IsSubscription(productId))
        {
            Debug.LogError("[IAP] Unknown product id " + productId);
            failEvent?.Invoke(null, PurchaseFailureReason.ProductUnavailable);
            return;
        }

        if (IsOneTimePurchased(productId))
        {
            Debug.LogWarning("[IAP] Gói chỉ mua được 1 lần: " + productId);
            failEvent?.Invoke(null, PurchaseFailureReason.DuplicateTransaction);
            return;
        }

        Product product = GetProduct(productId);
        if (product == null || !product.availableToPurchase)
        {
            failEvent?.Invoke(product, isInitialized ? PurchaseFailureReason.ProductUnavailable : PurchaseFailureReason.PurchasingUnavailable);
            return;
        }

        m_PurchaseInProgress = true;
        m_PendingProductId = productId;
        SucessEvent = sucessEvent;
        FailEvent = failEvent;

        m_Controller.InitiatePurchase(product);
    }

    public PurchaseProcessingResult ProcessPurchase(PurchaseEventArgs e)
    {
        string productId = e.purchasedProduct.definition.id;

        if (IsSubscription(productId))
        {
            OnSubscriptionPurchased(e.purchasedProduct);
            LogPurchase(productId, e.purchasedProduct);
            Debug.Log("[IAP] Subscribed: " + productId);
        }
        else if (Rewards.TryGetValue(productId, out IAPReward reward))
        {
            GrantRewards(productId, reward);
            LogPurchase(productId, e.purchasedProduct);
            OnPurchaseCompleted?.Invoke(productId, reward);
            Debug.Log("[IAP] Purchased: " + productId);
        }
        else
        {
            Debug.LogWarning("[IAP] Unknown purchased product: " + productId);
        }

        // Giao dịch treo từ lần trước (store trả lại lúc mở game) thì không có callback của nút
        if (m_PurchaseInProgress && productId == m_PendingProductId)
        {
            Action<PurchaseEventArgs> callback = SucessEvent;
            ClearPending();
            callback?.Invoke(e);
        }

        return PurchaseProcessingResult.Complete;
    }

    public void OnPurchaseFailed(Product i, PurchaseFailureReason p)
    {
        Debug.LogWarning($"[IAP] Purchase failed: {i?.definition.id} - {p}");

        Action<Product, PurchaseFailureReason> callback = FailEvent;
        ClearPending();
        callback?.Invoke(i, p);
    }

    void ClearPending()
    {
        m_PurchaseInProgress = false;
        m_PendingProductId = null;
        SucessEvent = null;
        FailEvent = null;
    }

    #endregion


    #region REWARD METHODS

    /// <summary>
    /// Cộng xu + lượt power-up (lưu ngay). Không chạy hiệu ứng, panel tự chạy trong callback thành công.
    /// </summary>
    void GrantRewards(string productId, IAPReward reward)
    {
        if (reward.coin > 0)
            DataManager.Instance.SaveCoinData(DataManager.Instance.LoadCoinData() + reward.coin);

        AddPowerUp(PowerUpType.FillBed, reward.fillBed);
        AddPowerUp(PowerUpType.ClearTray, reward.clearTray);
        AddPowerUp(PowerUpType.ShuffleCats, reward.shuffleCats);

        if (reward.oneTimeOnly)
        {
            PlayerPrefs.SetInt(ONE_TIME_KEY_PREFIX + productId, 1);
            PlayerPrefs.Save();
        }
    }

    // Có PowerUpManager (đang ở màn chơi) thì cộng qua manager để nút cập nhật, không thì lưu thẳng
    void AddPowerUp(PowerUpType type, int amount)
    {
        if (amount <= 0)
            return;

        if (PowerUpManager.Instance != null)
        {
            PowerUpManager.Instance.AddPowerUp(type, amount, false);
            return;
        }

        string key = POWER_UP_COUNT_KEY_PREFIX + type;
        PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, 0) + amount);
        PlayerPrefs.Save();
    }

    void LogPurchase(string productId, Product product)
    {
        if (FirebaseManager.Instance == null)
            return;

        decimal price = product.metadata != null ? product.metadata.localizedPrice : 0m;
        string currency = product.metadata != null ? product.metadata.isoCurrencyCode : "";

        FirebaseManager.Instance.LogEvent("iap_purchase", new[]
        {
            new Firebase.Analytics.Parameter("product_id", productId),
            new Firebase.Analytics.Parameter("value", (double)price),
            new Firebase.Analytics.Parameter("currency", currency ?? "")
        });
    }

    #endregion


    #region SUBSCRIPTION METHODS

    public static bool IsSubscription(string productId)
    {
        return productId == SUB_WEEKLY || productId == SUB_YEARLY;
    }

    /// <summary>
    /// Đang là VIP: Editor dùng cờ giả lập; máy thật dùng hạn VIP đã lưu (cập nhật từ store mỗi lần mở game).
    /// </summary>
    public bool IsVip
    {
        get
        {
#if UNITY_EDITOR
            return PlayerPrefs.GetInt(VIP_EDITOR_KEY, 0) == 1;
#else
            return GetCachedVipExpire() > DateTime.UtcNow;
#endif
        }
    }

    void OnSubscriptionPurchased(Product product)
    {
#if UNITY_EDITOR
        PlayerPrefs.SetInt(VIP_EDITOR_KEY, 1);
        PlayerPrefs.Save();
#else
        // Chưa đọc được hạn từ receipt thì tạm tính theo gói (store sẽ cập nhật lại lần mở game sau)
        DateTime expire = GetExpireDate(product);
        if (expire <= DateTime.UtcNow)
            expire = DateTime.UtcNow.AddDays(product.definition.id == SUB_YEARLY ? 365 : 7);

        SaveVipExpire(expire);
#endif
        OnVipChanged?.Invoke(true);
    }

    /// <summary>
    /// Đọc receipt 2 gói VIP, lấy hạn xa nhất. Không còn gói nào thì hết VIP.
    /// </summary>
    void RefreshVipFromStore()
    {
#if !UNITY_EDITOR
        bool wasVip = IsVip;
        DateTime latestExpire = DateTime.MinValue;

        foreach (string subId in new[] { SUB_WEEKLY, SUB_YEARLY })
        {
            Product product = m_Controller.products.WithID(subId);
            DateTime expire = GetExpireDate(product);

            if (expire > latestExpire)
                latestExpire = expire;
        }

        SaveVipExpire(latestExpire);

        if (wasVip != IsVip)
            OnVipChanged?.Invoke(IsVip);
#endif
    }

    // Hạn của gói (UTC) theo receipt, không có / không hợp lệ thì MinValue
    DateTime GetExpireDate(Product product)
    {
        if (product == null || !product.hasReceipt || string.IsNullOrEmpty(product.receipt))
            return DateTime.MinValue;

        try
        {
            SubscriptionManager subscriptionManager = new SubscriptionManager(product, null);
            SubscriptionInfo info = subscriptionManager.getSubscriptionInfo();

            if (info.IsSubscribed() != Result.True || info.IsExpired() == Result.True)
                return DateTime.MinValue;

            return info.getExpireDate();
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[IAP] Read subscription failed: " + exception.Message);
            return DateTime.MinValue;
        }
    }

    void SaveVipExpire(DateTime expireUtc)
    {
        PlayerPrefs.SetString(VIP_EXPIRE_KEY, expireUtc.Ticks.ToString());
        PlayerPrefs.Save();
    }

    DateTime GetCachedVipExpire()
    {
        return long.TryParse(PlayerPrefs.GetString(VIP_EXPIRE_KEY, ""), out long ticks)
            ? new DateTime(ticks, DateTimeKind.Utc)
            : DateTime.MinValue;
    }

    #endregion


    #region QUERY METHODS

    public Product GetProduct(string productID)
    {
        if (m_Controller == null)
        {
            Debug.LogWarning("[IAP] Purchasing is not initialized");
            return null;
        }

        Product product = m_Controller.products.WithID(productID);
        if (product == null)
            Debug.LogWarning("[IAP] No product has id " + productID);

        return product;
    }

    /// <summary>
    /// Giá theo tiền tệ máy người chơi, store chưa sẵn sàng thì trả về null (nút dùng giá USD dự phòng).
    /// </summary>
    public string GetLocalizedPrice(string productId)
    {
        if (m_Controller == null)
            return null;

        Product product = m_Controller.products.WithID(productId);
        return product != null && product.metadata != null ? product.metadata.localizedPriceString : null;
    }

    public bool IsOneTimePurchased(string productId)
    {
#if UNITY_EDITOR
        // Editor: cho mua lại gói 1 lần (Starter Pack) thoải mái để test
        if (allowRepurchaseInEditor)
            return false;
#endif

        return Rewards.TryGetValue(productId, out IAPReward reward) && reward.oneTimeOnly
               && PlayerPrefs.GetInt(ONE_TIME_KEY_PREFIX + productId, 0) == 1;
    }

    #endregion


    #region TEST METHODS

    [ContextMenu("Test/Toggle VIP (Editor)")]
    public void TestToggleVip()
    {
        bool isVip = PlayerPrefs.GetInt(VIP_EDITOR_KEY, 0) == 1;
        PlayerPrefs.SetInt(VIP_EDITOR_KEY, isVip ? 0 : 1);
        PlayerPrefs.Save();

        OnVipChanged?.Invoke(!isVip);
        Debug.Log("[IAP] Test: VIP = " + !isVip);
    }

    [ContextMenu("Test/Reset Starter Pack")]
    public void TestResetStarterPack()
    {
        PlayerPrefs.DeleteKey(ONE_TIME_KEY_PREFIX + STARTER_PACK);
        PlayerPrefs.Save();
        Debug.Log("[IAP] Test: đã cho mua lại Starter Pack");
    }

    #endregion
}