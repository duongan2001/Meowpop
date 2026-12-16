using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 1 ô hàng IAP trong Shop. Nút mua gắn component IAPPurchase (giá + gọi mua), ô này chỉ để
/// tự điền số lượng (+1 / +3 / +1000) và nảy lên khi mua xong.
/// </summary>
[Serializable]
public class ShopItem
{
    [Tooltip("Product ID, VD buy_fill_bed_1, buy_power_up_pack_3, buy_coin_1000 (trùng productId của IAPPurchase trên nút)")]
    public string productId;
    [Tooltip("Object Power-up N / Coin N - nảy lên khi mua xong, xu bay ra từ đây")]
    public RectTransform root;
    [Tooltip("Text Amount trên icon, tự điền +1 / +1000")]
    public Text amountText;
}

/// <summary>
/// Panel Shop: mục Power-ups (6 gói IAP) + mục Coins (1 ô xu free bằng quảng cáo thưởng + 5 gói xu IAP).
/// Mua IAP qua IAPPurchase gắn trên từng nút, IAPManager cộng thưởng; panel chỉ chạy hiệu ứng khi mua xong.
/// Gán OnClick các nút trong Editor.
/// </summary>
public class ShopPanel : PanelBaseUIController
{
    #region VARIABLES

    const string FREE_COIN_DATE_KEY = "shopFreeCoinDate";
    const string FREE_COIN_COUNT_KEY = "shopFreeCoinCount";

    [Header("--- COIN (không bắt buộc) ---")]
    [Tooltip("Coin Icon ở góc trên - đích bay tới của xu. Để trống thì không có hiệu ứng xu bay")]
    [SerializeField] RectTransform coinIcon;
    [Tooltip("Amount Text - số xu hiện có")]
    [SerializeField] Text coinAmountText;

    [Header("--- IAP ITEMS ---")]
    [Tooltip("6 ô Power-up + 5 ô Coin mua bằng tiền thật")]
    [SerializeField] ShopItem[] items;

    [Header("--- FREE COIN (AD) ---")]
    [SerializeField] int freeCoinAmount = 50;
    [Tooltip("Số lần nhận xu free mỗi ngày (0 = không giới hạn)")]
    [SerializeField] int freeCoinDailyLimit = 0;
    [Tooltip("Object ô xu free - nảy lên khi nhận, xu bay ra từ đây")]
    [SerializeField] RectTransform freeCoinRoot;
    [Tooltip("Text +50 trên icon")]
    [SerializeField] Text freeCoinAmountText;
    [Tooltip("Nút Free (xem quảng cáo)")]
    [SerializeField] Button freeCoinButton;
    [SerializeField] float freeCoinPulseScale = 1.1f;
    [SerializeField] float freeCoinPulseDuration = 0.5f;

    [Header("--- BUTTONS ---")]
    [Tooltip("Button - Close")]
    [SerializeField] Button closeButton;

    [Header("--- COIN EFFECT ---")]
    [Tooltip("Ảnh xu dùng để bay, để trống thì chép hình Coin Icon")]
    [SerializeField] Image coinEffectPrefab;
    [Tooltip("Nơi chứa xu bay (nằm trên cùng panel), để trống thì dùng chính panel")]
    [SerializeField] RectTransform coinEffectContainer;
    [SerializeField] int coinEffectCount = 10;
    [SerializeField] float coinBurstRadius = 120f;
    [SerializeField] float coinBurstDuration = 0.3f;
    [SerializeField] float coinHoldAfterBurst = 0.2f;
    [SerializeField] float coinFlyDuration = 0.55f;
    [SerializeField] float coinFlyStagger = 0.05f;
    [SerializeField] float coinFlyEndScale = 0.6f;

    bool isWatchingAd;
    int displayedCoin;

    Vector3 coinIconScale = Vector3.one;
    Vector3 freeCoinButtonScale = Vector3.one;
    Tween freeCoinPulseTween;
    Coroutine coinEffectCoroutine;
    readonly List<Image> coinPool = new List<Image>();

    #endregion


    #region PROPERTIES

    int TodayFreeCoinCount
    {
        get
        {
            if (PlayerPrefs.GetString(FREE_COIN_DATE_KEY, "") != DateTime.Now.ToString("yyyyMMdd"))
                return 0;

            return PlayerPrefs.GetInt(FREE_COIN_COUNT_KEY, 0);
        }
    }

    bool CanClaimFreeCoin => freeCoinDailyLimit <= 0 || TodayFreeCoinCount < freeCoinDailyLimit;

    #endregion


    #region UNITY METHODS

    protected override void Awake()
    {
        base.Awake();

        if (coinIcon != null)
            coinIconScale = coinIcon.localScale;

        if (freeCoinButton != null)
            freeCoinButtonScale = freeCoinButton.transform.localScale;
    }

    void OnEnable()
    {
        IAPManager.OnPurchaseCompleted += OnIAPPurchaseCompleted;
    }

    protected override void OnDisable()
    {
        base.OnDisable();

        IAPManager.OnPurchaseCompleted -= OnIAPPurchaseCompleted;
        StopFreeCoinPulse();
        KillCoinEffect();

        // Xu đã lưu, hiệu ứng dở thì lần mở sau hiện đúng số
        displayedCoin = DataManager.Instance.LoadCoinData();
    }

    #endregion


    #region PANEL METHODS

    /// <summary>
    /// Gán vào OnClick của nút Shop: cập nhật xu, số lượng các gói rồi hiện panel.
    /// </summary>
    public void ShowShop()
    {
        isWatchingAd = false;

        displayedCoin = DataManager.Instance.LoadCoinData();
        UpdateCoinText(displayedCoin);

        RefreshItems();
        RefreshFreeCoin();

        if (closeButton != null)
            closeButton.interactable = true;

        ShowDelay();
    }

    public override void Show()
    {
        base.Show();
        StartFreeCoinPulse();
    }

    public override void Hide()
    {
        StopFreeCoinPulse();
        base.Hide();
    }

    #endregion


    #region BUTTON METHODS

    /// <summary>
    /// Gán vào OnClick của nút Free: xem đủ quảng cáo thưởng thì nhận xu.
    /// </summary>
    public void OnFreeCoinButtonClick()
    {
        if (isWatchingAd || !CanClaimFreeCoin)
            return;

        MaxAdManager adManager = MaxAdManager.Instance;

        if (adManager == null)
        {
            Debug.LogWarning("[ShopPanel] Chưa có MaxAdManager trong scene");
            OnAdNotAvailable();
            return;
        }

        isWatchingAd = true;
        SetFreeCoinInteractable(false);
        StopFreeCoinPulse();

        if (closeButton != null)
            closeButton.interactable = false;

        bool isShowing = adManager.ShowRewarded(OnFreeCoinRewarded, OnFreeCoinAdClosed);

        if (!isShowing)
        {
            isWatchingAd = false;
            OnAdNotAvailable();
        }
    }

    /// <summary>
    /// Gán vào OnClick của Button - Close. Đang xem quảng cáo thì không cho đóng.
    /// </summary>
    public void OnCloseButtonClick()
    {
        if (isWatchingAd)
            return;

        Hide();
    }

    #endregion


    #region PURCHASE METHODS

    // IAPManager đã cộng thưởng, ở đây chạy hiệu ứng ở ô vừa mua
    void OnIAPPurchaseCompleted(string productId, IAPReward reward)
    {
        if (!gameObject.activeInHierarchy)
            return;

        ShopItem item = GetItem(productId);
        RectTransform origin = item != null ? item.root : null;

        PunchItem(origin);

        int toCoin = DataManager.Instance.LoadCoinData();

        if (reward.coin > 0 && coinIcon != null && origin != null)
            PlayCoinEffect(origin, displayedCoin, toCoin);
        else
        {
            SoundManager.Play(SoundGroup.UI, SoundNames.CLAIM_COIN);
            displayedCoin = toCoin;
            UpdateCoinText(displayedCoin);
        }
    }

    ShopItem GetItem(string productId)
    {
        if (items == null)
            return null;

        foreach (ShopItem item in items)
        {
            if (item != null && item.productId == productId)
                return item;
        }

        return null;
    }

    void PunchItem(RectTransform root)
    {
        if (root == null)
            return;

        root.DOKill(true);
        root.DOPunchScale(Vector3.one * 0.15f, 0.3f, 1).SetUpdate(true);
    }

    #endregion


    #region FREE COIN METHODS

    // Xem đủ quảng cáo (gọi sau khi quảng cáo đóng): cộng xu + hiệu ứng
    void OnFreeCoinRewarded()
    {
        isWatchingAd = false;

        string today = DateTime.Now.ToString("yyyyMMdd");
        PlayerPrefs.SetInt(FREE_COIN_COUNT_KEY, TodayFreeCoinCount + 1);
        PlayerPrefs.SetString(FREE_COIN_DATE_KEY, today);

        int fromCoin = displayedCoin;
        int toCoin = DataManager.Instance.LoadCoinData() + freeCoinAmount;
        DataManager.Instance.SaveCoinData(toCoin);
        PlayerPrefs.Save();

        if (!gameObject.activeInHierarchy)
            return;

        PunchItem(freeCoinRoot);

        if (coinIcon != null && freeCoinRoot != null)
            PlayCoinEffect(freeCoinRoot, fromCoin, toCoin);
        else
        {
            SoundManager.Play(SoundGroup.UI, SoundNames.CLAIM_COIN);
            displayedCoin = toCoin;
            UpdateCoinText(displayedCoin);
        }

        AfterFreeCoinAd();
    }

    // Quảng cáo đóng (gọi sau OnFreeCoinRewarded nếu có thưởng)
    void OnFreeCoinAdClosed()
    {
        if (!isWatchingAd)
            return;

        isWatchingAd = false;
        AfterFreeCoinAd();
    }

    void AfterFreeCoinAd()
    {
        if (!gameObject.activeInHierarchy)
            return;

        if (closeButton != null)
            closeButton.interactable = true;

        RefreshFreeCoin();
        StartFreeCoinPulse();
    }

    // Chưa có quảng cáo: nút Free lắc nhẹ báo hiệu
    void OnAdNotAvailable()
    {
        if (closeButton != null)
            closeButton.interactable = true;

        RefreshFreeCoin();

        if (freeCoinButton == null)
            return;

        StopFreeCoinPulse();

        Transform buttonTransform = freeCoinButton.transform;
        buttonTransform.DOKill(true);
        buttonTransform.localScale = freeCoinButtonScale;
        buttonTransform.DOShakePosition(0.3f, new Vector3(15f, 0f, 0f), 20, 0f)
            .SetUpdate(true)
            .OnComplete(StartFreeCoinPulse);
    }

    void StartFreeCoinPulse()
    {
        if (freeCoinButton == null || isWatchingAd || !CanClaimFreeCoin || !gameObject.activeInHierarchy)
            return;

        StopFreeCoinPulse();

        Transform buttonTransform = freeCoinButton.transform;
        buttonTransform.localScale = freeCoinButtonScale;

        freeCoinPulseTween = buttonTransform.DOScale(freeCoinButtonScale * freeCoinPulseScale, freeCoinPulseDuration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetUpdate(true);
    }

    void StopFreeCoinPulse()
    {
        if (freeCoinPulseTween == null)
            return;

        freeCoinPulseTween.Kill();
        freeCoinPulseTween = null;

        if (freeCoinButton != null)
            freeCoinButton.transform.localScale = freeCoinButtonScale;
    }

    void SetFreeCoinInteractable(bool interactable)
    {
        if (freeCoinButton != null)
            freeCoinButton.interactable = interactable;
    }

    #endregion


    #region REFRESH METHODS

    // Số lượng trên icon lấy từ IAPManager.Rewards (sửa 1 chỗ là UI đổi theo)
    void RefreshItems()
    {
        if (items == null)
            return;

        foreach (ShopItem item in items)
        {
            if (item == null || item.amountText == null)
                continue;

            if (!IAPManager.Rewards.TryGetValue(item.productId, out IAPReward reward))
            {
                Debug.LogWarning($"[ShopPanel] Không có gói {item.productId} trong IAPManager.Rewards");
                continue;
            }

            // Gói xu hiện số xu, gói power-up hiện số lượt mỗi loại
            int amount = reward.coin > 0
                ? reward.coin
                : Mathf.Max(reward.fillBed, Mathf.Max(reward.clearTray, reward.shuffleCats));

            item.amountText.text = $"+{amount}";
        }
    }

    void RefreshFreeCoin()
    {
        if (freeCoinAmountText != null)
            freeCoinAmountText.text = $"+{freeCoinAmount}";

        SetFreeCoinInteractable(!isWatchingAd && CanClaimFreeCoin);
    }

    #endregion


    #region COIN EFFECT METHODS

    void PlayCoinEffect(RectTransform origin, int fromCoin, int toCoin)
    {
        KillCoinEffect();
        coinEffectCoroutine = StartCoroutine(CoinEffectRoutine(origin, fromCoin, toCoin));
    }

    IEnumerator CoinEffectRoutine(RectTransform origin, int fromCoin, int toCoin)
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

                coinEffectCoroutine = null;
                displayedCoin = toCoin;
                UpdateCoinText(displayedCoin);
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
        if (coinEffectCoroutine != null)
        {
            StopCoroutine(coinEffectCoroutine);
            coinEffectCoroutine = null;
        }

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

    #endregion


    #region HELPER METHODS

    void UpdateCoinText(int coin)
    {
        if (coinAmountText != null)
            coinAmountText.text = coin.ToString();
    }

    Vector3 GetWorldCenter(RectTransform rect)
    {
        return rect.TransformPoint(rect.rect.center);
    }

    #endregion
}
