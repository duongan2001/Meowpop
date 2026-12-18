using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    #region VARIABLES

    public static GameManager Instance;

    public CatBed[] catBeds;

    public CatTray catTray;

    public RectTransform catFlyContainer;

    [Tooltip("Sprite mèo mở mắt, index = ID loại mèo")]
    public Sprite[] catSprites;

    [Tooltip("Sprite mèo nhắm mắt (nháy mắt), cùng thứ tự với catSprites. Loại nào để trống thì không nháy")]
    public Sprite[] catWinkSprites;

    [Tooltip("Sprite mèo bóng đen dùng chung cho mọi loại mèo")]
    public Sprite catShadowSprite;

    [Tooltip("(Không bắt buộc) Sprite bóng đen riêng từng loại, cùng thứ tự với catSprites. Loại nào để trống thì dùng catShadowSprite")]
    public Sprite[] catShadowSprites;

    [Header("Bubble")]
    [SerializeField] GameObject catBubblePrefab;
    [Tooltip("Vùng sàn chứa bóng, bóng được sinh ngẫu nhiên trong rect này")]
    [SerializeField] RectTransform bubbleContainer;
    [Tooltip("Khoảng cách tối thiểu giữa 2 bóng")]
    [SerializeField] float bubbleSpacing = 10f;
    [Tooltip("Số lần thử tìm vị trí không chồng lên bóng khác")]
    [SerializeField] int maxPlaceAttempts = 50;
    [Tooltip("Thời gian giữa 2 lần sinh bóng (giây)")]
    [SerializeField] float bubbleSpawnInterval = 0.5f;
    [Tooltip("Mèo trong bao nhiêu bóng đầu tiên (còn mèo) luôn đứng thẳng")]
    [SerializeField] int uprightBubbleCount = 20;
    [Tooltip("Số bóng (còn mèo) hiện trên màn hình tối đa. Vỡ 1 bóng thì bật thêm bóng tiếp theo")]
    [SerializeField] int maxActiveBubbles = 30;
    [Tooltip("Bóng đóng băng: khoảng hở tối đa giữa 2 viền bóng để tính là \"bên cạnh\" (bấm mèo ở bóng bên cạnh thì phá băng)")]
    [SerializeField] float frozenNeighborDistance = 60f;

    [Header("Wooden Box")]
    [Tooltip("Prefab Wooden Box (có component WoodenBox)")]
    [SerializeField] WoodenBox woodenBoxPrefab;
    [Tooltip("Khoảng hở tối đa giữa collider bóng và BoxCollider2D của thùng (đơn vị UI) để tính là \"gần\" (bóng vỡ thì thùng nứt)")]
    [SerializeField] float woodenBoxNeighborDistance = 60f;

    [Header("Locked Bubble")]
    [Tooltip("Chìa khóa nảy to lên trước khi bay")]
    [SerializeField] float keyPopDuration = 0.15f;
    [Tooltip("Thời gian chìa khóa bay từ bóng chìa tới ổ khóa")]
    [SerializeField] float keyFlyDuration = 0.5f;

    [Header("VFX")]
    [Tooltip("SparkleTrail - vệt sáng đi theo mèo khi bay (Simulation Space của các ParticleSystem nên để World)")]
    [SerializeField] ParticleSystem catTrailVfxPrefab;

    [Header("UI")]
    [Tooltip("Text hiện level đang chơi ở trên cùng màn hình (VD: Level 5)")]
    [SerializeField] Text levelText;

    [Header("Panels")]
    [SerializeField] VictoryPanel victoryPanel;
    [SerializeField] LosePanel losePanel;
    [SerializeField] BuyCatbedPanel buyCatbedPanel;
    [SerializeField] BuyCoinPanel buyCoinPanel;
    [SerializeField] FullTrayPanel fullTrayPanel;
    [SerializeField] DailyBonusPanel dailyBonusPanel;
    [SerializeField] SpinPanel spinPanel;
    [SerializeField] DailyTasksPanel dailyTasksPanel;
    [SerializeField] StarterPackPanel starterPackPanel;
    [SerializeField] OptionsPanel optionsPanel;
    [Tooltip("Panel - Subscription (tự hiện khi vào game sau loading)")]
    [SerializeField] SubscriptionPanel subscriptionPanel;
    [Tooltip("VIP Icon cạnh Current Level Text - chỉ hiện khi đã là VIP")]
    [SerializeField] GameObject vipIcon;
    [Tooltip("Panel - Tutorial (hướng dẫn bấm mèo ở level 1)")]
    [SerializeField] TutorialPanel tutorialPanel;
    [Tooltip("Bao lâu cập nhật chấm đỏ trên nút menu 1 lần (giây)")]
    [SerializeField] float notificationRefreshInterval = 1f;
    [Tooltip("Nút Starter Pack trên màn hình chơi - tự ẩn khi đã mua")]
    [SerializeField] GameObject starterPackButton;

    [Header("Interstitial Ad")]
    [Tooltip("Từ level này trở đi, bấm Next Level / Replay thì hiện quảng cáo xen kẽ (VD 10 = rời level 10 trở đi)")]
    [SerializeField] int interstitialStartLevel = 10;

    [Header("Full Tray")]
    [Tooltip("Số lần được cứu bằng Panel - Full Tray mỗi level, hết lượt thì khay đầy là thua luôn. < 0 = không giới hạn")]
    [SerializeField] int maxFullTrayContinues = 1;
    [Tooltip("Chờ panel mờ đi rồi mới dọn khay + mở ổ (giây)")]
    [SerializeField] float fullTrayContinueDelay = 0.25f;

    Coroutine spawnCoroutine;
    Coroutine fullTrayCoroutine;
    int fullTrayContinueCount;  // số lần đã cứu bằng Panel - Full Tray trong level này
    bool isCheckingTrayFull;    // khay vừa đầy, đang chờ mèo bay tới để xét thua (vẫn tính ổ hoàn thành)
    bool isGameOver;            // dừng chơi (thắng hoặc thua)
    int collectedCatCount;      // số mèo đã thu thập, cộng mỗi khi 1 ổ hoàn thành
    int playingLevelNumber;     // level đang chơi (OnLevelWin lưu trước level tiếp theo nên không lấy từ LevelManager được)

    readonly List<CatBubble> spawnedBubbles = new List<CatBubble>();
    readonly List<Vector2> placedPositions = new List<Vector2>();
    readonly List<float> placedRadiuses = new List<float>();
    readonly List<ParticleSystem> catTrailPool = new List<ParticleSystem>();
    readonly List<Image> keyFlyPool = new List<Image>();
    readonly List<WoodenBox> spawnedBoxes = new List<WoodenBox>();
    readonly List<int> boxShowAfter = new List<int>();     // thùng thứ i hiện sau bóng thứ N
    int shownBoxCount;          // số thùng đã hiện (thùng xếp theo thứ tự hiện)
    int levelBoxCount;

    int levelBubbleCount;       // số bóng của level hiện tại (bóng thừa của level trước nằm sau trong pool)
    int placedBubbleCount;      // số bóng (theo thứ tự sinh) đã được chọn vị trí, chờ hoặc đã hiện
    int shownBubbleCount;       // số bóng đã hiện lên màn hình
    int activeKeyFlights;       // số chìa khóa đang bay tới ổ khóa

    #endregion


    #region PROPERTIES

    public IReadOnlyList<CatBubble> SpawnedBubbles => spawnedBubbles;

    // Đang sinh bóng dở, dùng khi check thắng (chưa sinh hết bóng thì chưa thắng)
    public bool IsSpawningBubbles => spawnCoroutine != null || shownBubbleCount < levelBubbleCount;
    public bool IsGameOver => isGameOver;
    public int CollectedCatCount => collectedCatCount;
    public int PlayingLevelNumber => playingLevelNumber;

    #endregion


    #region UNITY METHODS

    private void Awake()
    {
        Instance = this;
    }

    private void OnEnable()
    {
        if (catTray != null)
            catTray.OnTrayFull += OnTrayFull;

        // Đổi ngôn ngữ thì cập nhật chữ "Level"
        MultiLanguageManager.OnLanguageChanged += UpdateLevelText;

        IAPManager.OnPurchaseCompleted += OnIAPPurchaseCompleted;
        IAPManager.OnVipChanged += OnVipChanged;
    }

    private void OnDisable()
    {
        if (catTray != null)
            catTray.OnTrayFull -= OnTrayFull;

        MultiLanguageManager.OnLanguageChanged -= UpdateLevelText;
        IAPManager.OnPurchaseCompleted -= OnIAPPurchaseCompleted;
        IAPManager.OnVipChanged -= OnVipChanged;
    }

    private void Start()
    {
        Application.targetFrameRate = 60;

        LoadLevel();

        RefreshNotifications();
        RefreshVipIcon(false);

        // Vào game (loading xong) thì tự hiện Panel - Subscription, chạy trước để Daily Bonus chờ nó
        if (subscriptionPanel != null)
            StartCoroutine(subscriptionPanel.AutoShowRoutine());

        // Hôm nay chưa nhận Daily Bonus thì tự hiện (chờ các popup khác đóng hết)
        if (dailyBonusPanel != null)
            StartCoroutine(dailyBonusPanel.AutoShowRoutine());
    }


    #endregion


    #region LEVEL METHODS

    public void LoadLevel()
    {
        playingLevelNumber = LevelManager.Instance.GetCurrentLevel();
        UpdateLevelText();
        LevelManager.Instance.LoadLevelData();

        if (LevelManager.Instance.CurrentLevel == null)
            return;

        StopFullTrayCoroutine();

        isGameOver = false;
        isCheckingTrayFull = false;
        collectedCatCount = 0;
        fullTrayContinueCount = 0;
        UpdateCollectedCountUI();

        if (catTray != null)
            catTray.ResetTray();

        // Firebase: bắt đầu level
        GameAnalytics.LevelStart(playingLevelNumber);

        SpawnBubbles();

        // Bóng đã setup xong dữ liệu mèo (dù chưa hiện) nên ổ chọn được loại mèo ngay
        SetUpCatBeds();

        // Tới level mở thử thách mới thì hiện popup giới thiệu
        if (ChallengeManager.Instance != null)
            ChallengeManager.Instance.CheckNewChallenges(playingLevelNumber);

        // Cập nhật nút power-up, tặng lượt free nếu vừa mở khóa
        if (PowerUpManager.Instance != null)
            PowerUpManager.Instance.OnLevelLoaded(playingLevelNumber);

        // Tutorial level 1 (chỉ 1 lần)
        if (tutorialPanel != null)
            tutorialPanel.TryStartTutorial(playingLevelNumber);

        // Starter Pack: tới level mở ưu đãi thì hiện nút + tự hiện panel lần đầu (thời hạn tính từ lúc panel hiện)
        RefreshStarterPackButton();
        StartStarterPackAutoShow();
    }

    /// <summary>
    /// Gọi từ CatBed khi ổ hoàn thành: cộng số mèo thu thập, đủ tổng số mèo của level thì thắng.
    /// </summary>
    public void OnCatBedCompleted(int catCount)
    {
        // Đang chờ xét khay đầy thì vẫn tính ổ hoàn thành (mèo từ khay bay lên ổ)
        if (isGameOver && !isCheckingTrayFull)
            return;

        collectedCatCount += catCount;
        UpdateCollectedCountUI();

        // Nhiệm vụ hằng ngày: ghép mèo
        DailyTaskManager.AddProgress(DailyTaskType.MatchCats, catCount);

        if (collectedCatCount >= LevelManager.Instance.CurrentLevel.totalCatCount)
            OnLevelWin();
    }

    void UpdateLevelText()
    {
        if (levelText != null)
            levelText.text = MultiLanguageManager.TranslateFormat("common.level", "Level {0}", playingLevelNumber);
    }

    void UpdateCollectedCountUI()
    {
        LevelData level = LevelManager.Instance.CurrentLevel;

        if (catTray != null && level != null)
            catTray.UpdateCatCollectedCount(collectedCatCount, level.totalCatCount);
    }

    /// <summary>
    /// Chơi lại level đang chơi (dùng cho nút Replay ở popup thua / thắng).
    /// Không ghi đè tiến trình: thắng rồi chơi lại thì tiến trình đã lưu vẫn là level tiếp theo.
    /// </summary>
    public void ReplayLevel()
    {
        if (isWaitingInterstitial)
            return;

        // Firebase: chơi lại (sau khi thua hoặc bỏ dở giữa chừng)
        GameAnalytics.LevelRetry();

        ShowInterstitialThen(() =>
        {
            LevelManager.Instance.SetCurrentLevel(playingLevelNumber, saveProgress: false);
            LoadLevel();
        });
    }

    /// <summary>
    /// Sang level tiếp theo (dùng cho nút Next ở popup thắng).
    /// </summary>
    public void NextLevel()
    {
        if (isWaitingInterstitial)
            return;

        ShowInterstitialThen(() =>
        {
            LevelManager.Instance.SetCurrentLevel(playingLevelNumber + 1);
            LoadLevel();
        });
    }

    bool isWaitingInterstitial;

    /// <summary>
    /// Từ interstitialStartLevel trở đi: hiện quảng cáo xen kẽ rồi mới chạy onDone (load level).
    /// Không hiện được (chưa load / Remote Config tắt / chưa hết cooldown / chưa tới level) thì chạy onDone luôn.
    /// </summary>
    void ShowInterstitialThen(System.Action onDone)
    {
        MaxAdManager adManager = MaxAdManager.Instance;

        if (adManager == null || playingLevelNumber < interstitialStartLevel)
        {
            onDone?.Invoke();
            return;
        }

        isWaitingInterstitial = true;

        // onClosed luôn được gọi: lúc quảng cáo đóng, hoặc ngay lập tức nếu không hiện được
        adManager.ShowInterstitial(() =>
        {
            isWaitingInterstitial = false;
            onDone?.Invoke();
        });
    }

    /// <summary>
    /// Load thẳng 1 level để test, không ghi đè tiến trình đã lưu.
    /// </summary>
    public void TestLevel(int level)
    {
        Debug.Log($"[GameManager] Test level {level}");

        LevelManager.Instance.SetCurrentLevel(level, saveProgress: false);
        LoadLevel();
    }

    void OnLevelWin()
    {
        // Thắng trong lúc đang chờ xét khay đầy thì bỏ việc xét thua
        StopFullTrayCoroutine();
        isCheckingTrayFull = false;

        isGameOver = true;
        Debug.Log("[GameManager] Thu thập đủ mèo - THẮNG");

        // Nhiệm vụ hằng ngày: thắng level
        DailyTaskManager.AddProgress(DailyTaskType.WinLevels);

        // Firebase: thắng level
        GameAnalytics.LevelWin();

        // Lưu luôn level tiếp theo để thoát game giữa chừng không mất tiến trình
        LevelManager.Instance.SetCurrentLevel(LevelManager.Instance.GetCurrentLevel() + 1);

        if (victoryPanel != null)
            victoryPanel.ShowVictory(playingLevelNumber);
    }

    void SetUpCatBeds()
    {
        // Ổ mở bằng quảng cáo chỉ dùng trong level trước, level mới (chơi lại / qua level) khóa lại
        foreach (CatBed bed in catBeds)
        {
            if (bed != null)
                bed.ClearTempUnlock();
        }

        // Đánh dấu ổ bóng đen trước khi các ổ chọn loại mèo
        SetUpShadowCatBeds();

        // Dọn hết trước để các ổ không bị trùng loại với dữ liệu của level cũ
        foreach (CatBed bed in catBeds)
        {
            if (bed != null)
                bed.ClearBed();
        }

        foreach (CatBed bed in catBeds)
        {
            if (bed != null)
                bed.SetupBed();
        }
    }

    #endregion


    #region INTERACT

    /// <summary>
    /// Chọn đích cho con mèo vừa được bấm:
    /// 1. Ổ đang nhận đúng loại và còn chỗ
    /// 2. Ổ đã mở nhưng chưa nhận loại nào -> gán loại này cho ổ
    /// 3. Khay chờ
    /// </summary>
    void OnCatClicked(Cat cat)
    {
        if (isGameOver || cat.IsFlying)
            return;

        // Đang chạy power-up trộn mèo thì không cho bấm
        if (PowerUpManager.Instance != null && PowerUpManager.Instance.IsBusy)
            return;

        // Bóng đang đóng băng / bị khóa thì không bấm được, lớp băng / ổ khóa rung nhẹ
        CatBubble sourceBubble = cat.Bubble;
        if (sourceBubble != null && sourceBubble.IsBlocked)
        {
            if (sourceBubble.IsFrozen)
                sourceBubble.PlayFrozenShake();
            else if (sourceBubble.IsMystery)
                sourceBubble.PlayMysteryShake();
            else
                sourceBubble.PlayLockedShake();

            return;
        }

        // Lấy mèo sinh đôi trước khi bay (bay đi thì dây đứt, mất liên kết)
        Cat twinCat = cat.TwinPartner;

        SendCatToTarget(cat);

        if (cat.IsFlying)
        {
            SoundManager.PlayCatMeow();

            // Mèo sinh đôi bay theo (có thể vào khay nếu không có ổ nhận)
            if (twinCat != null && !twinCat.IsFlying && twinCat.gameObject.activeInHierarchy && !isGameOver)
                SendCatToTarget(twinCat);

            // Mèo đã rời bóng (không bị kẹt vì khay đầy) thì trừ băng các bóng bên cạnh
            if (sourceBubble != null)
                UnfreezeNeighborBubbles(sourceBubble);

            // Mỗi lượt bấm, mèo trong các bóng xáo trộn tự đổi chỗ
            ShuffleShufflingBubbles();

            // Mỗi lượt bấm, bom đang hiện đếm ngược 1
            TickBombBubbles();
        }

        // Bấm mèo có thể làm bóng vỡ -> bóng sau lọt vào nhóm bóng đầu, mèo của nó xoay thẳng
        RefreshUprightCats(true);
    }

    void SendCatToTarget(Cat cat)
    {
        int catID = cat.CatID;

        CatBed bed = FindBedForCat(catID);
        if (bed != null)
        {
            int slotIndex = bed.ReserveSlot();
            cat.OnCatClick(bed.GetSlotRect(slotIndex), bed.AddCatToBed);
            return;
        }

        SendCatToTray(cat);
    }

    /// <summary>
    /// Cho mèo bay thẳng vào khay (khay đầy thì mèo đứng yên). Trả về true nếu mèo bay đi.
    /// </summary>
    bool SendCatToTray(Cat cat)
    {
        if (catTray == null)
            return false;

        int catID = cat.CatID;
        int cellIndex = catTray.AddCatToTray(catID);
        if (cellIndex < 0)
            return false;

        cat.OnCatClick(catTray.GetCellRect(cellIndex), () =>
        {
            catTray.OnCatArrived(catID);

            // Trong lúc bay có thể ổ đã đổi sang nhận đúng loại này -> bay tiếp lên ổ
            SendTrayCatsToBeds();
        });

        return true;
    }

    /// <summary>
    /// Ổ nào đang nhận loại có trong khay và còn chỗ thì cho mèo trong khay bay lên.
    /// </summary>
    void SendTrayCatsToBeds()
    {
        if (catTray == null)
            return;

        foreach (CatBed bed in catBeds)
        {
            if (bed != null && bed.CatID != CatBed.NO_CAT && !bed.IsFull)
                catTray.SendCatsToBed(bed);
        }
    }

    CatBed FindBedForCat(int catID)
    {
        // Ưu tiên ổ đang nhận đúng loại
        foreach (CatBed bed in catBeds)
        {
            if (bed != null && bed.CanAcceptCat(catID))
                return bed;
        }

        // Không có thì lấy ổ đang chờ (đã mở, chưa có loại) và gán loại này
        foreach (CatBed bed in catBeds)
        {
            if (bed != null && bed.IsWaiting)
            {
                bed.SetupBedForCat(catID);

                // Gán xong có thể ổ đã kéo đủ mèo từ khay, kiểm tra lại
                if (bed.CanAcceptCat(catID))
                    return bed;
            }
        }

        return null;
    }

    /// <summary>
    /// CatBed gọi khi bấm vào ổ đang khóa: mở panel mua ổ.
    /// </summary>
    public void OpenBuyCatbedPanel(CatBed bed)
    {
        if (isGameOver || buyCatbedPanel == null)
            return;

        buyCatbedPanel.ShowBuyCatbed(bed);
    }

    /// <summary>
    /// Mở Panel - Daily Bonus (gán vào OnClick của nút Daily Bonus trên màn hình chơi).
    /// </summary>
    public void OpenDailyBonusPanel()
    {
        if (dailyBonusPanel != null)
            dailyBonusPanel.ShowDailyBonus();
    }

    /// <summary>
    /// Mở Panel - Spin (gán vào OnClick của nút Spin trên màn hình chơi).
    /// </summary>
    public void OpenSpinPanel()
    {
        if (spinPanel != null)
            spinPanel.ShowSpin();
    }

    /// <summary>
    /// Mở Panel - Options (gán vào OnClick của nút menu góc trên).
    /// </summary>
    public void OpenOptionsPanel()
    {
        if (optionsPanel != null)
            optionsPanel.ShowOptions();
    }

    float notificationTimer;

    private void Update()
    {
        // Chấm đỏ trên nút menu: qua 0h / làm xong nhiệm vụ / nhận quà xong thì tự cập nhật
        notificationTimer -= Time.unscaledDeltaTime;
        if (notificationTimer > 0f)
            return;

        notificationTimer = notificationRefreshInterval;
        RefreshNotifications();
    }

    /// <summary>
    /// Cập nhật ngay các nút trong Panel - Options (VD vừa mua VIP thì ẩn nút VIP).
    /// </summary>
    public void RefreshOptionButtons()
    {
        RefreshNotifications();
    }

    void RefreshNotifications()
    {
        if (optionsPanel != null)
            optionsPanel.RefreshButtons();
    }

    /// <summary>
    /// Mở Panel - Starter Pack (gán vào OnClick của nút Starter Pack trên màn hình chơi).
    /// </summary>
    public void OpenStarterPackPanel()
    {
        if (starterPackPanel != null)
            starterPackPanel.ShowStarterPack();
    }

    // Nút Starter Pack chỉ hiện khi ưu đãi còn (đủ level, chưa mua, chưa hết hạn)
    public void RefreshStarterPackButton()
    {
        if (starterPackButton != null)
            starterPackButton.SetActive(starterPackPanel != null && starterPackPanel.IsOfferAvailable(playingLevelNumber));
    }

    Coroutine starterPackAutoShowCoroutine;

    void StartStarterPackAutoShow()
    {
        if (starterPackPanel == null || starterPackAutoShowCoroutine != null)
            return;

        starterPackAutoShowCoroutine = StartCoroutine(StarterPackAutoShowRoutine());
    }

    IEnumerator StarterPackAutoShowRoutine()
    {
        yield return starterPackPanel.AutoShowRoutine(playingLevelNumber);
        starterPackAutoShowCoroutine = null;
    }

    // Vừa mua VIP thì hiện icon kèm hiệu ứng nảy
    void OnVipChanged(bool isVip)
    {
        RefreshVipIcon(isVip);
    }

    void RefreshVipIcon(bool animate)
    {
        if (vipIcon == null)
            return;

        bool isVip = IAPManager.Instance != null && IAPManager.Instance.IsVip;
        vipIcon.SetActive(isVip);

        if (!isVip || !animate)
            return;

        Transform icon = vipIcon.transform;
        icon.DOKill(true);
        icon.DOPunchScale(Vector3.one * 0.3f, 0.5f, 6, 0.5f).SetUpdate(true);
    }

    void OnIAPPurchaseCompleted(string productId, IAPReward reward)
    {
        if (productId == IAPManager.STARTER_PACK)
            RefreshStarterPackButton();
    }

    /// <summary>
    /// Mở Panel - Daily Tasks (gán vào OnClick của nút Daily Tasks trên màn hình chơi).
    /// </summary>
    public void OpenDailyTasksPanel()
    {
        if (dailyTasksPanel != null)
            dailyTasksPanel.ShowDailyTasks();
    }

    /// <summary>
    /// Mở panel nhận xu (gán vào nút + cạnh ô xu, hoặc gọi khi không đủ xu).
    /// </summary>
    public void OpenBuyCoinPanel()
    {
        OpenBuyCoinPanel(null);
    }

    /// <summary>
    /// Mở panel nhận xu, onClosed gọi khi bấm Close ở Buy Coin (VD quay lại Panel - Full Tray).
    /// </summary>
    public void OpenBuyCoinPanel(System.Action onClosed)
    {
        if (buyCoinPanel == null)
            return;

        buyCoinPanel.ShowBuyCoin(onClosed);
    }

    /// <summary>
    /// Khay đầy: dừng chơi, còn lượt cứu thì chờ mèo cuối bay tới khay rồi hiện Panel - Full Tray, hết lượt thì thua.
    /// </summary>
    void OnTrayFull()
    {
        if (isGameOver)
            return;

        // Tạm dừng chơi, chờ mèo bay tới khay xong rồi mới quyết định thua hay không
        isGameOver = true;
        isCheckingTrayFull = true;

        StopFullTrayCoroutine();
        fullTrayCoroutine = StartCoroutine(TrayFullRoutine());
    }

    /// <summary>
    /// Chờ mọi mèo bay tới khay. Mèo tới nơi mà có ổ nhận đúng loại thì tự bay lên ổ, khay trống bớt
    /// (VD bom nổ đẩy nhiều mèo vào khay cùng lúc). Lúc đó khay hết đầy thì chơi tiếp, còn đầy mới hiện Full Tray / thua.
    /// </summary>
    IEnumerator TrayFullRoutine()
    {
        while (catTray != null && !catTray.AreAllCatsArrived)
            yield return null;

        // Chờ thêm 1 frame cho mèo trong khay kịp chuyển lên ổ
        yield return null;

        fullTrayCoroutine = null;
        isCheckingTrayFull = false;

        if (catTray != null && !catTray.IsFull)
        {
            isGameOver = false;
            yield break;
        }

        bool canContinue = fullTrayPanel != null
            && (maxFullTrayContinues < 0 || fullTrayContinueCount < maxFullTrayContinues);

        if (canContinue)
            fullTrayPanel.ShowFullTray();
        else
            ShowLosePanel();
    }

    /// <summary>
    /// Panel - Full Tray gọi khi người chơi chọn chơi tiếp: dọn khay vào ô 6 + mở 1 ổ khóa (nếu còn).
    /// </summary>
    public void ContinueAfterFullTray()
    {
        fullTrayContinueCount++;

        StopFullTrayCoroutine();
        fullTrayCoroutine = StartCoroutine(ContinueAfterFullTrayRoutine());
    }

    IEnumerator ContinueAfterFullTrayRoutine()
    {
        // Chờ panel mờ đi cho thấy rõ hiệu ứng
        if (fullTrayContinueDelay > 0f)
            yield return new WaitForSecondsRealtime(fullTrayContinueDelay);

        if (catTray != null)
            catTray.UseVacuumPowerup();

        CatBed lockedBed = GetFirstLockedBed();
        if (lockedBed != null)
            lockedBed.UnlockBedWithAnimation();

        fullTrayCoroutine = null;
        isGameOver = false;
    }

    /// <summary>
    /// Ổ khóa đầu tiên (theo thứ tự catBeds), null nếu đã mở hết.
    /// </summary>
    public CatBed GetFirstLockedBed()
    {
        foreach (CatBed bed in catBeds)
        {
            if (bed != null && !bed.IsUnlocked)
                return bed;
        }

        return null;
    }

    public void ShowLosePanel()
    {
        isGameOver = true;

        // Firebase: thua level (khay đầy)
        GameAnalytics.LevelLose(collectedCatCount, LevelManager.Instance.CurrentLevel != null
            ? LevelManager.Instance.CurrentLevel.totalCatCount : 0, "tray_full");

        if (losePanel != null)
            losePanel.ShowLose();
    }

    void StopFullTrayCoroutine()
    {
        if (fullTrayCoroutine != null)
        {
            StopCoroutine(fullTrayCoroutine);
            fullTrayCoroutine = null;
        }
    }

    #endregion


    #region TRAIL VFX METHODS

    /// <summary>
    /// Gắn vệt sáng vào mèo (hoặc ảnh mèo) đang bay, trail đi theo target. Trả về null nếu chưa gán prefab.
    /// </summary>
    public ParticleSystem AttachCatTrail(Transform target)
    {
        if (catTrailVfxPrefab == null || target == null)
            return null;

        ParticleSystem trail = GetTrailFromPool();

        trail.transform.SetParent(target, false);
        trail.transform.localPosition = Vector3.zero;
        trail.transform.localRotation = Quaternion.identity;

        // Lần tách trước SetParent giữ scale world nên localScale bị đổi theo scale mèo lúc bay (0.6...)
        // -> mỗi lần dùng lại nhỏ dần. Đặt lại scale gốc của prefab, bù scale của target
        // để trail luôn to bằng nhau dù gắn vào mèo trong bóng hay ảnh mèo của khay.
        float targetScale = target.lossyScale.x;
        float containerScale = catFlyContainer.lossyScale.x;
        float compensate = targetScale != 0f ? containerScale / targetScale : 1f;
        trail.transform.localScale = catTrailVfxPrefab.transform.localScale * compensate;

        trail.gameObject.SetActive(true);
        trail.Clear(true);
        trail.Play(true);

        return trail;
    }

    /// <summary>
    /// Tách trail khỏi mèo khi tới nơi. immediate = false: ngừng phát, để hạt cũ mờ dần rồi mới tắt.
    /// Gọi TRƯỚC khi tắt mèo (không SetParent được trong lúc object đang bị tắt).
    /// </summary>
    public void DetachCatTrail(ParticleSystem trail, bool immediate)
    {
        if (trail == null)
            return;

        trail.transform.SetParent(catFlyContainer, true);

        if (immediate || !trail.gameObject.activeInHierarchy)
        {
            trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            trail.gameObject.SetActive(false);
            return;
        }

        trail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        StartCoroutine(ReturnTrailWhenDone(trail));
    }

    IEnumerator ReturnTrailWhenDone(ParticleSystem trail)
    {
        while (trail != null && trail.gameObject.activeSelf && trail.IsAlive(true))
            yield return null;

        if (trail != null)
            trail.gameObject.SetActive(false);
    }

    ParticleSystem GetTrailFromPool()
    {
        foreach (ParticleSystem pooledTrail in catTrailPool)
        {
            if (pooledTrail != null && !pooledTrail.gameObject.activeSelf)
                return pooledTrail;
        }

        ParticleSystem trail = Instantiate(catTrailVfxPrefab, catFlyContainer);
        trail.name = "Cat Trail VFX";
        trail.gameObject.SetActive(false);

        catTrailPool.Add(trail);
        return trail;
    }

    #endregion


    #region BUBBLE METHODS

    /// <summary>
    /// Setup dữ liệu cho TOÀN BỘ bóng của level, nhưng chỉ đặt vị trí + hiện tối đa maxActiveBubbles bóng.
    /// Bóng còn lại chờ, mỗi khi 1 bóng vỡ thì bật thêm (OnBubblePopped).
    /// </summary>
    void SpawnBubbles()
    {
        if (catBubblePrefab == null || bubbleContainer == null)
        {
            Debug.LogError("[GameManager] Chưa gán catBubblePrefab hoặc bubbleContainer");
            return;
        }

        // Load level mới khi level cũ còn đang sinh bóng dở thì dừng lại
        if (spawnCoroutine != null)
        {
            StopCoroutine(spawnCoroutine);
            spawnCoroutine = null;
        }

        // Chìa khóa của level cũ đang bay dở thì dừng
        StopKeyFlights();

        IReadOnlyList<int[]> bubbleCatIDs = LevelManager.Instance.BubbleCatIDs;
        levelBubbleCount = bubbleCatIDs.Count;
        placedBubbleCount = 0;
        shownBubbleCount = 0;

        // Setup đủ dữ liệu mèo cho mọi bóng (ổ / power-up cần biết mèo của cả bóng chưa hiện), dùng lại bóng cũ nếu có
        for (int i = 0; i < levelBubbleCount; i++)
        {
            CatBubble bubble = GetBubble(i);
            bubble.SetUpCatBubble(bubbleCatIDs[i]);
            bubble.SetFrozen(LevelManager.Instance.IsBubbleFrozen(i));

            BubbleLockType lockType = LevelManager.Instance.GetBubbleLockType(i, out int pairId);
            bubble.SetLockType(lockType, pairId);
            bubble.SetMystery(LevelManager.Instance.IsBubbleMystery(i));
            bubble.SetShuffling(LevelManager.Instance.IsBubbleShuffling(i));
            bubble.SetShadowCats(LevelManager.Instance.GetShadowCatFlags(i));

            LevelManager.Instance.GetTwinCatIndexes(i, out int twinA, out int twinB);
            bubble.SetTwinCats(twinA, twinB);

            bubble.SetBomb(LevelManager.Instance.GetBombCountdown(i));

            // Ẩn đi, chờ tới lượt mới hiện
            bubble.gameObject.SetActive(false);
        }

        // Tắt các bóng thừa của level trước (reset trước để mèo đang bay dở không bay tiếp)
        for (int i = levelBubbleCount; i < spawnedBubbles.Count; i++)
        {
            spawnedBubbles[i].ResetBubble();
            spawnedBubbles[i].gameObject.SetActive(false);
        }

        SetUpWoodenBoxes();

        PlaceFirstBubbles();

        // Mèo trong các bóng đầu đứng thẳng ngay từ lúc sinh
        RefreshUprightCats(false);

        // Thùng gỗ hiện ngay đầu level (sau bóng thứ 0)
        ShowPendingBoxes();

        StartShowBubbles();
    }

    /// <summary>
    /// Đặt vị trí cho nhóm bóng đầu tiên (tối đa maxActiveBubbles), đặt bóng to trước để dễ xếp không bị chồng.
    /// </summary>
    void PlaceFirstBubbles()
    {
        int firstCount = Mathf.Min(levelBubbleCount, Mathf.Max(1, maxActiveBubbles));

        List<CatBubble> firstBubbles = new List<CatBubble>(firstCount);
        for (int i = 0; i < firstCount; i++)
            firstBubbles.Add(spawnedBubbles[i]);

        firstBubbles.Sort((a, b) => GetBubbleRadius(b).CompareTo(GetBubbleRadius(a)));

        placedPositions.Clear();
        placedRadiuses.Clear();

        foreach (CatBubble bubble in firstBubbles)
        {
            float radius = GetBubbleRadius(bubble);
            Vector2 pos = FindBubblePosition(radius);

            bubble.transform.localPosition = pos;
            placedPositions.Add(pos);
            placedRadiuses.Add(radius);
        }

        placedBubbleCount = firstCount;
    }

    /// <summary>
    /// CatBubble gọi khi vỡ: bóng chìa khóa thì mở bóng khóa cùng cặp,
    /// còn bóng chờ và chưa đủ maxActiveBubbles bóng trên màn hình thì bật thêm.
    /// </summary>
    void OnBubblePopped(CatBubble poppedBubble)
    {
        int index = spawnedBubbles.IndexOf(poppedBubble);
        if (index < 0 || index >= levelBubbleCount)
            return;

        if (poppedBubble.IsKey)
            UseKey(poppedBubble);

        HitNearbyBoxes(poppedBubble);

        // Nhiệm vụ hằng ngày: phá bóng
        DailyTaskManager.AddProgress(DailyTaskType.PopBubbles);

        bool hasNewBubble = false;

        while (placedBubbleCount < levelBubbleCount && GetAliveBubbleCount() < maxActiveBubbles)
        {
            PlaceNextBubble();
            hasNewBubble = true;
        }

        if (hasNewBubble)
        {
            // Bóng mới lọt vào nhóm bóng đầu thì mèo của nó xoay thẳng
            RefreshUprightCats(true);
            StartShowBubbles();
        }

        ReleaseIfNoPlayableBubble();
    }

    /// <summary>
    /// Đặt bóng tiếp theo (theo thứ tự sinh) vào chỗ trống, tránh các bóng đang còn trên màn hình.
    /// </summary>
    void PlaceNextBubble()
    {
        CatBubble bubble = spawnedBubbles[placedBubbleCount];

        placedPositions.Clear();
        placedRadiuses.Clear();

        // Chỉ tránh bóng còn mèo (bóng đang vỡ coi như đã trống chỗ)
        for (int i = 0; i < placedBubbleCount; i++)
        {
            CatBubble placed = spawnedBubbles[i];
            if (placed.RemainingCat <= 0)
                continue;

            placedPositions.Add(placed.transform.localPosition);
            placedRadiuses.Add(GetBubbleRadius(placed));
        }

        AddActiveBoxesToPlaced();

        bubble.transform.localPosition = FindBubblePosition(GetBubbleRadius(bubble));
        placedBubbleCount++;
    }

    // Số bóng đã đặt (đang hiện hoặc chờ hiện) và còn mèo
    int GetAliveBubbleCount()
    {
        int count = 0;

        for (int i = 0; i < placedBubbleCount; i++)
        {
            if (spawnedBubbles[i].RemainingCat > 0)
                count++;
        }

        return count;
    }

    void StartShowBubbles()
    {
        if (spawnCoroutine == null && shownBubbleCount < placedBubbleCount)
            spawnCoroutine = StartCoroutine(ShowPlacedBubbles());
    }

    /// <summary>
    /// Hiện lần lượt các bóng đã đặt vị trí, mỗi bóng cách nhau bubbleSpawnInterval giây.
    /// Trong lúc chạy mà có bóng mới được đặt thêm thì hiện luôn bóng đó.
    /// </summary>
    IEnumerator ShowPlacedBubbles()
    {
        WaitForSeconds wait = new WaitForSeconds(bubbleSpawnInterval);

        while (shownBubbleCount < placedBubbleCount)
        {
            CatBubble bubble = spawnedBubbles[shownBubbleCount];
            shownBubbleCount++;

            bubble.gameObject.SetActive(true);
            bubble.PlayAppear();

            // Thùng gỗ hẹn hiện sau bóng này
            ShowPendingBoxes();

            // Bóng cuối không cần chờ
            if (shownBubbleCount < placedBubbleCount)
                yield return wait;
        }

        spawnCoroutine = null;
    }

    /// <summary>
    /// Mèo trong uprightBubbleCount bóng đầu (theo thứ tự sinh, bỏ bóng đã vỡ) đứng thẳng,
    /// các bóng sau giữ góc nghiêng ban đầu.
    /// </summary>
    public void RefreshUprightCats(bool animate)
    {
        int levelBubbleCount = Mathf.Min(LevelManager.Instance.BubbleCatIDs.Count, spawnedBubbles.Count);
        int uprightCount = 0;

        for (int i = 0; i < levelBubbleCount; i++)
        {
            CatBubble bubble = spawnedBubbles[i];

            if (bubble.RemainingCat <= 0)
                continue;

            bool upright = uprightCount < uprightBubbleCount;
            bubble.SetCatsUpright(upright, animate);
            uprightCount++;
        }
    }

    CatBubble GetBubble(int index)
    {
        if (index < spawnedBubbles.Count)
            return spawnedBubbles[index];

        CatBubble bubble = Instantiate(catBubblePrefab, bubbleContainer).GetComponent<CatBubble>();
        spawnedBubbles.Add(bubble);

        // Lắng nghe click của mọi con mèo trong bóng (chỉ đăng ký 1 lần lúc tạo, bóng được dùng lại qua các level)
        foreach (Cat cat in bubble.AllCats)
            cat.OnClicked += OnCatClicked;

        bubble.OnPopped += OnBubblePopped;

        return bubble;
    }

    float GetBubbleRadius(CatBubble bubble)
    {
        return bubble.Radius * bubble.transform.localScale.x;
    }

    /// <summary>
    /// Tìm vị trí ngẫu nhiên trong bubbleContainer không chồng lên các bóng đã đặt.
    /// Không tìm được thì lấy vị trí bị chồng ít nhất.
    /// </summary>
    Vector2 FindBubblePosition(float radius)
    {
        Rect area = bubbleContainer.rect;

        float minX = area.xMin + radius;
        float maxX = area.xMax - radius;
        float minY = area.yMin + radius;
        float maxY = area.yMax - radius;

        // Bóng to hơn vùng chứa thì đặt ở giữa
        if (minX > maxX) minX = maxX = area.center.x;
        if (minY > maxY) minY = maxY = area.center.y;

        Vector2 bestPos = area.center;
        float bestOverlap = float.MaxValue;

        for (int attempt = 0; attempt < maxPlaceAttempts; attempt++)
        {
            Vector2 pos = new Vector2(Random.Range(minX, maxX), Random.Range(minY, maxY));
            float overlap = GetMaxOverlap(pos, radius);

            if (overlap <= 0f)
                return pos;

            if (overlap < bestOverlap)
            {
                bestOverlap = overlap;
                bestPos = pos;
            }
        }

        return bestPos;
    }

    float GetMaxOverlap(Vector2 pos, float radius)
    {
        float maxOverlap = 0f;

        for (int i = 0; i < placedPositions.Count; i++)
        {
            float minDistance = radius + placedRadiuses[i] + bubbleSpacing;
            float overlap = minDistance - Vector2.Distance(pos, placedPositions[i]);

            if (overlap > maxOverlap)
                maxOverlap = overlap;
        }

        return maxOverlap;
    }

    #endregion


    #region FROZEN BUBBLE METHODS

    /// <summary>
    /// Mọi bóng đóng băng nằm cạnh bóng vừa được bấm mèo bị trừ 1 lần, hết lần thì vỡ băng.
    /// </summary>
    void UnfreezeNeighborBubbles(CatBubble sourceBubble)
    {
        for (int i = 0; i < shownBubbleCount; i++)
        {
            CatBubble bubble = spawnedBubbles[i];

            if (bubble == sourceBubble || !bubble.IsFrozen || bubble.RemainingCat <= 0)
                continue;

            if (IsNeighborBubble(sourceBubble, bubble))
                bubble.HitFrozen();
        }
    }

    /// <summary>
    /// 2 bóng "bên cạnh" nhau: khoảng hở giữa 2 viền bóng không quá frozenNeighborDistance.
    /// </summary>
    bool IsNeighborBubble(CatBubble a, CatBubble b)
    {
        float distance = Vector2.Distance(a.transform.localPosition, b.transform.localPosition);
        float gap = distance - GetBubbleRadius(a) - GetBubbleRadius(b);

        return gap <= frozenNeighborDistance;
    }

    /// <summary>
    /// Chống kẹt: đã đặt hết bóng mà không còn bóng nào bấm được (chỉ còn bóng đóng băng / bí ẩn / bị khóa)
    /// thì phá băng + lộ hết bóng bí ẩn. Không còn băng / bí ẩn mà vẫn kẹt (chỉ còn bóng khóa) thì mở khóa luôn.
    /// Chìa khóa đang bay thì chờ chìa tới nơi rồi mới kiểm tra.
    /// </summary>
    void ReleaseIfNoPlayableBubble()
    {
        if (placedBubbleCount < levelBubbleCount || activeKeyFlights > 0)
            return;

        bool hasFrozenOrMystery = false;
        bool hasLockedBubble = false;

        for (int i = 0; i < placedBubbleCount; i++)
        {
            CatBubble bubble = spawnedBubbles[i];
            if (bubble.RemainingCat <= 0)
                continue;

            if (!bubble.IsBlocked)
                return;

            hasFrozenOrMystery |= bubble.IsFrozen || bubble.IsMystery;
            hasLockedBubble |= bubble.IsLocked;
        }

        if (!hasFrozenOrMystery && !hasLockedBubble)
            return;

        for (int i = 0; i < placedBubbleCount; i++)
        {
            CatBubble bubble = spawnedBubbles[i];
            if (bubble.RemainingCat <= 0)
                continue;

            if (hasFrozenOrMystery)
            {
                bubble.Unfreeze();
                bubble.RevealMystery(true);
            }
            else
                bubble.Unlock(true);
        }
    }



    #endregion


    #region WOODEN BOX METHODS

    /// <summary>
    /// Chuẩn bị thùng gỗ cho level: dùng lại thùng cũ trong pool, ẩn hết, chờ tới lượt hiện.
    /// </summary>
    void SetUpWoodenBoxes()
    {
        boxShowAfter.Clear();
        boxShowAfter.AddRange(LevelManager.Instance.WoodenBoxShowAfter);

        levelBoxCount = boxShowAfter.Count;
        shownBoxCount = 0;

        if (levelBoxCount > 0 && woodenBoxPrefab == null)
        {
            Debug.LogError("[GameManager] Level có thùng gỗ nhưng chưa gán woodenBoxPrefab");
            levelBoxCount = 0;
        }

        for (int i = 0; i < Mathf.Max(levelBoxCount, spawnedBoxes.Count); i++)
        {
            WoodenBox box = i < spawnedBoxes.Count ? spawnedBoxes[i] : CreateWoodenBox();
            box.ResetBox();
        }
    }

    WoodenBox CreateWoodenBox()
    {
        WoodenBox box = Instantiate(woodenBoxPrefab, bubbleContainer);
        spawnedBoxes.Add(box);
        return box;
    }

    /// <summary>
    /// Hiện các thùng đã tới lượt (hẹn sau bóng thứ N, N <= số bóng đã hiện), đặt vào chỗ trống giữa các bóng.
    /// </summary>
    void ShowPendingBoxes()
    {
        while (shownBoxCount < levelBoxCount && boxShowAfter[shownBoxCount] <= shownBubbleCount)
        {
            WoodenBox box = spawnedBoxes[shownBoxCount];
            shownBoxCount++;

            placedPositions.Clear();
            placedRadiuses.Clear();

            // Tránh bóng còn mèo đã được đặt và các thùng đang có
            for (int i = 0; i < placedBubbleCount; i++)
            {
                CatBubble placed = spawnedBubbles[i];
                if (placed.RemainingCat <= 0)
                    continue;

                placedPositions.Add(placed.transform.localPosition);
                placedRadiuses.Add(GetBubbleRadius(placed));
            }

            AddActiveBoxesToPlaced();

            box.Show(FindBubblePosition(box.Radius));
        }
    }

    // Thêm thùng đang có trên màn hình vào danh sách vật cản khi tìm chỗ đặt bóng / thùng mới
    void AddActiveBoxesToPlaced()
    {
        for (int i = 0; i < shownBoxCount && i < spawnedBoxes.Count; i++)
        {
            WoodenBox box = spawnedBoxes[i];
            if (!box.IsActive)
                continue;

            placedPositions.Add(box.transform.localPosition);
            placedRadiuses.Add(box.Radius);
        }
    }

    /// <summary>
    /// Bóng vừa vỡ: mọi thùng gỗ gần đó nứt thêm 1 lần.
    /// </summary>
    void HitNearbyBoxes(CatBubble poppedBubble)
    {
        for (int i = 0; i < shownBoxCount && i < spawnedBoxes.Count; i++)
        {
            WoodenBox box = spawnedBoxes[i];

            if (box.IsActive && GetBubbleBoxGap(poppedBubble, box) <= woodenBoxNeighborDistance)
                box.Hit();
        }
    }

    /// <summary>
    /// Khoảng hở giữa bóng và thùng (đơn vị UI của bubbleContainer, chạm / đè nhau thì &lt;= 0).
    /// Có collider thì đo đúng hình: hình tròn của bóng với hình chữ nhật (BoxCollider2D, kể cả khi thùng xoay).
    /// Thiếu collider thì ước lượng bằng 2 hình tròn.
    /// </summary>
    float GetBubbleBoxGap(CatBubble bubble, WoodenBox box)
    {
        Collider2D bubbleCollider = bubble.Collider;
        Collider2D boxCollider = box.BoxCollider;

        if (bubbleCollider != null && boxCollider != null && bubbleCollider.enabled && boxCollider.enabled)
        {
            ColliderDistance2D distance = Physics2D.Distance(bubbleCollider, boxCollider);

            if (distance.isValid)
            {
                // Physics2D đo theo đơn vị world, đổi sang đơn vị UI của bubbleContainer
                float worldToLocal = bubbleContainer.lossyScale.x != 0f ? 1f / bubbleContainer.lossyScale.x : 1f;
                return distance.distance * worldToLocal;
            }
        }

        float centerDistance = Vector2.Distance(bubble.transform.localPosition, box.transform.localPosition);
        return centerDistance - GetBubbleRadius(bubble) - box.Radius;
    }

    #endregion


    #region SHADOW CAT BED METHODS

    /// <summary>
    /// Chọn ổ bóng đen của level: theo shadowCatBedOrders (ổ thứ mấy từ trái sang) nếu có,
    /// không thì chọn ngẫu nhiên shadowCatBedCount ổ trong các ổ đang mở.
    /// </summary>
    void SetUpShadowCatBeds()
    {
        LevelData level = LevelManager.Instance.CurrentLevel;

        foreach (CatBed bed in catBeds)
        {
            if (bed != null)
                bed.SetShadowBed(false);
        }

        if (level == null)
            return;

        if (level.HasCustomShadowCatBedOrders)
        {
            foreach (int order in level.shadowCatBedOrders)
            {
                int index = order - 1;

                if (index < 0 || index >= catBeds.Length || catBeds[index] == null)
                {
                    Debug.LogWarning($"[GameManager] Level {level.level}: không có ổ thứ {order}, bỏ qua ổ bóng đen này");
                    continue;
                }

                catBeds[index].SetShadowBed(true);
            }

            return;
        }

        if (level.shadowCatBedCount <= 0)
            return;

        List<CatBed> unlockedBeds = new List<CatBed>();
        foreach (CatBed bed in catBeds)
        {
            if (bed != null && bed.IsUnlocked)
                unlockedBeds.Add(bed);
        }

        for (int i = 0; i < level.shadowCatBedCount && unlockedBeds.Count > 0; i++)
        {
            int pick = Random.Range(0, unlockedBeds.Count);
            unlockedBeds[pick].SetShadowBed(true);
            unlockedBeds.RemoveAt(pick);
        }
    }

    #endregion


    #region BOMB BUBBLE METHODS

    /// <summary>
    /// Mọi bóng bom đang hiện trên màn hình (còn mèo) trừ 1 lượt; về 0 thì nổ.
    /// </summary>
    void TickBombBubbles()
    {
        for (int i = 0; i < shownBubbleCount && i < spawnedBubbles.Count; i++)
        {
            CatBubble bubble = spawnedBubbles[i];

            if (!bubble.IsBomb || bubble.RemainingCat <= 0 || !bubble.gameObject.activeInHierarchy)
                continue;

            if (bubble.TickBomb())
                ExplodeBomb(bubble);
        }
    }

    /// <summary>
    /// Bom nổ: mọi mèo còn trong bóng bị đẩy thẳng vào khay (khay đầy thì thua như bình thường).
    /// </summary>
    void ExplodeBomb(CatBubble bubble)
    {
        bubble.ExplodeBomb();

        // Khay hết chỗ thì mèo còn lại ở yên trong bóng (khay đầy sẽ xử lý thua / Full Tray sau khi mèo bay tới)
        foreach (Cat cat in bubble.GetRemainingCats())
            SendCatToTray(cat);
    }

    #endregion


    #region SHUFFLING BUBBLE METHODS

    /// <summary>
    /// Mọi bóng xáo trộn đang hiện (còn mèo, không bị băng / khóa / bí ẩn che) đổi chỗ mèo bên trong.
    /// </summary>
    void ShuffleShufflingBubbles()
    {
        for (int i = 0; i < shownBubbleCount && i < spawnedBubbles.Count; i++)
        {
            CatBubble bubble = spawnedBubbles[i];

            if (bubble.IsShuffling && !bubble.IsBlocked && bubble.RemainingCat > 1)
                bubble.ShuffleCats();
        }
    }

    #endregion


    #region LOCKED BUBBLE METHODS

    /// <summary>
    /// Bóng chìa khóa vừa vỡ: chìa khóa nảy lên rồi bay tới ổ khóa của bóng khóa cùng cặp, tới nơi thì mở khóa.
    /// Bóng khóa chưa hiện trên màn hình thì mở luôn không cần hiệu ứng.
    /// </summary>
    void UseKey(CatBubble keyBubble)
    {
        CatBubble lockedBubble = FindLockedBubble(keyBubble.LockPairId);
        if (lockedBubble == null)
            return;

        int lockedIndex = spawnedBubbles.IndexOf(lockedBubble);
        bool isLockVisible = lockedIndex < shownBubbleCount && lockedBubble.gameObject.activeInHierarchy;
        Image keyImage = keyBubble.KeyImage;

        if (!isLockVisible || keyImage == null || catFlyContainer == null)
        {
            lockedBubble.Unlock(isLockVisible);
            return;
        }

        // Bản sao chìa khóa bay trên cùng, đúng vị trí + kích thước chìa trên bóng
        Image flyKey = GetKeyFlyImage();
        RectTransform flyRect = flyKey.rectTransform;
        RectTransform keyRect = keyImage.rectTransform;

        flyKey.sprite = keyImage.sprite;
        flyKey.color = keyImage.color;
        flyKey.material = keyImage.material;
        flyKey.preserveAspect = keyImage.preserveAspect;

        float scaleRatio = keyRect.lossyScale.x / catFlyContainer.lossyScale.x;
        flyRect.sizeDelta = keyRect.rect.size * scaleRatio;
        flyRect.position = keyRect.TransformPoint(keyRect.rect.center);
        flyRect.rotation = Quaternion.identity;
        flyRect.localScale = Vector3.one;
        flyRect.SetAsLastSibling();

        keyBubble.HideKeyImage();
        activeKeyFlights++;

        Vector3 startPos = flyRect.position;

        Sequence keySeq = DOTween.Sequence().SetTarget(flyRect);

        // Nảy to lên
        keySeq.Append(flyRect.DOScale(Vector3.one * 1.3f, keyPopDuration).SetEase(Ease.OutBack));

        // Bay tới ổ khóa (tính lại đích mỗi frame phòng bóng khóa bị di chuyển), xoay 1 vòng, thu về kích thước cũ
        keySeq.Append(DOTween.To(() => 0f,
                t => flyRect.position = Vector3.LerpUnclamped(startPos, lockedBubble.LockWorldPosition, t),
                1f, keyFlyDuration)
            .SetEase(Ease.InOutSine));
        keySeq.Join(flyRect.DOScale(Vector3.one, keyFlyDuration).SetEase(Ease.InQuad));
        keySeq.Join(flyRect.DORotate(new Vector3(0f, 0f, -360f), keyFlyDuration, RotateMode.FastBeyond360).SetEase(Ease.InOutSine));

        keySeq.OnComplete(() =>
        {
            flyKey.gameObject.SetActive(false);
            activeKeyFlights = Mathf.Max(0, activeKeyFlights - 1);

            lockedBubble.Unlock(true);
            ReleaseIfNoPlayableBubble();
        });
    }

    CatBubble FindLockedBubble(int pairId)
    {
        for (int i = 0; i < levelBubbleCount; i++)
        {
            CatBubble bubble = spawnedBubbles[i];

            if (bubble.IsLocked && bubble.LockPairId == pairId)
                return bubble;
        }

        return null;
    }

    /// <summary>
    /// Ảnh chìa khóa bay: tạo "sạch" (chỉ RectTransform + Image) trong catFlyContainer, dùng lại qua pool.
    /// </summary>
    Image GetKeyFlyImage()
    {
        foreach (Image pooledKey in keyFlyPool)
        {
            if (!pooledKey.gameObject.activeSelf)
            {
                pooledKey.gameObject.SetActive(true);
                return pooledKey;
            }
        }

        GameObject keyObject = new GameObject("Key Fly Image", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        keyObject.layer = catFlyContainer.gameObject.layer;

        RectTransform rect = (RectTransform)keyObject.transform;
        rect.SetParent(catFlyContainer, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);

        Image keyImage = keyObject.GetComponent<Image>();
        keyImage.raycastTarget = false;

        keyFlyPool.Add(keyImage);
        return keyImage;
    }

    void StopKeyFlights()
    {
        foreach (Image flyKey in keyFlyPool)
        {
            flyKey.rectTransform.DOKill();
            flyKey.gameObject.SetActive(false);
        }

        activeKeyFlights = 0;
    }

    #endregion


    #region CAT QUERY METHODS

    /// <summary>
    /// Lấy mèo đang hiển thị trong maxBubbleCount bóng đầu (thứ tự sinh, bỏ bóng đã vỡ / chưa sinh ra).
    /// catID = -1: mọi loại. maxCats: lấy tối đa bao nhiêu con. Không lấy mèo đang bay.
    /// Dùng cho power-up (làm đầy ổ, trộn mèo).
    /// </summary>
    public List<Cat> GetCatsInBubbles(int maxBubbleCount, int catID = -1, int maxCats = int.MaxValue)
    {
        List<Cat> result = new List<Cat>();

        int levelBubbleCount = Mathf.Min(LevelManager.Instance.BubbleCatIDs.Count, spawnedBubbles.Count);
        int checkedBubbles = 0;

        for (int i = 0; i < levelBubbleCount && checkedBubbles < maxBubbleCount && result.Count < maxCats; i++)
        {
            CatBubble bubble = spawnedBubbles[i];

            // Bóng đã vỡ, chưa hiện lên màn hình, đang đóng băng hoặc bị khóa thì bỏ qua
            if (bubble.RemainingCat <= 0 || bubble.Cats == null || !bubble.gameObject.activeInHierarchy || bubble.IsBlocked)
                continue;

            checkedBubbles++;

            foreach (Cat cat in bubble.Cats)
            {
                if (result.Count >= maxCats)
                    break;

                if (!cat.gameObject.activeInHierarchy || cat.IsFlying)
                    continue;

                if (catID >= 0 && cat.CatID != catID)
                    continue;

                result.Add(cat);
            }
        }

        return result;
    }

    /// <summary>
    /// Đếm số mèo còn lại của từng loại chưa được ổ nào nhận:
    /// mèo còn nằm trong bóng (cả bóng chưa sinh ra) + mèo trong khay (kể cả đang bay tới khay).
    /// Mèo đang bay tới ổ đã được tính vào ổ nên không đếm.
    /// </summary>
    public Dictionary<int, int> GetRemainingCatCounts()
    {
        Dictionary<int, int> counts = new Dictionary<int, int>();

        int levelBubbleCount = Mathf.Min(LevelManager.Instance.BubbleCatIDs.Count, spawnedBubbles.Count);

        for (int i = 0; i < levelBubbleCount; i++)
        {
            CatBubble bubble = spawnedBubbles[i];

            if (bubble.RemainingCat <= 0 || bubble.Cats == null)
                continue;

            foreach (Cat cat in bubble.Cats)
            {
                if (!cat.gameObject.activeSelf || cat.IsFlying)
                    continue;

                counts.TryGetValue(cat.CatID, out int count);
                counts[cat.CatID] = count + 1;
            }
        }

        if (catTray != null)
        {
            foreach (int trayCatID in catTray.GetCatIDsInTray())
            {
                counts.TryGetValue(trayCatID, out int count);
                counts[trayCatID] = count + catTray.CountCatsByID(trayCatID);
            }

            // Mèo trong ô 6 (power-up Dọn khay) cũng còn chờ vào ổ
            foreach (int vacuumedCatID in catTray.GetVacuumedCatTypes())
            {
                counts.TryGetValue(vacuumedCatID, out int count);
                counts[vacuumedCatID] = count + catTray.CountVacuumedCatsByID(vacuumedCatID);
            }
        }

        return counts;
    }

    /// <summary>
    /// Kiểm tra bubbleCount bóng đầu tiên (theo thứ tự sinh) còn mèo, trả về danh sách ID mèo
    /// xếp từ nhiều nhất đến ít nhất. Bằng nhau thì loại xuất hiện trước đứng trước.
    /// Chỉ đếm mèo còn nằm trong bóng (không tính mèo đang bay / đã bay đi).
    /// </summary>
    public List<int> GetMostCommonCatIDs(int bubbleCount = 20)
    {
        Dictionary<int, int> catCounts = new Dictionary<int, int>();
        Dictionary<int, int> firstSeenOrder = new Dictionary<int, int>();

        // Chỉ xét bóng của level hiện tại (bóng thừa của level trước nằm sau trong pool)
        int levelBubbleCount = Mathf.Min(LevelManager.Instance.BubbleCatIDs.Count, spawnedBubbles.Count);
        int checkedBubbles = 0;

        for (int i = 0; i < levelBubbleCount && checkedBubbles < bubbleCount; i++)
        {
            CatBubble bubble = spawnedBubbles[i];

            // Bóng đã vỡ / đang đóng băng / bị khóa (chưa lấy được mèo) thì bỏ qua, không tính vào 20 bóng
            if (bubble.RemainingCat <= 0 || bubble.Cats == null || bubble.IsBlocked)
                continue;

            checkedBubbles++;

            foreach (Cat cat in bubble.Cats)
            {
                if (!cat.gameObject.activeSelf || cat.IsFlying)
                    continue;

                if (!catCounts.ContainsKey(cat.CatID))
                {
                    catCounts[cat.CatID] = 0;
                    firstSeenOrder[cat.CatID] = firstSeenOrder.Count;
                }

                catCounts[cat.CatID]++;
            }
        }

        List<int> result = new List<int>(catCounts.Keys);
        result.Sort((a, b) =>
        {
            int compare = catCounts[b].CompareTo(catCounts[a]);
            return compare != 0 ? compare : firstSeenOrder[a].CompareTo(firstSeenOrder[b]);
        });

        return result;
    }

    #endregion
}