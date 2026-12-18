using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Loại phần thưởng của Daily Bonus: xu, 1 loại power-up cố định,
/// hoặc RandomPowerUp (ngẫu nhiên 1 trong 3 power-up, chọn lại mỗi vòng 7 ngày).
/// </summary>
public enum DailyRewardType
{
    Coin,
    FillBed,
    ClearTray,
    ShuffleCats,
    RandomPowerUp
}

/// <summary>
/// 1 phần thưởng trong 1 ngày (VD +100 xu, +3 Fill Bed). amountText tự điền "+100".
/// </summary>
[Serializable]
public class DailyRewardItem
{
    public DailyRewardType type = DailyRewardType.Coin;
    [Min(1)] public int amount = 100;
    [Tooltip("Text số lượng (Reward Amount Area), tự điền dạng +100")]
    public Text amountText;
    [Tooltip("Icon phần thưởng (Reward Icon Area). RandomPowerUp: tự đổi sang icon power-up được chọn")]
    public Image iconImage;
}

/// <summary>
/// UI + phần thưởng của 1 ngày (Day 1 ... Day 7).
/// </summary>
[Serializable]
public class DailyBonusDay
{
    [Tooltip("Object Day N - nảy lên khi nhận")]
    public RectTransform root;
    [Tooltip("Text trong Day Title, tự điền Day N theo ngôn ngữ")]
    public Text dayTitleText;
    [Tooltip("Checked Icon - bật khi đã nhận")]
    public GameObject checkedIcon;
    [Tooltip("Image nền của ô ngày (đổi sprite: ngày hôm nay / ngày bình thường)")]
    public Image backgroundImage;
    [Tooltip("(Không bắt buộc) Sprite riêng cho ô này, VD Day 7 ô to. Để trống thì dùng sprite chung của panel")]
    public Sprite normalSpriteOverride;
    public Sprite todaySpriteOverride;
    public DailyRewardItem[] rewards;
}

/// <summary>
/// Panel Daily Bonus 7 ngày: mỗi ngày nhận 1 lần, nhận ngày kế tiếp (bỏ lỡ ngày không bị reset),
/// nhận xong Day 7 thì vòng sau quay lại Day 1.
/// Claim: nhận thường. Claim x2: xem quảng cáo thưởng, xem đủ thì nhận x2 (cả xu lẫn power-up).
/// Vào game mà hôm nay chưa nhận thì tự hiện 1 lần (GameManager chạy AutoShowRoutine), ngoài ra mở bằng nút.
/// Gán OnClick các nút trong Editor.
/// </summary>
public class DailyBonusPanel : PanelBaseUIController
{
    #region VARIABLES

    const string CLAIMED_COUNT_KEY = "dailyBonusClaimedCount";     // số ngày đã nhận trong vòng hiện tại (0..7)
    const string LAST_CLAIM_DATE_KEY = "dailyBonusLastClaimDate";  // ngày nhận gần nhất (yyyyMMdd)
    const string CYCLE_KEY = "dailyBonusCycle";                    // vòng 7 ngày đang nhận (tăng khi nhận Day 1)
    const string RANDOM_CYCLE_KEY = "dailyBonusRandomCycle";       // vòng đã chọn power-up ngẫu nhiên
    const string RANDOM_TYPE_KEY_PREFIX = "dailyBonusRandomType_"; // + index ngày: power-up được chọn

    static readonly PowerUpType[] RANDOM_POWER_UPS = { PowerUpType.FillBed, PowerUpType.ClearTray, PowerUpType.ShuffleCats };

    [Header("--- DAYS ---")]
    [Tooltip("7 ngày theo thứ tự Day 1 -> Day 7")]
    [SerializeField] DailyBonusDay[] days = new DailyBonusDay[7];

    [Header("--- COIN ---")]
    [Tooltip("Coin Icon ở góc trên - đích bay tới của xu")]
    [SerializeField] RectTransform coinIcon;
    [Tooltip("Amount Text - số xu hiện có")]
    [SerializeField] Text coinAmountText;

    [Header("--- DAY SPRITES ---")]
    [Tooltip("Sprite nền ô ngày bình thường (đã nhận / chưa tới)")]
    [SerializeField] Sprite normalDaySprite;
    [Tooltip("Sprite nền ô ngày nhận được hôm nay")]
    [SerializeField] Sprite todayDaySprite;

    [Header("--- BUTTONS ---")]
    [Tooltip("Button - Claim")]
    [SerializeField] Button claimButton;
    [Tooltip("Button - Claim X2 (xem quảng cáo)")]
    [SerializeField] Button claimX2Button;
    [Tooltip("Button - Close")]
    [SerializeField] Button closeButton;
    [SerializeField] int adMultiplier = 2;

    [Header("--- CLAIM X2 BUTTON PULSE ---")]
    [Tooltip("Nút Claim X2 phóng to / thu nhỏ liên tục tới scale này (so với scale gốc)")]
    [SerializeField] float claimX2PulseScale = 1.1f;
    [Tooltip("Thời gian 1 lần phóng to (thu nhỏ lại cũng bằng thời gian này)")]
    [SerializeField] float claimX2PulseDuration = 0.5f;

    [Header("--- CLAIM ANIMATION ---")]
    [Tooltip("Thời gian Checked Icon phóng to từ 0")]
    [SerializeField] float checkedPopDuration = 0.3f;
    [Tooltip("Nhận xong chờ bao lâu rồi mới đóng panel (cho thấy dấu tick)")]
    [SerializeField] float hideDelayAfterClaim = 0.6f;

    [Header("--- COIN EFFECT ---")]
    [Tooltip("Ảnh xu dùng để bay, để trống thì chép hình Coin Icon")]
    [SerializeField] Image coinEffectPrefab;
    [Tooltip("Nơi chứa xu bay (nằm trên cùng panel), để trống thì dùng chính panel")]
    [SerializeField] RectTransform coinEffectContainer;
    [SerializeField] int coinEffectCount = 10;
    [SerializeField] float coinBurstRadius = 150f;
    [SerializeField] float coinBurstDuration = 0.35f;
    [Tooltip("Thời gian xu nằm yên sau khi nổ xong rồi mới bắt đầu bay lên")]
    [SerializeField] float coinHoldAfterBurst = 0.25f;
    [SerializeField] float coinFlyDuration = 0.6f;
    [SerializeField] float coinFlyStagger = 0.05f;
    [SerializeField] float coinFlyEndScale = 0.6f;

    [Header("--- AUTO SHOW ---")]
    [Tooltip("Vào game mà hôm nay chưa nhận thì tự hiện panel")]
    [SerializeField] bool autoShowWhenAvailable = true;
    [Tooltip("Chỉ tự hiện từ level này trở đi (level 1 để người chơi làm quen game trước)")]
    [SerializeField] int autoShowMinLevel = 2;
    [Tooltip("Chờ thêm sau khi không còn panel / quảng cáo nào đang hiện rồi mới tự hiện (giây)")]
    [SerializeField] float autoShowDelay = 0.5f;

    [Header("--- VFX ---")]
    [SerializeField] ParticleSystem sparkleVfx;

    bool isClaiming;            // đang chạy hiệu ứng nhận
    bool isWatchingAd;          // đang xem quảng cáo Claim x2
    bool hasAutoShown;          // đã tự hiện trong lần mở game này

    Vector3 claimX2ButtonScale = Vector3.one;
    Vector3 coinIconScale = Vector3.one;
    int displayedCoin;

    // Ngày vừa nhận, chờ đóng panel mới cộng power-up (panel bị tắt giữa chừng thì vẫn cộng)
    DailyBonusDay pendingPowerUpDay;
    int pendingMultiplier = 1;

    Coroutine coinEffectCoroutine;
    readonly List<Image> coinPool = new List<Image>();
    Tween claimX2PulseTween;
    Coroutine claimCoroutine;

    #endregion


    #region PROPERTIES

    public int DayCount => days != null ? days.Length : 0;

    // Hôm nay chưa nhận
    public bool CanClaimToday => PlayerPrefs.GetString(LAST_CLAIM_DATE_KEY, "") != GetTodayString();

    /// <summary>
    /// Số ngày đã nhận đang hiển thị: nhận hết vòng (Day 7) và sang ngày mới thì về 0 (vòng mới).
    /// </summary>
    public int ClaimedCount
    {
        get
        {
            int claimed = Mathf.Clamp(PlayerPrefs.GetInt(CLAIMED_COUNT_KEY, 0), 0, DayCount);

            if (claimed >= DayCount && CanClaimToday)
                return 0;

            return claimed;
        }
    }

    // Index ngày nhận được hôm nay (0 = Day 1), -1 nếu hôm nay đã nhận
    public int TodayIndex => CanClaimToday && DayCount > 0 ? ClaimedCount : -1;

    // Vòng 7 ngày đang hiển thị: chưa nhận ngày nào của vòng mới thì là vòng kế tiếp
    int DisplayCycle
    {
        get
        {
            int cycle = PlayerPrefs.GetInt(CYCLE_KEY, 0);
            return ClaimedCount == 0 && CanClaimToday ? cycle + 1 : cycle;
        }
    }

    #endregion


    #region UNITY METHODS

    protected override void Awake()
    {
        base.Awake();

        if (claimX2Button != null)
            claimX2ButtonScale = claimX2Button.transform.localScale;

        if (coinIcon != null)
            coinIconScale = coinIcon.localScale;
    }

    protected override void OnDisable()
    {
        base.OnDisable();

        StopVfx();
        StopClaimX2Pulse();

        if (claimCoroutine != null)
        {
            StopCoroutine(claimCoroutine);
            claimCoroutine = null;
        }

        KillCoinEffect();
        isClaiming = false;

        // Đã lưu ngày nhận nhưng chưa kịp cộng power-up (panel bị tắt giữa chừng) thì cộng luôn
        GivePendingPowerUps();
    }

    #endregion


    #region PANEL METHODS

    /// <summary>
    /// Gán vào OnClick của nút Daily Bonus trên màn hình chơi: cập nhật trạng thái 7 ngày rồi hiện panel.
    /// </summary>
    public void ShowDailyBonus()
    {
        isClaiming = false;
        isWatchingAd = false;

        displayedCoin = DataManager.Instance.LoadCoinData();
        UpdateCoinText(displayedCoin);

        RefreshDays();
        RefreshButtons();
        ShowDelay();
    }

    public override void Show()
    {
        base.Show();
        PlayVfx();
        StartClaimX2Pulse();
    }

    public override void Hide()
    {
        SetButtonsInteractable(false, false);
        StopVfx();
        StopClaimX2Pulse();
        base.Hide();
    }

    /// <summary>
    /// GameManager chạy 1 lần sau khi vào game: hôm nay chưa nhận thì chờ không còn panel / quảng cáo nào
    /// đang hiện (popup thử thách, power-up mới, App Open...) rồi tự hiện panel.
    /// </summary>
    public IEnumerator AutoShowRoutine()
    {
        if (!autoShowWhenAvailable || hasAutoShown)
            yield break;

        while (true)
        {
            if (!CanClaimToday || !IsAutoShowLevelReached())
                yield break;

            if (!IsBlockedByOtherUI())
            {
                // Chờ thêm 1 chút, vẫn trống thì mới hiện (tránh chen vào giữa 2 panel nối tiếp nhau)
                yield return new WaitForSecondsRealtime(autoShowDelay);

                if (!IsBlockedByOtherUI() && CanClaimToday)
                    break;
            }

            yield return null;
        }

        hasAutoShown = true;
        ShowDailyBonus();
    }

    bool IsAutoShowLevelReached()
    {
        return GameManager.Instance == null || GameManager.Instance.PlayingLevelNumber >= autoShowMinLevel;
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
    /// Gán vào OnClick của Button - Claim: nhận phần thưởng hôm nay.
    /// </summary>
    public void OnClaimButtonClick()
    {
        if (isClaiming || isWatchingAd || !CanClaimToday)
            return;

        ClaimToday(1);
    }

    /// <summary>
    /// Gán vào OnClick của Button - Claim X2: xem đủ quảng cáo thưởng thì nhận x2.
    /// </summary>
    public void OnClaimX2ButtonClick()
    {
        if (isClaiming || isWatchingAd || !CanClaimToday)
            return;

        MaxAdManager adManager = MaxAdManager.Instance;

        if (adManager == null)
        {
            Debug.LogWarning("[DailyBonusPanel] Chưa có MaxAdManager trong scene");
            OnAdNotAvailable();
            return;
        }

        isWatchingAd = true;
        SetButtonsInteractable(false, false);
        StopClaimX2Pulse();

        bool isShowing = adManager.ShowRewarded(OnAdRewarded, OnAdClosed);

        if (!isShowing)
        {
            isWatchingAd = false;
            OnAdNotAvailable();
        }
    }

    /// <summary>
    /// Gán vào OnClick của Button - Close: đóng panel (chưa nhận thì lát mở lại bằng nút vẫn nhận được).
    /// </summary>
    public void OnCloseButtonClick()
    {
        if (isClaiming || isWatchingAd)
            return;

        Hide();
    }

    #endregion


    #region CLAIM METHODS

    /// <summary>
    /// Lưu ngày đã nhận ngay (thoát game giữa hiệu ứng cũng không nhận lại được), dấu tick hiện ra,
    /// chờ 1 chút rồi đóng panel và trao thưởng (power-up có hiệu ứng icon rơi vào nút).
    /// </summary>
    void ClaimToday(int multiplier)
    {
        int dayIndex = TodayIndex;
        if (dayIndex < 0 || dayIndex >= DayCount)
            return;

        isClaiming = true;
        SetButtonsInteractable(false, false);
        StopClaimX2Pulse();

        // Chốt power-up ngẫu nhiên của vòng này trước khi lưu (nhận Day 1 = bắt đầu vòng mới)
        EnsureRandomPowerUps();
        if (dayIndex == 0)
            PlayerPrefs.SetInt(CYCLE_KEY, DisplayCycle);

        // Lưu tiến trình + xu ngay
        PlayerPrefs.SetInt(CLAIMED_COUNT_KEY, dayIndex + 1);
        PlayerPrefs.SetString(LAST_CLAIM_DATE_KEY, GetTodayString());
        PlayerPrefs.Save();

        // Nhiệm vụ hằng ngày: nhận Daily Bonus
        DailyTaskManager.AddProgress(DailyTaskType.ClaimDailyBonus);

        DailyBonusDay day = days[dayIndex];
        pendingPowerUpDay = day;
        pendingMultiplier = multiplier;

        int fromCoin = displayedCoin;
        int toCoin = GiveCoins(day, multiplier);

        claimCoroutine = StartCoroutine(ClaimRoutine(day, fromCoin, toCoin));
    }

    /// <summary>
    /// Dấu tick bật lên + ô nảy, xu bung ra từ icon xu của ô rồi bay lên ô xu góc trên (nếu có xu),
    /// xong chờ 1 chút rồi đóng panel và cộng power-up.
    /// </summary>
    IEnumerator ClaimRoutine(DailyBonusDay day, int fromCoin, int toCoin)
    {
        PopCheckedIcon(day);

        if (day.root != null)
        {
            day.root.DOKill(true);
            day.root.DOPunchScale(Vector3.one * 0.15f, 0.3f, 1).SetUpdate(true);
        }

        if (toCoin > fromCoin)
        {
            bool isCoinDone = false;
            PlayCoinEffect(GetCoinBurstOrigin(day), fromCoin, toCoin, () => isCoinDone = true);

            while (!isCoinDone)
                yield return null;
        }
        else
        {
            // Không có xu (Day 3, Day 6) thì kêu 1 tiếng nhận thưởng
            SoundManager.Play(SoundGroup.UI, SoundNames.CLAIM_COIN);
        }

        if (hideDelayAfterClaim > 0f)
            yield return new WaitForSecondsRealtime(hideDelayAfterClaim);

        claimCoroutine = null;
        isClaiming = false;

        Hide();

        // Đóng panel rồi mới cộng power-up để thấy icon rơi vào nút
        GivePendingPowerUps();
    }

    /// <summary>
    /// Cộng + lưu xu của ngày ngay. Trả về số xu mới.
    /// </summary>
    int GiveCoins(DailyBonusDay day, int multiplier)
    {
        int totalCoin = 0;

        foreach (DailyRewardItem reward in day.rewards)
        {
            if (reward != null && reward.type == DailyRewardType.Coin)
                totalCoin += reward.amount * multiplier;
        }

        int newCoin = DataManager.Instance.LoadCoinData() + totalCoin;

        if (totalCoin > 0)
            DataManager.Instance.SaveCoinData(newCoin);

        return newCoin;
    }

    void GivePendingPowerUps()
    {
        DailyBonusDay day = pendingPowerUpDay;
        pendingPowerUpDay = null;

        if (day != null)
            GivePowerUps(day, pendingMultiplier);
    }

    // Xu bung ra từ icon của phần thưởng xu trong ô, không có thì từ chính ô ngày
    RectTransform GetCoinBurstOrigin(DailyBonusDay day)
    {
        if (day.rewards != null)
        {
            foreach (DailyRewardItem reward in day.rewards)
            {
                if (reward != null && reward.type == DailyRewardType.Coin && reward.iconImage != null)
                    return reward.iconImage.rectTransform;
            }
        }

        return day.root;
    }

    void GivePowerUps(DailyBonusDay day, int multiplier)
    {
        if (PowerUpManager.Instance == null)
            return;

        foreach (DailyRewardItem reward in day.rewards)
        {
            if (reward == null || reward.type == DailyRewardType.Coin)
                continue;

            PowerUpManager.Instance.AddPowerUp(GetPowerUpType(reward, day), reward.amount * multiplier, true);
        }
    }

    // Loại power-up thật của phần thưởng (RandomPowerUp thì lấy loại đã chọn của vòng này)
    PowerUpType GetPowerUpType(DailyRewardItem reward, DailyBonusDay day)
    {
        return reward.type == DailyRewardType.RandomPowerUp
            ? GetRandomPowerUp(Array.IndexOf(days, day))
            : ToPowerUpType(reward.type);
    }

    PowerUpType ToPowerUpType(DailyRewardType type)
    {
        switch (type)
        {
            case DailyRewardType.ClearTray: return PowerUpType.ClearTray;
            case DailyRewardType.ShuffleCats: return PowerUpType.ShuffleCats;
            default: return PowerUpType.FillBed;
        }
    }

    void PopCheckedIcon(DailyBonusDay day)
    {
        if (day.checkedIcon == null)
            return;

        Transform icon = day.checkedIcon.transform;
        Vector3 scale = icon.localScale == Vector3.zero ? Vector3.one : icon.localScale;

        day.checkedIcon.SetActive(true);
        icon.DOKill();
        icon.localScale = Vector3.zero;
        icon.DOScale(scale, checkedPopDuration).SetEase(Ease.OutBack).SetUpdate(true);
    }

    #endregion


    #region COIN EFFECT METHODS

    /// <summary>
    /// Xu bung ra quanh icon xu của ô rồi lần lượt bay lên Coin Icon, số xu tăng dần theo từng đồng (giống Victory).
    /// </summary>
    void PlayCoinEffect(RectTransform origin, int fromCoin, int toCoin, Action onComplete)
    {
        KillCoinEffect();
        coinEffectCoroutine = StartCoroutine(CoinEffectRoutine(origin, fromCoin, toCoin, onComplete));
    }

    IEnumerator CoinEffectRoutine(RectTransform origin, int fromCoin, int toCoin, Action onComplete)
    {
        if (coinIcon == null || origin == null)
        {
            displayedCoin = toCoin;
            UpdateCoinText(displayedCoin);
            onComplete?.Invoke();
            yield break;
        }

        RectTransform container = coinEffectContainer != null ? coinEffectContainer : (RectTransform)transform;

        Vector3 startPos = container.InverseTransformPoint(GetWorldCenter(origin));
        Vector3 targetPos = container.InverseTransformPoint(GetWorldCenter(coinIcon));

        int coinCount = Mathf.Max(1, coinEffectCount);
        List<Image> coins = new List<Image>(coinCount);

        // Đặt sẵn xu ở vị trí bung, scale 0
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

            // Bung ra
            coinFly.Append(coinRect.DOScale(Vector3.one, coinBurstDuration).SetEase(Ease.OutBack));
            coinFly.Join(coinRect.DOLocalMove(burstPos, coinBurstDuration).SetEase(Ease.OutQuad));
            // Nằm yên rồi lần lượt bay lên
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
                onComplete?.Invoke();
            });
        }
    }

    void OnCoinArrived(int fromCoin, int toCoin, int arrivedIndex, int coinCount)
    {
        // Mỗi đồng xu bay tới nơi thì kêu 1 tiếng
        SoundManager.Play(SoundGroup.UI, SoundNames.CLAIM_COIN);

        displayedCoin = fromCoin + Mathf.RoundToInt((toCoin - fromCoin) * (float)arrivedIndex / coinCount);
        UpdateCoinText(displayedCoin);

        // Coin Icon nảy nhẹ mỗi lần có xu bay tới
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


    #region RANDOM POWER-UP METHODS

    /// <summary>
    /// Mỗi vòng 7 ngày chọn lại power-up cho các ô RandomPowerUp (Day 3, Day 6).
    /// Các ô khác nhau thì ưu tiên ra power-up khác nhau. Lưu lại nên mở lại panel / thoát game vẫn giữ nguyên.
    /// </summary>
    void EnsureRandomPowerUps()
    {
        int cycle = DisplayCycle;
        if (PlayerPrefs.GetInt(RANDOM_CYCLE_KEY, 0) == cycle && cycle > 0)
            return;

        List<PowerUpType> pool = new List<PowerUpType>();

        for (int i = 0; i < DayCount; i++)
        {
            if (!HasRandomReward(days[i]))
                continue;

            if (pool.Count == 0)
                pool.AddRange(RANDOM_POWER_UPS);

            int pick = UnityEngine.Random.Range(0, pool.Count);
            PlayerPrefs.SetInt(RANDOM_TYPE_KEY_PREFIX + i, (int)pool[pick]);
            pool.RemoveAt(pick);
        }

        PlayerPrefs.SetInt(RANDOM_CYCLE_KEY, cycle);
        PlayerPrefs.Save();
    }

    PowerUpType GetRandomPowerUp(int dayIndex)
    {
        EnsureRandomPowerUps();
        return (PowerUpType)PlayerPrefs.GetInt(RANDOM_TYPE_KEY_PREFIX + dayIndex, (int)PowerUpType.FillBed);
    }

    bool HasRandomReward(DailyBonusDay day)
    {
        if (day == null || day.rewards == null)
            return false;

        foreach (DailyRewardItem reward in day.rewards)
        {
            if (reward != null && reward.type == DailyRewardType.RandomPowerUp)
                return true;
        }

        return false;
    }

    // Icon của power-up được chọn (lấy từ PowerUpData trong PowerUpManager)
    void UpdateRandomIcon(DailyRewardItem reward, int dayIndex)
    {
        if (reward.iconImage == null || PowerUpManager.Instance == null)
            return;

        PowerUpData data = PowerUpManager.Instance.GetPowerUpData(GetRandomPowerUp(dayIndex));
        if (data != null && data.icon != null)
            reward.iconImage.sprite = data.icon;
    }

    #endregion


    #region REWARDED AD METHODS

    // Xem đủ quảng cáo (gọi sau khi quảng cáo đóng): nhận x2
    void OnAdRewarded()
    {
        isWatchingAd = false;

        if (CanClaimToday && gameObject.activeInHierarchy)
            ClaimToday(Mathf.Max(1, adMultiplier));
    }

    // Quảng cáo đóng (gọi sau OnAdRewarded nếu có thưởng). Không xem đủ thì mở lại các nút
    void OnAdClosed()
    {
        if (!isWatchingAd)
            return;

        isWatchingAd = false;

        if (gameObject.activeInHierarchy && !isClaiming)
        {
            RefreshButtons();
            StartClaimX2Pulse();
        }
    }

    // Chưa có quảng cáo: mở lại các nút, nút Claim X2 lắc nhẹ báo hiệu
    void OnAdNotAvailable()
    {
        RefreshButtons();

        if (claimX2Button == null)
            return;

        StopClaimX2Pulse();

        // Lắc xong thì zoom lại như cũ
        Transform buttonTransform = claimX2Button.transform;
        buttonTransform.DOKill(true);
        buttonTransform.localScale = claimX2ButtonScale;
        buttonTransform.DOShakePosition(0.3f, new Vector3(15f, 0f, 0f), 20, 0f)
            .SetUpdate(true)
            .OnComplete(StartClaimX2Pulse);
    }

    /// <summary>
    /// Nút Claim X2 phóng to / thu nhỏ liên tục khi hôm nay chưa nhận (không chạy khi đang nhận / xem quảng cáo).
    /// </summary>
    void StartClaimX2Pulse()
    {
        if (claimX2Button == null || isClaiming || isWatchingAd || !CanClaimToday || !gameObject.activeInHierarchy)
            return;

        StopClaimX2Pulse();

        Transform buttonTransform = claimX2Button.transform;
        buttonTransform.localScale = claimX2ButtonScale;

        claimX2PulseTween = buttonTransform.DOScale(claimX2ButtonScale * claimX2PulseScale, claimX2PulseDuration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetUpdate(true);
    }

    void StopClaimX2Pulse()
    {
        if (claimX2PulseTween == null)
            return;

        claimX2PulseTween.Kill();
        claimX2PulseTween = null;

        if (claimX2Button != null)
            claimX2Button.transform.localScale = claimX2ButtonScale;
    }

    #endregion


    #region REFRESH METHODS

    /// <summary>
    /// Cập nhật 7 ngày: tiêu đề Day N, số lượng phần thưởng, dấu tick ngày đã nhận, viền ngày hôm nay.
    /// </summary>
    void RefreshDays()
    {
        EnsureRandomPowerUps();

        int claimedCount = ClaimedCount;
        int todayIndex = TodayIndex;

        for (int i = 0; i < DayCount; i++)
        {
            DailyBonusDay day = days[i];
            if (day == null)
                continue;

            if (day.dayTitleText != null)
                day.dayTitleText.text = MultiLanguageManager.TranslateFormat("dailybonus.day", "Day {0}", i + 1);

            if (day.rewards != null)
            {
                foreach (DailyRewardItem reward in day.rewards)
                {
                    if (reward == null)
                        continue;

                    if (reward.amountText != null)
                        reward.amountText.text = $"+{reward.amount}";

                    if (reward.type == DailyRewardType.RandomPowerUp)
                        UpdateRandomIcon(reward, i);
                }
            }

            if (day.checkedIcon != null)
            {
                day.checkedIcon.transform.DOKill(true);
                day.checkedIcon.SetActive(i < claimedCount);
            }

            SetDaySprite(day, i == todayIndex);
        }
    }

    // Hôm nay đã nhận thì khóa 2 nút Claim, Close vẫn bấm được
    void RefreshButtons()
    {
        bool canClaim = CanClaimToday;
        SetButtonsInteractable(canClaim, true);
    }

    void SetButtonsInteractable(bool claimInteractable, bool closeInteractable)
    {
        if (claimButton != null)
            claimButton.interactable = claimInteractable;

        if (claimX2Button != null)
            claimX2Button.interactable = claimInteractable;

        if (closeButton != null)
            closeButton.interactable = closeInteractable;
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
    /// Test: giả lập sang ngày mới (cho nhận tiếp ngày kế, giữ nguyên số ngày đã nhận).
    /// </summary>
    [ContextMenu("Test/Next Day")]
    public void TestNextDay()
    {
        PlayerPrefs.DeleteKey(LAST_CLAIM_DATE_KEY);
        PlayerPrefs.Save();
        RefreshIfShowing();
        Debug.Log($"[DailyBonusPanel] Test: hôm nay nhận được Day {TodayIndex + 1}");
    }

    /// <summary>
    /// Test: xóa toàn bộ tiến trình Daily Bonus (về Day 1, nhận được ngay).
    /// </summary>
    [ContextMenu("Test/Reset Daily Bonus")]
    public void TestResetDailyBonus()
    {
        PlayerPrefs.DeleteKey(CLAIMED_COUNT_KEY);
        PlayerPrefs.DeleteKey(LAST_CLAIM_DATE_KEY);
        PlayerPrefs.DeleteKey(CYCLE_KEY);
        PlayerPrefs.DeleteKey(RANDOM_CYCLE_KEY);
        PlayerPrefs.Save();
        RefreshIfShowing();
        Debug.Log("[DailyBonusPanel] Test: đã reset về Day 1");
    }

    /// <summary>
    /// Test: mở panel (không cần chờ ngày mới).
    /// </summary>
    [ContextMenu("Test/Show Panel")]
    public void TestShowPanel()
    {
        if (Application.isPlaying)
            ShowDailyBonus();
    }

    /// <summary>
    /// Điền phần thưởng thiết kế sẵn cho 7 ngày (giữ nguyên các Text / Image đã kéo vào):
    /// Day 1: 100 xu · Day 2: 150 xu · Day 3: +3 power-up ngẫu nhiên · Day 4: 200 xu · Day 5: 250 xu
    /// Day 6: +3 power-up ngẫu nhiên · Day 7: 500 xu (các phần thưởng power-up khác của Day 7 giữ nguyên).
    /// </summary>
    [ContextMenu("Apply Default Rewards")]
    public void ApplyDefaultRewards()
    {
        int[] coins = { 100, 150, 0, 200, 250, 0, 500 };

        for (int i = 0; i < DayCount && i < coins.Length; i++)
        {
            DailyBonusDay day = days[i];
            if (day == null || day.rewards == null || day.rewards.Length == 0)
            {
                Debug.LogWarning($"[DailyBonusPanel] Day {i + 1} chưa có phần tử rewards nào, thêm ít nhất 1 phần tử rồi chạy lại");
                continue;
            }

            DailyRewardItem first = day.rewards[0];

            if (coins[i] > 0)
            {
                first.type = DailyRewardType.Coin;
                first.amount = coins[i];
            }
            else
            {
                first.type = DailyRewardType.RandomPowerUp;
                first.amount = 3;
            }
        }

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log("[DailyBonusPanel] Đã điền phần thưởng mặc định cho 7 ngày");
    }

    void RefreshIfShowing()
    {
        if (!Application.isPlaying || !gameObject.activeInHierarchy || isClaiming || isWatchingAd)
            return;

        RefreshDays();
        RefreshButtons();
        StartClaimX2Pulse();
    }

    #endregion


    #region HELPER METHODS

    string GetTodayString()
    {
        return DateTime.Now.ToString("yyyyMMdd");
    }

    // Ô ngày hôm nay dùng sprite today, còn lại dùng sprite normal (ô có sprite riêng thì ưu tiên)
    void SetDaySprite(DailyBonusDay day, bool isToday)
    {
        if (day.backgroundImage == null)
            return;

        Sprite sprite = isToday
            ? (day.todaySpriteOverride != null ? day.todaySpriteOverride : todayDaySprite)
            : (day.normalSpriteOverride != null ? day.normalSpriteOverride : normalDaySprite);

        if (sprite != null)
            day.backgroundImage.sprite = sprite;
    }

    #endregion
}