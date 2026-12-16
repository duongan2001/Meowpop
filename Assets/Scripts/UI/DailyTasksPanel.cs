using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI của 1 ô nhiệm vụ (Task 1 ... Task 4).
/// </summary>
[Serializable]
public class DailyTaskSlot
{
    [Tooltip("Object Task N - nảy lên khi nhận")]
    public RectTransform root;
    [Tooltip("Icon trong Icon Area")]
    public Image iconImage;
    [Tooltip("Task Des Text")]
    public Text descriptionText;
    [Tooltip("Task Progress Value (nên để Image Type = Filled, Horizontal)")]
    public Image progressValue;
    [Tooltip("Task Progress Value Text, hiện dạng 12/20")]
    public Text progressText;
    [Tooltip("Text +100 trong Reward Des")]
    public Text rewardAmountText;
    [Tooltip("(Không bắt buộc) Icon xu trong Reward Des - nơi xu bung ra")]
    public RectTransform rewardCoinIcon;
    [Tooltip("Button - Claim")]
    public Button claimButton;
    [Tooltip("(Không bắt buộc) Text trên nút Claim: Claim / Claimed")]
    public Text claimButtonText;

    // Nhiệm vụ đang hiện ở ô này
    [NonSerialized] public DailyTaskType type;
    [NonSerialized] public bool hasTask;
}

/// <summary>
/// Icon cho từng loại nhiệm vụ.
/// </summary>
[Serializable]
public class DailyTaskIcon
{
    public DailyTaskType type;
    public Sprite icon;
}

/// <summary>
/// Panel nhiệm vụ hằng ngày: hiện 4 nhiệm vụ cố định (Match cats, Use power-ups, Watch ads, Claim daily bonus), tiến trình, thưởng xu,
/// nút Claim khi xong, thời gian còn lại tới lúc đổi nhiệm vụ (0h). Gán OnClick các nút trong Editor.
/// </summary>
public class DailyTasksPanel : PanelBaseUIController
{
    #region VARIABLES

    [Header("--- COIN (không bắt buộc) ---")]
    [Tooltip("Coin Icon ở góc trên - đích bay tới của xu. Để trống thì không có hiệu ứng xu bay")]
    [SerializeField] RectTransform coinIcon;
    [Tooltip("Amount Text - số xu hiện có")]
    [SerializeField] Text coinAmountText;

    [Header("--- TASKS ---")]
    [Tooltip("Các ô Task 1 -> Task 4")]
    [SerializeField] DailyTaskSlot[] slots = new DailyTaskSlot[DailyTaskManager.TASKS_PER_DAY];
    [Tooltip("Icon của từng loại nhiệm vụ")]
    [SerializeField] DailyTaskIcon[] taskIcons;

    [Header("--- REMAINING TIME ---")]
    [Tooltip("Text thời gian trong Remaining Time (VD 14h 25m)")]
    [SerializeField] Text remainingTimeText;

    [Header("--- BUTTONS ---")]
    [Tooltip("Button - Close")]
    [SerializeField] Button closeButton;

    [Header("--- COIN EFFECT ---")]
    [Tooltip("Ảnh xu dùng để bay, để trống thì chép hình Coin Icon")]
    [SerializeField] Image coinEffectPrefab;
    [Tooltip("Nơi chứa xu bay (nằm trên cùng panel), để trống thì dùng chính panel")]
    [SerializeField] RectTransform coinEffectContainer;
    [SerializeField] int coinEffectCount = 8;
    [SerializeField] float coinBurstRadius = 100f;
    [SerializeField] float coinBurstDuration = 0.3f;
    [SerializeField] float coinHoldAfterBurst = 0.2f;
    [SerializeField] float coinFlyDuration = 0.5f;
    [SerializeField] float coinFlyStagger = 0.05f;
    [SerializeField] float coinFlyEndScale = 0.6f;

    [Header("--- VFX ---")]
    [SerializeField] ParticleSystem sparkleVfx;

    int displayedCoin;
    string lastTimeText;
    string shownDate;           // ngày của bộ nhiệm vụ đang hiện, qua 0h thì làm mới

    Vector3 coinIconScale = Vector3.one;
    Coroutine coinEffectCoroutine;
    readonly List<Image> coinPool = new List<Image>();

    #endregion


    #region UNITY METHODS

    protected override void Awake()
    {
        base.Awake();

        if (coinIcon != null)
            coinIconScale = coinIcon.localScale;
    }

    void OnEnable()
    {
        DailyTaskManager.OnTasksChanged += RefreshTasks;
    }

    protected override void OnDisable()
    {
        base.OnDisable();

        DailyTaskManager.OnTasksChanged -= RefreshTasks;

        StopVfx();
        KillCoinEffect();

        // Xu đã lưu lúc bấm Claim, hiệu ứng dở thì cập nhật số luôn
        displayedCoin = DataManager.Instance.LoadCoinData();
    }

    private void Update()
    {
        UpdateRemainingTime();

        // Qua 0h lúc đang mở panel: đổi sang bộ nhiệm vụ mới
        if (shownDate != DateTime.Now.ToString("yyyyMMdd"))
            RefreshTasks();
    }

    #endregion


    #region PANEL METHODS

    /// <summary>
    /// Gán vào OnClick của nút Daily Tasks trên màn hình chơi: cập nhật nhiệm vụ rồi hiện panel.
    /// </summary>
    public void ShowDailyTasks()
    {
        displayedCoin = DataManager.Instance.LoadCoinData();
        UpdateCoinText(displayedCoin);

        RefreshTasks();
        UpdateRemainingTime();

        if (closeButton != null)
            closeButton.interactable = true;

        ShowDelay();
    }

    public override void Show()
    {
        base.Show();
        PlayVfx();
    }

    public override void Hide()
    {
        StopVfx();
        base.Hide();
    }

    #endregion


    #region BUTTON METHODS

    /// <summary>
    /// Gán vào OnClick của Button - Claim của Task 1 (index 0), Task 2 (index 1)...
    /// Trong Editor chọn hàm OnClaimButtonClick (int) rồi điền index của ô.
    /// </summary>
    public void OnClaimButtonClick(int slotIndex)
    {
        if (slots == null || slotIndex < 0 || slotIndex >= slots.Length)
            return;

        DailyTaskSlot slot = slots[slotIndex];
        if (slot == null || !slot.hasTask)
            return;

        int fromCoin = displayedCoin;

        if (!DailyTaskManager.Claim(slot.type, out int rewardCoin))
            return;

        // Claim đã gọi OnTasksChanged -> nút đã chuyển sang Claimed
        if (slot.root != null)
        {
            slot.root.DOKill(true);
            slot.root.DOPunchScale(Vector3.one * 0.08f, 0.3f, 1).SetUpdate(true);
        }

        int toCoin = fromCoin + rewardCoin;

        if (coinIcon == null)
        {
            SoundManager.Play(SoundGroup.UI, SoundNames.CLAIM_COIN);
            displayedCoin = toCoin;
            UpdateCoinText(displayedCoin);
            return;
        }

        RectTransform origin = slot.rewardCoinIcon != null ? slot.rewardCoinIcon : slot.root;
        PlayCoinEffect(origin, fromCoin, toCoin);
    }

    /// <summary>
    /// Gán vào OnClick của Button - Close.
    /// </summary>
    public void OnCloseButtonClick()
    {
        Hide();
    }

    #endregion


    #region REFRESH METHODS

    /// <summary>
    /// Điền 4 nhiệm vụ của hôm nay: icon, mô tả, tiến trình, thưởng, trạng thái nút Claim.
    /// </summary>
    void RefreshTasks()
    {
        if (slots == null)
            return;

        IReadOnlyList<DailyTaskType> tasks = DailyTaskManager.GetTodayTasks();
        shownDate = DateTime.Now.ToString("yyyyMMdd");

        for (int i = 0; i < slots.Length; i++)
        {
            DailyTaskSlot slot = slots[i];
            if (slot == null)
                continue;

            slot.hasTask = i < tasks.Count;

            if (slot.root != null)
                slot.root.gameObject.SetActive(slot.hasTask);

            if (!slot.hasTask)
                continue;

            slot.type = tasks[i];
            RefreshSlot(slot);
        }
    }

    void RefreshSlot(DailyTaskSlot slot)
    {
        DailyTaskDefinition definition = DailyTaskManager.GetDefinition(slot.type);
        if (definition == null)
            return;

        int progress = Mathf.Min(DailyTaskManager.GetProgress(slot.type), definition.target);
        bool isCompleted = progress >= definition.target;
        bool isClaimed = DailyTaskManager.IsClaimed(slot.type);

        if (slot.iconImage != null)
        {
            Sprite icon = GetTaskIcon(slot.type);
            if (icon != null)
                slot.iconImage.sprite = icon;
        }

        if (slot.descriptionText != null)
            slot.descriptionText.text = MultiLanguageManager.TranslateFormat(
                $"dailytask.{slot.type}", definition.defaultDescription, definition.target);

        SetProgress(slot.progressValue, (float)progress / Mathf.Max(1, definition.target));

        if (slot.progressText != null)
            slot.progressText.text = $"{progress}/{definition.target}";

        if (slot.rewardAmountText != null)
            slot.rewardAmountText.text = $"+{definition.rewardCoin}";

        if (slot.claimButton != null)
            slot.claimButton.interactable = isCompleted && !isClaimed;

        if (slot.claimButtonText != null)
            slot.claimButtonText.text = isClaimed
                ? MultiLanguageManager.Translate("dailytask.claimed", "Claimed")
                : MultiLanguageManager.Translate("dailytask.claim", "Claim");
    }

    /// <summary>
    /// Thanh tiến trình: Image Filled thì đổi fillAmount, không thì co giãn theo anchor (giữ nguyên bo góc Sliced).
    /// </summary>
    void SetProgress(Image progressValue, float progress)
    {
        if (progressValue == null)
            return;

        progress = Mathf.Clamp01(progress);

        if (progressValue.type == Image.Type.Filled)
        {
            progressValue.fillAmount = progress;
            return;
        }

        RectTransform rect = progressValue.rectTransform;
        rect.anchorMax = new Vector2(Mathf.Lerp(rect.anchorMin.x, 1f, progress), rect.anchorMax.y);
        progressValue.enabled = progress > 0f;
    }

    void UpdateRemainingTime()
    {
        if (remainingTimeText == null)
            return;

        TimeSpan remaining = DailyTaskManager.GetTimeUntilReset();

        string text = remaining.TotalHours >= 1
            ? $"{(int)remaining.TotalHours}h {remaining.Minutes:D2}m"
            : $"{remaining.Minutes}m {remaining.Seconds:D2}s";

        if (text == lastTimeText)
            return;

        lastTimeText = text;
        remainingTimeText.text = text;
    }

    Sprite GetTaskIcon(DailyTaskType type)
    {
        if (taskIcons == null)
            return null;

        foreach (DailyTaskIcon taskIcon in taskIcons)
        {
            if (taskIcon != null && taskIcon.type == type)
                return taskIcon.icon;
        }

        return null;
    }

    #endregion


    #region COIN EFFECT METHODS

    /// <summary>
    /// Xu bung ra quanh icon xu của nhiệm vụ rồi lần lượt bay lên Coin Icon, số xu tăng dần theo từng đồng.
    /// </summary>
    void PlayCoinEffect(RectTransform origin, int fromCoin, int toCoin)
    {
        KillCoinEffect();
        coinEffectCoroutine = StartCoroutine(CoinEffectRoutine(origin, fromCoin, toCoin));
    }

    IEnumerator CoinEffectRoutine(RectTransform origin, int fromCoin, int toCoin)
    {
        if (coinIcon == null || origin == null)
        {
            displayedCoin = toCoin;
            UpdateCoinText(displayedCoin);
            yield break;
        }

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
    /// Test: hoàn thành ngay 4 nhiệm vụ hôm nay để thử nút Claim.
    /// </summary>
    [ContextMenu("Test/Complete All Tasks")]
    public void TestCompleteAllTasks()
    {
        if (!Application.isPlaying)
            return;

        DailyTaskManager.CompleteAllToday();
        Debug.Log("[DailyTasksPanel] Test: đã hoàn thành toàn bộ nhiệm vụ hôm nay");
    }

    /// <summary>
    /// Test: reset tiến trình nhiệm vụ về 0 như sang ngày mới.
    /// </summary>
    [ContextMenu("Test/New Day Tasks")]
    public void TestNewDayTasks()
    {
        if (!Application.isPlaying)
            return;

        DailyTaskManager.ResetToday();
        RefreshTasks();
        Debug.Log("[DailyTasksPanel] Test: đã reset nhiệm vụ như sang ngày mới");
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