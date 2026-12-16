using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Loại phần thưởng của 1 ô vòng quay: xu hoặc 1 loại power-up.
/// </summary>
public enum SpinRewardType
{
    Coin,
    FillBed,
    ClearTray,
    ShuffleCats
}

/// <summary>
/// 1 ô trên vòng quay (Spin Reward N). weight càng lớn càng dễ trúng.
/// </summary>
[Serializable]
public class SpinReward
{
    public SpinRewardType type = SpinRewardType.Coin;
    [Min(1)] public int amount = 100;
    [Tooltip("Tỉ lệ trúng (tương đối so với các ô khác)")]
    [Min(0f)] public float weight = 10f;

    [Tooltip("Object Spin Reward N - nảy lên khi trúng")]
    public RectTransform root;
    [Tooltip("Spin Reward Icon. Ô power-up tự đổi sang icon power-up, ô xu giữ nguyên hình đang đặt")]
    public Image iconImage;
    [Tooltip("Spin Reward Amount Text, tự điền +100 (xu) / x1 (power-up)")]
    public Text amountText;
}

/// <summary>
/// Panel vòng quay may mắn: mỗi ngày 1 lượt quay free, quay thêm bằng quảng cáo thưởng (không giới hạn).
/// Phần thưởng được chọn theo tỉ lệ (weight) và lưu ngay khi bấm quay, vòng quay chỉ để hiển thị.
/// Trúng xu: xu bung ra từ ô trúng rồi bay lên ô xu góc trên. Trúng power-up: ô nảy lên, cộng lượt power-up.
/// Gán OnClick các nút trong Editor.
/// </summary>
public class SpinPanel : PanelBaseUIController
{
    #region VARIABLES

    const string FREE_SPIN_DATE_KEY = "spinFreeDate";       // ngày đã dùng lượt free (yyyyMMdd)

    [Header("--- COIN ---")]
    [Tooltip("Coin Icon ở góc trên - đích bay tới của xu")]
    [SerializeField] RectTransform coinIcon;
    [Tooltip("Amount Text - số xu hiện có")]
    [SerializeField] Text coinAmountText;

    [Header("--- WHEEL ---")]
    [Tooltip("Spin Roller - object xoay")]
    [SerializeField] RectTransform spinRoller;
    [Tooltip("Spin Arrow - kim chỉ ở trên, lắc nhẹ mỗi lần qua 1 ô")]
    [SerializeField] RectTransform spinArrow;
    [Tooltip("Các ô theo thứ tự Spin Reward 1 -> 10, xếp theo chiều kim đồng hồ bắt đầu từ ô đang ở dưới kim")]
    [SerializeField] SpinReward[] rewards = new SpinReward[10];
    [Tooltip("Lệch góc (độ) nếu lúc Spin Roller xoay 0 mà tâm ô 1 không nằm đúng dưới kim")]
    [SerializeField] float firstRewardAngleOffset = 0f;

    [Header("--- SPIN ANIMATION ---")]
    [SerializeField] float spinDuration = 4f;
    [Tooltip("Số vòng quay tối thiểu trước khi dừng")]
    [SerializeField] int minFullSpins = 5;
    [Tooltip("Dừng lệch ngẫu nhiên trong ô (0 = luôn dừng giữa ô, 0.8 = gần mép ô)")]
    [Range(0f, 0.9f)][SerializeField] float stopRandomness = 0.6f;
    [Tooltip("Góc lắc của kim mỗi lần qua 1 ô")]
    [SerializeField] float arrowTickAngle = 15f;
    [Tooltip("Trúng xong chờ bao lâu rồi mới cho quay tiếp (giây)")]
    [SerializeField] float resultHoldDuration = 0.5f;

    [Header("--- BUTTONS ---")]
    [Tooltip("Button - Spin (lượt free)")]
    [SerializeField] Button spinButton;
    [Tooltip("Button - Spin Ad")]
    [SerializeField] Button spinAdButton;
    [Tooltip("Button - Close")]
    [SerializeField] Button closeButton;

    [Header("--- SPIN AD BUTTON PULSE ---")]
    [Tooltip("Nút Spin Ad phóng to / thu nhỏ liên tục tới scale này (so với scale gốc)")]
    [SerializeField] float spinAdPulseScale = 1.1f;
    [Tooltip("Thời gian 1 lần phóng to (thu nhỏ lại cũng bằng thời gian này)")]
    [SerializeField] float spinAdPulseDuration = 0.5f;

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

    [Header("--- VFX ---")]
    [SerializeField] ParticleSystem sparkleVfx;

    bool isSpinning;            // đang quay / đang chạy hiệu ứng nhận thưởng
    bool isWatchingAd;          // đang xem quảng cáo để quay
    int displayedCoin;

    float rollerAngle;          // góc Z hiện tại của Spin Roller
    Tween spinTween;
    Coroutine spinCoroutine;

    Vector3 spinAdButtonScale = Vector3.one;
    Vector3 coinIconScale = Vector3.one;
    Tween spinAdPulseTween;

    Coroutine coinEffectCoroutine;
    readonly List<Image> coinPool = new List<Image>();

    #endregion


    #region PROPERTIES

    public int RewardCount => rewards != null ? rewards.Length : 0;

    // Hôm nay còn lượt quay free
    public bool HasFreeSpin => PlayerPrefs.GetString(FREE_SPIN_DATE_KEY, "") != GetTodayString();


    #endregion


    #region UNITY METHODS

    protected override void Awake()
    {
        base.Awake();

        if (spinAdButton != null)
            spinAdButtonScale = spinAdButton.transform.localScale;

        if (coinIcon != null)
            coinIconScale = coinIcon.localScale;

        if (spinRoller != null)
            rollerAngle = spinRoller.localEulerAngles.z;
    }

    protected override void OnDisable()
    {
        base.OnDisable();

        StopVfx();
        StopSpinAdPulse();
        KillCoinEffect();

        // Panel bị tắt giữa lúc quay: phần thưởng đã lưu từ lúc bấm quay, chỉ dừng hiệu ứng
        spinTween?.Kill();
        spinTween = null;

        if (spinCoroutine != null)
        {
            StopCoroutine(spinCoroutine);
            spinCoroutine = null;
        }

        if (spinArrow != null)
        {
            spinArrow.DOKill();
            spinArrow.localRotation = Quaternion.identity;
        }

        isSpinning = false;
    }

    #endregion


    #region PANEL METHODS

    /// <summary>
    /// Gán vào OnClick của nút Spin trên màn hình chơi: cập nhật xu, các ô, lượt quay rồi hiện panel.
    /// </summary>
    public void ShowSpin()
    {
        isSpinning = false;
        isWatchingAd = false;

        displayedCoin = DataManager.Instance.LoadCoinData();
        UpdateCoinText(displayedCoin);

        RefreshRewards();
        RefreshButtons();
        ShowDelay();
    }

    public override void Show()
    {
        base.Show();
        PlayVfx();
        StartSpinAdPulse();
    }

    public override void Hide()
    {
        SetAllButtonsInteractable(false);
        StopVfx();
        StopSpinAdPulse();
        base.Hide();
    }

    #endregion


    #region BUTTON METHODS

    /// <summary>
    /// Gán vào OnClick của Button - Spin: dùng lượt quay free hôm nay.
    /// </summary>
    public void OnSpinButtonClick()
    {
        if (isSpinning || isWatchingAd || !HasFreeSpin)
            return;

        PlayerPrefs.SetString(FREE_SPIN_DATE_KEY, GetTodayString());
        PlayerPrefs.Save();

        StartSpin();
    }

    /// <summary>
    /// Gán vào OnClick của Button - Spin Ad: xem đủ quảng cáo thưởng thì được quay 1 lượt.
    /// </summary>
    public void OnSpinAdButtonClick()
    {
        if (isSpinning || isWatchingAd)
            return;

        MaxAdManager adManager = MaxAdManager.Instance;

        if (adManager == null)
        {
            Debug.LogWarning("[SpinPanel] Chưa có MaxAdManager trong scene");
            OnAdNotAvailable();
            return;
        }

        isWatchingAd = true;
        SetAllButtonsInteractable(false);
        StopSpinAdPulse();

        bool isShowing = adManager.ShowRewarded(OnAdRewarded, OnAdClosed);

        if (!isShowing)
        {
            isWatchingAd = false;
            OnAdNotAvailable();
        }
    }

    /// <summary>
    /// Gán vào OnClick của Button - Close. Đang quay / xem quảng cáo thì không cho đóng.
    /// </summary>
    public void OnCloseButtonClick()
    {
        if (isSpinning || isWatchingAd)
            return;

        Hide();
    }

    #endregion


    #region SPIN METHODS

    /// <summary>
    /// Chọn ô trúng theo tỉ lệ, lưu phần thưởng ngay (thoát game giữa lúc quay cũng không mất), rồi chạy vòng quay.
    /// </summary>
    void StartSpin()
    {
        int rewardIndex = PickRewardIndex();
        if (rewardIndex < 0 || spinRoller == null)
        {
            Debug.LogWarning("[SpinPanel] Chưa gán Spin Roller hoặc chưa có ô phần thưởng nào");
            RefreshButtons();
            return;
        }

        isSpinning = true;
        SetAllButtonsInteractable(false);
        StopSpinAdPulse();

        // Nhiệm vụ hằng ngày: quay vòng quay
        DailyTaskManager.AddProgress(DailyTaskType.SpinWheel);

        SpinReward reward = rewards[rewardIndex];
        int fromCoin = displayedCoin;
        int toCoin = SaveReward(reward);

        spinCoroutine = StartCoroutine(SpinRoutine(rewardIndex, fromCoin, toCoin));
    }

    IEnumerator SpinRoutine(int rewardIndex, int fromCoin, int toCoin)
    {
        // Quay theo chiều kim đồng hồ (góc Z giảm dần), dừng ở ô trúng (lệch ngẫu nhiên trong ô)
        float segmentAngle = 360f / RewardCount;
        float jitter = UnityEngine.Random.Range(-0.5f, 0.5f) * segmentAngle * stopRandomness;
        float targetAngle = rewardIndex * segmentAngle + firstRewardAngleOffset + jitter;

        float startAngle = rollerAngle;
        float endAngle = targetAngle + 360f * Mathf.Floor((startAngle - minFullSpins * 360f - targetAngle) / 360f);

        int lastSegment = GetSegmentUnderArrow(startAngle, segmentAngle);
        float angle = startAngle;

        spinTween = DOTween.To(() => angle, value =>
        {
            angle = value;
            SetRollerAngle(angle);

            // Qua 1 ô thì kêu tick + kim lắc
            int segment = GetSegmentUnderArrow(angle, segmentAngle);
            if (segment != lastSegment)
            {
                lastSegment = segment;
                OnSegmentTick();
            }
        }, endAngle, spinDuration)
            .SetEase(Ease.OutQuart)
            .SetUpdate(true)
            .SetTarget(this);

        yield return spinTween.WaitForCompletion();
        spinTween = null;

        // Góc gọn lại trong 0..360 cho lần quay sau
        SetRollerAngle(Mathf.Repeat(endAngle, 360f));

        yield return PlayRewardRoutine(rewards[rewardIndex], fromCoin, toCoin);

        if (resultHoldDuration > 0f)
            yield return new WaitForSecondsRealtime(resultHoldDuration);

        spinCoroutine = null;
        isSpinning = false;

        RefreshButtons();
        StartSpinAdPulse();
    }

    /// <summary>
    /// Ô trúng nảy lên. Xu: bung ra từ icon của ô rồi bay lên ô xu góc trên. Power-up: kêu 1 tiếng.
    /// </summary>
    IEnumerator PlayRewardRoutine(SpinReward reward, int fromCoin, int toCoin)
    {
        SoundManager.Play(SoundGroup.UI, "SpinReward");

        if (reward.root != null)
        {
            reward.root.DOKill(true);
            reward.root.DOPunchScale(Vector3.one * 0.3f, 0.4f, 1).SetUpdate(true);
        }

        if (reward.type != SpinRewardType.Coin || toCoin <= fromCoin)
            yield break;

        RectTransform origin = reward.iconImage != null ? reward.iconImage.rectTransform : reward.root;
        bool isCoinDone = false;

        PlayCoinEffect(origin, fromCoin, toCoin, () => isCoinDone = true);

        while (!isCoinDone)
            yield return null;
    }

    /// <summary>
    /// Lưu phần thưởng: xu cộng thẳng, power-up cộng lượt (nút power-up nằm sau panel nên không chạy hiệu ứng rơi).
    /// Trả về số xu mới.
    /// </summary>
    int SaveReward(SpinReward reward)
    {
        int coin = DataManager.Instance.LoadCoinData();

        if (reward.type == SpinRewardType.Coin)
        {
            coin += reward.amount;
            DataManager.Instance.SaveCoinData(coin);
            return coin;
        }

        if (PowerUpManager.Instance != null)
            PowerUpManager.Instance.AddPowerUp(ToPowerUpType(reward.type), reward.amount, false);

        return coin;
    }

    // Chọn ô theo weight
    int PickRewardIndex()
    {
        float totalWeight = 0f;

        for (int i = 0; i < RewardCount; i++)
        {
            if (rewards[i] != null)
                totalWeight += rewards[i].weight;
        }

        if (totalWeight <= 0f)
            return RewardCount > 0 ? UnityEngine.Random.Range(0, RewardCount) : -1;

        float roll = UnityEngine.Random.Range(0f, totalWeight);

        for (int i = 0; i < RewardCount; i++)
        {
            if (rewards[i] == null)
                continue;

            roll -= rewards[i].weight;
            if (roll < 0f)
                return i;
        }

        return RewardCount - 1;
    }

    // Ô đang nằm dưới kim khi Spin Roller xoay góc angle
    int GetSegmentUnderArrow(float angle, float segmentAngle)
    {
        float local = Mathf.Repeat(angle - firstRewardAngleOffset + segmentAngle * 0.5f, 360f);
        return Mathf.FloorToInt(local / segmentAngle) % RewardCount;
    }

    void SetRollerAngle(float angle)
    {
        rollerAngle = angle;
        spinRoller.localEulerAngles = new Vector3(0f, 0f, angle);
    }

    void OnSegmentTick()
    {
        SoundManager.Play(SoundGroup.UI, "SpinTick");

        if (spinArrow == null)
            return;

        spinArrow.DOKill();
        spinArrow.localRotation = Quaternion.identity;
        spinArrow.DOPunchRotation(new Vector3(0f, 0f, arrowTickAngle), 0.15f, 1).SetUpdate(true);
    }

    PowerUpType ToPowerUpType(SpinRewardType type)
    {
        switch (type)
        {
            case SpinRewardType.ClearTray: return PowerUpType.ClearTray;
            case SpinRewardType.ShuffleCats: return PowerUpType.ShuffleCats;
            default: return PowerUpType.FillBed;
        }
    }

    #endregion


    #region REWARDED AD METHODS

    // Xem đủ quảng cáo (gọi sau khi quảng cáo đóng): quay 1 lượt
    void OnAdRewarded()
    {
        isWatchingAd = false;

        if (gameObject.activeInHierarchy)
            StartSpin();
    }

    // Quảng cáo đóng (gọi sau OnAdRewarded nếu có thưởng). Không xem đủ thì mở lại các nút
    void OnAdClosed()
    {
        if (!isWatchingAd)
            return;

        isWatchingAd = false;

        if (gameObject.activeInHierarchy && !isSpinning)
        {
            RefreshButtons();
            StartSpinAdPulse();
        }
    }

    // Chưa có quảng cáo: mở lại các nút, nút Spin Ad lắc nhẹ báo hiệu
    void OnAdNotAvailable()
    {
        RefreshButtons();

        if (spinAdButton == null)
            return;

        StopSpinAdPulse();

        // Lắc xong thì zoom lại như cũ
        Transform buttonTransform = spinAdButton.transform;
        buttonTransform.DOKill(true);
        buttonTransform.localScale = spinAdButtonScale;
        buttonTransform.DOShakePosition(0.3f, new Vector3(15f, 0f, 0f), 20, 0f)
            .SetUpdate(true)
            .OnComplete(StartSpinAdPulse);
    }

    /// <summary>
    /// Nút Spin Ad phóng to / thu nhỏ liên tục (không chạy khi đang quay / xem quảng cáo).
    /// </summary>
    void StartSpinAdPulse()
    {
        if (spinAdButton == null || isSpinning || isWatchingAd || !gameObject.activeInHierarchy)
            return;

        StopSpinAdPulse();

        Transform buttonTransform = spinAdButton.transform;
        buttonTransform.localScale = spinAdButtonScale;

        spinAdPulseTween = buttonTransform.DOScale(spinAdButtonScale * spinAdPulseScale, spinAdPulseDuration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetUpdate(true);
    }

    void StopSpinAdPulse()
    {
        if (spinAdPulseTween == null)
            return;

        spinAdPulseTween.Kill();
        spinAdPulseTween = null;

        if (spinAdButton != null)
            spinAdButton.transform.localScale = spinAdButtonScale;
    }

    #endregion


    #region REFRESH METHODS

    /// <summary>
    /// Điền số lượng lên các ô (+100 xu / x1 power-up), ô power-up đổi sang icon power-up.
    /// </summary>
    void RefreshRewards()
    {
        for (int i = 0; i < RewardCount; i++)
        {
            SpinReward reward = rewards[i];
            if (reward == null)
                continue;

            bool isCoin = reward.type == SpinRewardType.Coin;

            if (reward.amountText != null)
                reward.amountText.text = isCoin ? $"+{reward.amount}" : $"x{reward.amount}";

            if (!isCoin && reward.iconImage != null && PowerUpManager.Instance != null)
            {
                PowerUpData data = PowerUpManager.Instance.GetPowerUpData(ToPowerUpType(reward.type));
                if (data != null && data.icon != null)
                    reward.iconImage.sprite = data.icon;
            }
        }
    }

    // Nút Spin bấm được khi còn lượt free, Spin Ad và Close luôn bấm được
    void RefreshButtons()
    {
        if (spinButton != null)
            spinButton.interactable = HasFreeSpin;

        if (spinAdButton != null)
            spinAdButton.interactable = true;

        if (closeButton != null)
            closeButton.interactable = true;
    }

    void SetAllButtonsInteractable(bool interactable)
    {
        if (spinButton != null)
            spinButton.interactable = interactable;

        if (spinAdButton != null)
            spinAdButton.interactable = interactable;

        if (closeButton != null)
            closeButton.interactable = interactable;
    }


    #endregion


    #region COIN EFFECT METHODS

    /// <summary>
    /// Xu bung ra quanh ô trúng rồi lần lượt bay lên Coin Icon, số xu tăng dần theo từng đồng (giống Victory).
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
    /// Điền phần thưởng + tỉ lệ thiết kế sẵn cho 10 ô (giữ nguyên các Text / Image đã kéo vào).
    /// </summary>
    [ContextMenu("Apply Default Rewards")]
    public void ApplyDefaultRewards()
    {
        // Thứ tự theo chiều kim đồng hồ: ô lớn nằm xen giữa các ô nhỏ
        (SpinRewardType type, int amount, float weight)[] defaults =
        {
            (SpinRewardType.Coin, 100, 20f),
            (SpinRewardType.FillBed, 1, 12f),
            (SpinRewardType.Coin, 500, 4f),
            (SpinRewardType.Coin, 150, 18f),
            (SpinRewardType.ClearTray, 1, 12f),
            (SpinRewardType.Coin, 2000, 0.5f),
            (SpinRewardType.Coin, 200, 12f),
            (SpinRewardType.ShuffleCats, 1, 12f),
            (SpinRewardType.Coin, 1000, 1.5f),
            (SpinRewardType.Coin, 300, 8f),
        };

        for (int i = 0; i < RewardCount && i < defaults.Length; i++)
        {
            if (rewards[i] == null)
                rewards[i] = new SpinReward();

            rewards[i].type = defaults[i].type;
            rewards[i].amount = defaults[i].amount;
            rewards[i].weight = defaults[i].weight;
        }

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log("[SpinPanel] Đã điền phần thưởng mặc định cho các ô");
    }

    /// <summary>
    /// Test: trả lại lượt free hôm nay.
    /// </summary>
    [ContextMenu("Test/Reset Free Spin")]
    public void TestResetFreeSpin()
    {
        PlayerPrefs.DeleteKey(FREE_SPIN_DATE_KEY);
        PlayerPrefs.Save();

        if (Application.isPlaying && gameObject.activeInHierarchy && !isSpinning && !isWatchingAd)
        {
            RefreshButtons();
            StartSpinAdPulse();
        }

        Debug.Log("[SpinPanel] Test: đã trả lại lượt free hôm nay");
    }

    /// <summary>
    /// Test: quay 1 lần không tốn lượt (phần thưởng vẫn được cộng thật).
    /// </summary>
    [ContextMenu("Test/Spin (No Limit)")]
    public void TestSpin()
    {
        if (!Application.isPlaying || !gameObject.activeInHierarchy || isSpinning || isWatchingAd)
        {
            Debug.LogWarning("[SpinPanel] Chỉ test được khi đang Play, panel đang hiện và không quay");
            return;
        }

        StartSpin();
    }

    #endregion


    #region HELPER METHODS

    string GetTodayString()
    {
        return DateTime.Now.ToString("yyyyMMdd");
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
}