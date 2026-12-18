using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.UI;

/// <summary>
/// Panel Starter Pack: hiện phần thưởng (lấy từ IAPManager.Rewards), giá thật theo tiền tệ máy,
/// giá gốc gạch ngang (tính theo % giảm), nút mua 1 lần.
/// Ưu đãi mở từ level unlockLevel (4): tới level đó thì tự hiện panel 1 lần.
/// Thời hạn offerDurationDays (3 ngày) bắt đầu tính từ lần ĐẦU TIÊN panel hiện lên. Hết hạn thì ưu đãi biến mất (hoặc lặp lại nếu bật repeatWhenExpired).
/// Mua xong: đóng panel, ẩn nút Starter Pack ngoài màn chơi (GameManager). Gán OnClick các nút trong Editor.
/// </summary>
public class StarterPackPanel : PanelBaseUIController
{
    #region VARIABLES

    const string OFFER_START_KEY = "starterPackOfferStart";   // thời điểm bắt đầu ưu đãi (UTC, DateTime.ToBinary)
    const string AUTO_SHOWN_KEY = "starterPackAutoShown";     // đã tự hiện lần đầu chưa

    [Header("--- OFFER ---")]
    [Tooltip("Level bắt đầu có ưu đãi (tự hiện panel lần đầu ở level này)")]
    [SerializeField] int unlockLevel = 4;
    [Tooltip("Thời hạn ưu đãi (ngày), tính từ lần đầu panel hiện lên")]
    [SerializeField] float offerDurationDays = 3f;
    [Tooltip("Hết hạn thì bắt đầu lại thời hạn mới (bỏ tick = ưu đãi biến mất hẳn)")]
    [SerializeField] bool repeatWhenExpired = false;
    [Tooltip("Chờ thêm sau khi không còn panel / quảng cáo nào đang hiện rồi mới tự hiện (giây)")]
    [SerializeField] float autoShowDelay = 1f;
    [Tooltip("Chỉ trong Unity Editor: luôn có Starter Pack (bỏ qua level, hết hạn, đã mua) để test")]
    [SerializeField] bool alwaysAvailableInEditor = true;

    [Header("--- COIN ---")]
    [Tooltip("Coin Icon ở góc trên - đích bay tới của xu")]
    [SerializeField] RectTransform coinIcon;
    [Tooltip("Amount Text - số xu hiện có")]
    [SerializeField] Text currentCoinText;
    [Tooltip("Nơi xu bung ra (ô rương xu +2000), để trống thì dùng ô phần thưởng đầu tiên")]
    [SerializeField] RectTransform coinBurstOrigin;

    [Header("--- REWARD TEXTS ---")]
    [Tooltip("Text +2000 dưới rương xu")]
    [SerializeField] Text coinAmountText;
    [Tooltip("Text +2 dưới Fill Bed (đũa)")]
    [SerializeField] Text fillBedAmountText;
    [Tooltip("Text +2 dưới Clear Tray (máy hút)")]
    [SerializeField] Text clearTrayAmountText;
    [Tooltip("Text +2 dưới Shuffle (chong chóng)")]
    [SerializeField] Text shuffleAmountText;

    [Header("--- POWER-UP FLY ---")]
    [Tooltip("Icon đũa trong ô Fill Bed - bay xuống nút power-up khi mua xong")]
    [SerializeField] Image fillBedIcon;
    [Tooltip("Icon máy hút trong ô Clear Tray")]
    [SerializeField] Image clearTrayIcon;
    [Tooltip("Icon chong chóng trong ô Shuffle")]
    [SerializeField] Image shuffleIcon;
    [SerializeField] float powerUpFlyDuration = 0.6f;
    [Tooltip("Độ lệch thời gian giữa các icon")]
    [SerializeField] float powerUpFlyStagger = 0.1f;
    [Tooltip("Độ cong đường bay (đơn vị UI, bay vòng lên rồi rơi xuống)")]
    [SerializeField] float powerUpFlyArcHeight = 150f;
    [SerializeField] float powerUpFlyEndScale = 0.6f;
    [Tooltip("(Không bắt buộc) Các ô phần thưởng - nảy lần lượt khi panel hiện")]
    [SerializeField] RectTransform[] rewardItems;

    [Header("--- PRICE ---")]
    [Tooltip("Giá USD hiện tạm khi store chưa trả về giá thật")]
    [SerializeField] float priceInUsd = 1.99f;
    [Tooltip("% giảm giá (hiện trên banner, dùng để tính giá gốc gạch ngang)")]
    [Range(1, 99)][SerializeField] int discountPercent = 80;
    [Tooltip("Text giá gốc gạch ngang (VD $9.99)")]
    [SerializeField] Text originalPriceText;
    [Tooltip("Text giá sau giảm cạnh chữ Now only (VD $1.99)")]
    [SerializeField] Text priceText;
    [Tooltip("(Không bắt buộc) Text trên banner, VD BEST VALUE -80%")]
    [SerializeField] Text discountText;

    [Header("--- REMAINING TIME ---")]
    [Tooltip("Text thời gian trong Remaining Time (VD 2d 14h / 14h 25m)")]
    [SerializeField] Text remainingTimeText;

    [Header("--- BUTTONS ---")]
    [Tooltip("Button - Buy")]
    [SerializeField] Button buyButton;
    [Tooltip("Text trên nút Buy, hiện dạng Buy $1.99")]
    [SerializeField] Text buyButtonText;
    [Tooltip("Button - Close")]
    [SerializeField] Button closeButton;

    [Header("--- BUY BUTTON PULSE ---")]
    [Tooltip("Nút Buy phóng to / thu nhỏ liên tục tới scale này (so với scale gốc)")]
    [SerializeField] float buyPulseScale = 1.08f;
    [Tooltip("Thời gian 1 lần phóng to (thu nhỏ lại cũng bằng thời gian này)")]
    [SerializeField] float buyPulseDuration = 0.5f;

    [Header("--- SHOW ANIMATION ---")]
    [SerializeField] float rewardPopDuration = 0.25f;
    [SerializeField] float rewardPopStagger = 0.08f;

    [Header("--- COIN EFFECT ---")]
    [Tooltip("Ảnh xu dùng để bay, để trống thì chép hình Coin Icon")]
    [SerializeField] Image coinEffectPrefab;
    [Tooltip("Nơi chứa xu bay (nằm trên cùng panel), để trống thì dùng chính panel")]
    [SerializeField] RectTransform coinEffectContainer;
    [SerializeField] int coinEffectCount = 12;
    [SerializeField] float coinBurstRadius = 150f;
    [SerializeField] float coinBurstDuration = 0.35f;
    [SerializeField] float coinHoldAfterBurst = 0.25f;
    [SerializeField] float coinFlyDuration = 0.6f;
    [SerializeField] float coinFlyStagger = 0.05f;
    [SerializeField] float coinFlyEndScale = 0.6f;
    [Tooltip("Xu bay xong chờ bao lâu rồi mới đóng panel (giây)")]
    [SerializeField] float hideDelayAfterClaim = 0.4f;

    [Header("--- VFX ---")]
    [SerializeField] ParticleSystem sparkleVfx;

    bool isPurchasing;
    bool isClaiming;            // mua xong, đang chạy hiệu ứng xu bay
    int displayedCoin;

    Vector3 coinIconScale = Vector3.one;
    Vector3 buyButtonScale = Vector3.one;
    Tween buyPulseTween;
    Coroutine claimCoroutine;
    readonly List<Image> coinPool = new List<Image>();
    string lastTimeText;
    Vector3[] rewardItemScales;

    #endregion


    #region UNITY METHODS

    protected override void Awake()
    {
        base.Awake();

        if (coinIcon != null)
            coinIconScale = coinIcon.localScale;

        if (buyButton != null)
            buyButtonScale = buyButton.transform.localScale;

        if (rewardItems == null)
            return;

        rewardItemScales = new Vector3[rewardItems.Length];
        for (int i = 0; i < rewardItems.Length; i++)
            rewardItemScales[i] = rewardItems[i] != null ? rewardItems[i].localScale : Vector3.one;
    }

    void OnEnable()
    {
        IAPManager.OnStoreInitialized += RefreshPrice;
    }

    protected override void OnDisable()
    {
        base.OnDisable();

        IAPManager.OnStoreInitialized -= RefreshPrice;
        StopVfx();
        StopBuyPulse();
        ResetRewardItems();
        KillCoinEffect();

        if (claimCoroutine != null)
        {
            StopCoroutine(claimCoroutine);
            claimCoroutine = null;
        }

        isClaiming = false;
    }

    private void Update()
    {
        UpdateRemainingTime();

        // Hết hạn ưu đãi lúc đang mở panel (không lặp lại) thì đóng
        if (!isPurchasing && !isClaiming && !repeatWhenExpired && IsOfferStarted() && GetOfferRemaining() <= TimeSpan.Zero
            && !IsOfferAvailable(GameManager.Instance != null ? GameManager.Instance.PlayingLevelNumber : unlockLevel))
        {
            Hide();

            if (GameManager.Instance != null)
                GameManager.Instance.RefreshStarterPackButton();
        }
    }

    #endregion


    #region PANEL METHODS

    /// <summary>
    /// Gán vào OnClick của nút Starter Pack trên màn hình chơi. Đã mua rồi thì không mở.
    /// </summary>
    public void ShowStarterPack()
    {
        int level = GameManager.Instance != null ? GameManager.Instance.PlayingLevelNumber : unlockLevel;
        if (!IsOfferAvailable(level))
            return;

        isPurchasing = false;
        isClaiming = false;

        displayedCoin = DataManager.Instance.LoadCoinData();
        UpdateCoinText(displayedCoin);

        RefreshRewards();
        RefreshPrice();
        UpdateRemainingTime();
        SetButtonsInteractable(true);

        ShowDelay();
    }

    public override void Show()
    {
        // Lần đầu panel hiện lên thì bắt đầu đếm thời hạn ưu đãi
        StartOfferIfNeeded();

        base.Show();
        PlayVfx();
        PlayRewardPop();
        StartBuyPulse();
    }

    public override void Hide()
    {
        SetButtonsInteractable(false);
        StopVfx();
        base.Hide();
    }

    #endregion


    #region OFFER METHODS

    /// <summary>
    /// Ưu đãi còn không: chưa mua, đủ level, chưa hết hạn (hoặc lặp lại khi hết hạn).
    /// </summary>
    public bool IsOfferAvailable(int level)
    {
#if UNITY_EDITOR
        if (alwaysAvailableInEditor)
            return true;
#endif

        if (IAPManager.Instance != null && !IAPManager.Instance.CanBuyStarterPack)
            return false;

        if (level < unlockLevel)
            return false;

        if (!IsOfferStarted())
            return true;

        return repeatWhenExpired || GetOfferRemaining() > TimeSpan.Zero;
    }

    /// <summary>
    /// Bắt đầu đếm thời hạn (chỉ lần đầu panel hiện lên).
    /// </summary>
    void StartOfferIfNeeded()
    {
        if (IsOfferStarted())
            return;

        PlayerPrefs.SetString(OFFER_START_KEY, DateTime.UtcNow.ToBinary().ToString());
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Thời điểm (giờ máy) ưu đãi hết hạn, dùng cho thông báo "sắp hết hạn".
    /// false nếu ưu đãi chưa bắt đầu / đã mua / đã hết / bật lặp lại.
    /// </summary>
    public bool TryGetOfferEndTime(int level, out DateTime endLocalTime)
    {
        endLocalTime = DateTime.MinValue;

        if (repeatWhenExpired || !IsOfferStarted() || !IsOfferAvailable(level))
            return false;

        if (IAPManager.Instance != null && !IAPManager.Instance.CanBuyStarterPack)
            return false;

        TimeSpan remaining = GetOfferRemaining();
        if (remaining <= TimeSpan.Zero)
            return false;

        endLocalTime = DateTime.Now + remaining;
        return true;
    }

    bool IsOfferStarted()
    {
        return PlayerPrefs.HasKey(OFFER_START_KEY);
    }

    DateTime GetOfferStartTime()
    {
        string saved = PlayerPrefs.GetString(OFFER_START_KEY, "");
        return long.TryParse(saved, out long binary) ? DateTime.FromBinary(binary) : DateTime.UtcNow;
    }

    /// <summary>
    /// Thời gian ưu đãi còn lại. Bật lặp lại thì tính trong chu kỳ hiện tại.
    /// </summary>
    TimeSpan GetOfferRemaining()
    {
        TimeSpan duration = TimeSpan.FromDays(Mathf.Max(0.01f, offerDurationDays));

        if (!IsOfferStarted())
            return duration;

        TimeSpan elapsed = DateTime.UtcNow - GetOfferStartTime();
        if (elapsed < TimeSpan.Zero)
            elapsed = TimeSpan.Zero;

        if (repeatWhenExpired)
            elapsed = TimeSpan.FromTicks(elapsed.Ticks % duration.Ticks);

        return duration - elapsed;
    }

    /// <summary>
    /// GameManager chạy sau mỗi lần load level: tới unlockLevel lần đầu thì chờ không còn panel / quảng cáo
    /// nào đang hiện (Daily Bonus, popup thử thách...) rồi tự hiện Starter Pack (1 lần duy nhất).
    /// </summary>
    public IEnumerator AutoShowRoutine(int level)
    {
        if (PlayerPrefs.GetInt(AUTO_SHOWN_KEY, 0) == 1 || !IsOfferAvailable(level))
            yield break;

        while (true)
        {
            if (!IsOfferAvailable(level))
                yield break;

            if (!IsBlockedByOtherUI())
            {
                // Chờ thêm (lâu hơn Daily Bonus) để Daily Bonus tự hiện trước, vẫn trống thì mới hiện
                yield return new WaitForSecondsRealtime(autoShowDelay);

                if (!IsBlockedByOtherUI())
                    break;
            }

            yield return null;
        }

        PlayerPrefs.SetInt(AUTO_SHOWN_KEY, 1);
        PlayerPrefs.Save();

        ShowStarterPack();
    }

    bool IsBlockedByOtherUI()
    {
        if (PanelBaseUIController.HasOpenPanel)
            return true;

        // Panel - Subscription đang chờ tự hiện lúc vào game thì để nó hiện trước
        if (SubscriptionPanel.IsAutoShowPending)
            return true;

        if (ChallengeManager.Instance != null && ChallengeManager.Instance.HasPendingIntro)
            return true;

        return MaxAdManager.Instance != null && MaxAdManager.Instance.IsFullScreenAdShowing;
    }

    #endregion


    #region BUTTON METHODS

    /// <summary>
    /// Gán vào OnClick của Button - Buy.
    /// </summary>
    public void OnBuyButtonClick()
    {
        if (isPurchasing || isClaiming || IAPManager.Instance == null)
            return;

        isPurchasing = true;
        SetButtonsInteractable(false);

        IAPManager.Instance.PurchaseButtonClick(IAPManager.STARTER_PACK, OnPurchaseSuccessful, OnPurchaseFailed);
    }

    /// <summary>
    /// Gán vào OnClick của Button - Close. Đang chờ store thì không cho đóng.
    /// </summary>
    public void OnCloseButtonClick()
    {
        if (isPurchasing || isClaiming)
            return;

        Hide();
    }

    // Xu + power-up đã được IAPManager cộng, ở đây chạy hiệu ứng xu bay rồi đóng panel
    void OnPurchaseSuccessful(PurchaseEventArgs args)
    {
        isPurchasing = false;

        if (this == null || !gameObject.activeInHierarchy)
            return;

        isClaiming = true;
        SetButtonsInteractable(false);

        claimCoroutine = StartCoroutine(ClaimRoutine(displayedCoin, DataManager.Instance.LoadCoinData()));
    }

    /// <summary>
    /// Xu bay lên + power-up bay xuống nút cùng lúc. hidePanel = false (test): xong thì giữ panel, mở lại nút.
    /// </summary>
    IEnumerator ClaimRoutine(int fromCoin, int toCoin, bool hidePanel = true)
    {
        RectTransform origin = coinBurstOrigin != null ? coinBurstOrigin
            : rewardItems != null && rewardItems.Length > 0 ? rewardItems[0] : null;

        // Xu bung ra xong thì power-up mới bắt đầu bay xuống nút (xu vẫn bay lên song song), chờ cả hai xong
        bool isCoinDone = true;
        float powerUpDelay = 0f;

        if (coinIcon != null && origin != null && toCoin > fromCoin)
        {
            isCoinDone = false;
            powerUpDelay = coinBurstDuration;
            StartCoroutine(CoinEffectRoutine(origin, fromCoin, toCoin, () => isCoinDone = true));
        }
        else
        {
            SoundManager.Play(SoundGroup.UI, SoundNames.CLAIM_COIN);
            displayedCoin = toCoin;
            UpdateCoinText(displayedCoin);
        }

        bool isPowerUpDone = false;
        StartCoroutine(FlyPowerUpsAndNotify(powerUpDelay, () => isPowerUpDone = true));

        while (!isCoinDone || !isPowerUpDone)
            yield return null;

        claimCoroutine = null;
        isClaiming = false;

        if (!hidePanel)
        {
            SetButtonsInteractable(true);
            yield break;
        }

        if (hideDelayAfterClaim > 0f)
            yield return new WaitForSecondsRealtime(hideDelayAfterClaim);

        Hide();
    }

    void OnPurchaseFailed(Product product, PurchaseFailureReason reason)
    {
        isPurchasing = false;

        if (this == null || !gameObject.activeInHierarchy)
            return;

        SetButtonsInteractable(true);
    }

    #endregion


    #region REFRESH METHODS

    // Số lượng phần thưởng lấy từ IAPManager.Rewards (sửa 1 chỗ là UI đổi theo)
    void RefreshRewards()
    {
        if (!IAPManager.Rewards.TryGetValue(IAPManager.STARTER_PACK, out IAPReward reward))
            return;

        SetAmountText(coinAmountText, reward.coin);
        SetAmountText(fillBedAmountText, reward.fillBed);
        SetAmountText(clearTrayAmountText, reward.clearTray);
        SetAmountText(shuffleAmountText, reward.shuffleCats);
    }

    /// <summary>
    /// Giá thật theo tiền tệ máy (store chưa sẵn sàng thì giá USD dự phòng), giá gốc = giá / (1 - % giảm).
    /// </summary>
    void RefreshPrice()
    {
        Product product = IAPManager.Instance != null && IAPManager.Instance.isInitialized
            ? IAPManager.Instance.GetProduct(IAPManager.STARTER_PACK)
            : null;

        bool hasStorePrice = product != null && product.metadata != null
                             && !string.IsNullOrEmpty(product.metadata.localizedPriceString);

        float keepRatio = 1f - discountPercent / 100f;

        string price;
        string originalPrice;

        if (hasStorePrice)
        {
            price = product.metadata.localizedPriceString;
            originalPrice = FormatPrice(product.metadata.localizedPrice / (decimal)keepRatio, product.metadata.isoCurrencyCode);
        }
        else
        {
            price = FormatUsd(priceInUsd);
            originalPrice = FormatUsd(priceInUsd / keepRatio);
        }

        if (priceText != null)
            priceText.text = price;

        if (originalPriceText != null)
            originalPriceText.text = originalPrice;

        if (buyButtonText != null)
            buyButtonText.text = MultiLanguageManager.TranslateFormat("starterpack.buy", "Buy {0}", price);

        if (discountText != null)
            discountText.text = MultiLanguageManager.TranslateFormat("starterpack.best_value", "BEST VALUE -{0}%", discountPercent);
    }

    // Đếm ngược thời hạn ưu đãi: 2d 14h / 14h 25m / 25m 10s
    void UpdateRemainingTime()
    {
        if (remainingTimeText == null)
            return;

        TimeSpan remaining = GetOfferRemaining();
        if (remaining < TimeSpan.Zero)
            remaining = TimeSpan.Zero;

        string text;
        if (remaining.TotalDays >= 1)
            text = $"{remaining.Days}d {remaining.Hours:D2}h";
        else if (remaining.TotalHours >= 1)
            text = $"{remaining.Hours}h {remaining.Minutes:D2}m";
        else
            text = $"{remaining.Minutes}m {remaining.Seconds:D2}s";

        if (text == lastTimeText)
            return;

        lastTimeText = text;
        remainingTimeText.text = text;
    }

    // Nút bấm được thì Buy zoom liên tục, bị khóa (đang mua / xu bay / đóng panel) thì dừng
    void SetButtonsInteractable(bool interactable)
    {
        if (buyButton != null)
            buyButton.interactable = interactable;

        if (closeButton != null)
            closeButton.interactable = interactable;

        if (interactable)
            StartBuyPulse();
        else
            StopBuyPulse();
    }

    void StartBuyPulse()
    {
        if (buyButton == null || !buyButton.interactable || isPurchasing || isClaiming || !gameObject.activeInHierarchy)
            return;

        StopBuyPulse();

        Transform buttonTransform = buyButton.transform;
        buttonTransform.localScale = buyButtonScale;

        buyPulseTween = buttonTransform.DOScale(buyButtonScale * buyPulseScale, buyPulseDuration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetUpdate(true);
    }

    void StopBuyPulse()
    {
        if (buyPulseTween == null)
            return;

        buyPulseTween.Kill();
        buyPulseTween = null;

        if (buyButton != null)
            buyButton.transform.localScale = buyButtonScale;
    }

    #endregion


    #region ANIMATION METHODS

    // Các ô phần thưởng lần lượt phóng to từ 0
    void PlayRewardPop()
    {
        if (rewardItems == null)
            return;

        for (int i = 0; i < rewardItems.Length; i++)
        {
            RectTransform item = rewardItems[i];
            if (item == null)
                continue;

            item.DOKill();
            item.localScale = Vector3.zero;
            item.DOScale(rewardItemScales[i], rewardPopDuration)
                .SetDelay(i * rewardPopStagger)
                .SetEase(Ease.OutBack)
                .SetUpdate(true);
        }
    }

    void ResetRewardItems()
    {
        if (rewardItems == null || rewardItemScales == null)
            return;

        for (int i = 0; i < rewardItems.Length; i++)
        {
            if (rewardItems[i] == null)
                continue;

            rewardItems[i].DOKill();
            rewardItems[i].localScale = rewardItemScales[i];
        }
    }

    #endregion


    #region COIN EFFECT METHODS

    /// <summary>
    /// Xu bung ra quanh ô rương xu rồi lần lượt bay lên Coin Icon, số xu tăng dần theo từng đồng.
    /// </summary>
    IEnumerator CoinEffectRoutine(RectTransform origin, int fromCoin, int toCoin, Action onComplete)
    {
        RectTransform container = coinEffectContainer != null ? coinEffectContainer : (RectTransform)transform;

        Vector3 startPos = container.InverseTransformPoint(GetWorldCenter(origin));
        Vector3 targetPos = container.InverseTransformPoint(GetWorldCenter(coinIcon));

        int coinCount = Mathf.Max(1, coinEffectCount);
        List<Image> coins = new List<Image>(coinCount);

        for (int i = 0; i < coinCount; i++)
        {
            Image coin = GetCoinFromPool(container);
            coin.rectTransform.DOKill();
            coin.rectTransform.localPosition = startPos;
            coin.rectTransform.localScale = Vector3.zero;
            coins.Add(coin);
        }

        // Chờ 1 frame cho qua frame khựng (lưu PlayerPrefs, tạo xu), tránh tween bung ra bị "nuốt"
        yield return null;

        int arrivedCount = 0;

        for (int i = 0; i < coinCount; i++)
        {
            Image coin = coins[i];
            RectTransform coinRect = coin.rectTransform;
            Vector3 burstPos = startPos + (Vector3)(UnityEngine.Random.insideUnitCircle * coinBurstRadius);

            Sequence coinFly = DOTween.Sequence().SetUpdate(true).SetTarget(coinRect);

            coinFly.Append(coinRect.DOScale(Vector3.one, coinBurstDuration).SetEase(Ease.OutBack));
            coinFly.Join(coinRect.DOLocalMove(burstPos, coinBurstDuration).SetEase(Ease.OutQuad));
            coinFly.AppendInterval(coinHoldAfterBurst + i * coinFlyStagger);
            coinFly.Append(coinRect.DOLocalMove(targetPos, coinFlyDuration).SetEase(Ease.InQuad));
            coinFly.Join(coinRect.DOScale(Vector3.one * coinFlyEndScale, coinFlyDuration).SetEase(Ease.InQuad));
            coinFly.OnComplete(() =>
            {
                coin.gameObject.SetActive(false);

                arrivedCount++;
                OnCoinArrived(fromCoin, toCoin, arrivedCount, coinCount);

                if (arrivedCount < coinCount)
                    return;

                displayedCoin = toCoin;
                UpdateCoinText(displayedCoin);
                onComplete?.Invoke();
            });
        }
    }

    void OnCoinArrived(int fromCoin, int toCoin, int arrivedIndex, int coinCount)
    {
        SoundManager.Play(SoundGroup.UI, SoundNames.CLAIM_COIN);

        displayedCoin = fromCoin + Mathf.RoundToInt((toCoin - fromCoin) * (float)arrivedIndex / coinCount);
        UpdateCoinText(displayedCoin);

        coinIcon.DOKill();
        coinIcon.localScale = coinIconScale;
        coinIcon.DOPunchScale(coinIconScale * 0.2f, 0.15f, 1).SetUpdate(true);
    }

    Image GetCoinFromPool(RectTransform container)
    {
        foreach (Image pooledCoin in coinPool)
        {
            if (!pooledCoin.gameObject.activeSelf)
            {
                pooledCoin.gameObject.SetActive(true);
                pooledCoin.rectTransform.SetAsLastSibling();
                return pooledCoin;
            }
        }

        Image template = coinEffectPrefab != null ? coinEffectPrefab : coinIcon.GetComponent<Image>();
        Image coin = CreateCoinImage(template, container);

        coin.gameObject.SetActive(true);
        coinPool.Add(coin);
        return coin;
    }

    /// <summary>
    /// Tạo xu "sạch" (chỉ RectTransform + Image), chép hình từ template để không mang theo Animator / script khác.
    /// </summary>
    Image CreateCoinImage(Image template, RectTransform container)
    {
        GameObject coinObject = new GameObject("Coin Effect", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        coinObject.layer = container.gameObject.layer;

        RectTransform rect = (RectTransform)coinObject.transform;
        rect.SetParent(container, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = template.rectTransform.rect.size;
        rect.localScale = Vector3.zero;
        rect.SetAsLastSibling();

        Image coin = coinObject.GetComponent<Image>();
        coin.sprite = template.sprite;
        coin.color = template.color;
        coin.material = template.material;
        coin.preserveAspect = template.preserveAspect;
        coin.raycastTarget = false;

        return coin;
    }

    void KillCoinEffect()
    {
        foreach (Image coin in coinPool)
        {
            coin.rectTransform.DOKill();
            coin.gameObject.SetActive(false);
        }

        if (coinIcon != null)
        {
            coinIcon.DOKill();
            coinIcon.localScale = coinIconScale;
        }
    }

    void UpdateCoinText(int coin)
    {
        if (currentCoinText != null)
            currentCoinText.text = coin.ToString();
    }

    Vector3 GetWorldCenter(RectTransform rect)
    {
        return rect.TransformPoint(rect.rect.center);
    }

    #endregion


    #region POWER-UP FLY METHODS

    /// <summary>
    /// Mỗi power-up có trong gói: icon bay vòng từ ô phần thưởng xuống nút power-up tương ứng, tới nơi nút nảy.
    /// Lượt power-up đã được IAPManager cộng, đây chỉ là hiệu ứng.
    /// </summary>
    IEnumerator FlyPowerUpsRoutine()
    {
        if (PowerUpManager.Instance == null || !IAPManager.Rewards.TryGetValue(IAPManager.STARTER_PACK, out IAPReward reward))
            yield break;

        int flyingCount = 0;
        int index = 0;

        if (reward.fillBed > 0 && FlyPowerUp(fillBedIcon, PowerUpType.FillBed, index++ * powerUpFlyStagger, () => flyingCount--))
            flyingCount++;

        if (reward.clearTray > 0 && FlyPowerUp(clearTrayIcon, PowerUpType.ClearTray, index++ * powerUpFlyStagger, () => flyingCount--))
            flyingCount++;

        if (reward.shuffleCats > 0 && FlyPowerUp(shuffleIcon, PowerUpType.ShuffleCats, index++ * powerUpFlyStagger, () => flyingCount--))
            flyingCount++;

        while (flyingCount > 0)
            yield return null;
    }

    IEnumerator FlyPowerUpsAndNotify(float delay, Action onComplete)
    {
        // Chờ 1 frame giống hiệu ứng xu (bỏ qua frame khựng) rồi chờ xu bung xong
        yield return null;

        if (delay > 0f)
            yield return new WaitForSecondsRealtime(delay);

        yield return FlyPowerUpsRoutine();
        onComplete?.Invoke();
    }

    bool FlyPowerUp(Image sourceIcon, PowerUpType type, float delay, Action onArrived)
    {
        RectTransform target = PowerUpManager.Instance.GetButtonRect(type);
        if (sourceIcon == null || target == null)
            return false;

        RectTransform container = coinEffectContainer != null ? coinEffectContainer : (RectTransform)transform;

        Image flyIcon = CreateCoinImage(sourceIcon, container);
        flyIcon.gameObject.name = $"{type} Fly";

        RectTransform flyRect = flyIcon.rectTransform;
        Vector3 startPos = container.InverseTransformPoint(GetWorldCenter(sourceIcon.rectTransform));
        Vector3 endPos = container.InverseTransformPoint(GetWorldCenter(target));
        Vector3 controlPos = (startPos + endPos) * 0.5f + Vector3.up * powerUpFlyArcHeight;

        flyRect.localPosition = startPos;
        flyRect.localScale = Vector3.one;

        Sequence fly = DOTween.Sequence().SetUpdate(true).SetTarget(flyRect);
        fly.AppendInterval(delay);
        fly.Append(flyRect.DOPunchScale(Vector3.one * 0.2f, 0.2f, 1));

        // Đường cong Bezier bậc 2: bay vòng lên rồi rơi xuống nút
        fly.Append(DOTween.To(() => 0f, t =>
        {
            float u = 1f - t;
            flyRect.localPosition = u * u * startPos + 2f * u * t * controlPos + t * t * endPos;
            flyRect.localScale = Vector3.one * Mathf.Lerp(1f, powerUpFlyEndScale, t);
        }, 1f, powerUpFlyDuration).SetEase(Ease.InQuad));

        fly.OnComplete(() =>
        {
            Destroy(flyIcon.gameObject);

            target.DOKill(true);
            target.DOPunchScale(Vector3.one * 0.25f, 0.25f, 1).SetUpdate(true);

            onArrived?.Invoke();
        });

        fly.OnKill(() =>
        {
            if (flyIcon != null)
                Destroy(flyIcon.gameObject);
        });

        return true;
    }

    #endregion


    #region VFX METHODS

    void PlayVfx()
    {
        if (sparkleVfx == null)
            return;

        sparkleVfx.gameObject.SetActive(true);
        sparkleVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        sparkleVfx.Play(true);
    }

    void StopVfx()
    {
        if (sparkleVfx == null)
            return;

        sparkleVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    #endregion


    #region TEST METHODS

    /// <summary>
    /// Test: xóa thời hạn + trạng thái tự hiện, lần load level tiếp (từ unlockLevel) sẽ tự hiện lại.
    /// </summary>
    [ContextMenu("Test/Reset Offer")]
    public void TestResetOffer()
    {
        PlayerPrefs.DeleteKey(OFFER_START_KEY);
        PlayerPrefs.DeleteKey(AUTO_SHOWN_KEY);
        PlayerPrefs.Save();
        Debug.Log("[StarterPackPanel] Test: đã reset ưu đãi Starter Pack");
    }

    /// <summary>
    /// Test: cho ưu đãi còn 1 phút để xem lúc hết hạn.
    /// </summary>
    [ContextMenu("Test/Expire In 1 Minute")]
    public void TestExpireInOneMinute()
    {
        DateTime start = DateTime.UtcNow - TimeSpan.FromDays(offerDurationDays) + TimeSpan.FromMinutes(1);
        PlayerPrefs.SetString(OFFER_START_KEY, start.ToBinary().ToString());
        PlayerPrefs.Save();
        Debug.Log("[StarterPackPanel] Test: ưu đãi còn 1 phút");
    }

    /// <summary>
    /// Test: chạy hiệu ứng như khi mua thành công (xu bay + power-up bay xuống nút), giữ nguyên panel,
    /// KHÔNG cộng xu / power-up thật. Gọi khi đang Play và panel đang hiện.
    /// </summary>
    [ContextMenu("Test/Claim Effect")]
    public void TestClaimEffect()
    {
        if (!Application.isPlaying || !gameObject.activeInHierarchy || isPurchasing || isClaiming)
        {
            Debug.LogWarning("[StarterPackPanel] Chỉ test được khi đang Play, panel đang hiện và không đang mua");
            return;
        }

        int rewardCoin = IAPManager.Rewards.TryGetValue(IAPManager.STARTER_PACK, out IAPReward reward) ? reward.coin : 0;

        isClaiming = true;
        SetButtonsInteractable(false);

        // Chỉ tăng số hiển thị, lần mở panel sau sẽ load lại số xu thật
        claimCoroutine = StartCoroutine(ClaimRoutine(displayedCoin, displayedCoin + rewardCoin, false));
    }

    [ContextMenu("Test/Show Panel")]
    public void TestShowPanel()
    {
        if (!Application.isPlaying)
            return;

        isPurchasing = false;
        isClaiming = false;
        displayedCoin = DataManager.Instance.LoadCoinData();
        UpdateCoinText(displayedCoin);
        RefreshRewards();
        RefreshPrice();
        UpdateRemainingTime();
        SetButtonsInteractable(true);
        ShowDelay();
    }

    #endregion


    #region HELPER METHODS

    void SetAmountText(Text text, int amount)
    {
        if (text != null)
            text.text = $"+{amount}";
    }

    string FormatUsd(float value)
    {
        return "$" + value.ToString("0.00");
    }

    // Giá gốc theo tiền tệ của store: USD dạng $9.99, tiền tệ khác dạng 125,000 VND
    string FormatPrice(decimal value, string isoCurrencyCode)
    {
        if (string.IsNullOrEmpty(isoCurrencyCode) || isoCurrencyCode == "USD")
            return "$" + value.ToString("0.00");

        bool hasDecimals = value < 1000m;
        return value.ToString(hasDecimals ? "N2" : "N0") + " " + isoCurrencyCode;
    }

    #endregion
}