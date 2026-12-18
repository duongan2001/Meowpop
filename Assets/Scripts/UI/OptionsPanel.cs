using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 1 nút trong Panel - Options + chấm đỏ thông báo của nó.
/// </summary>
[Serializable]
public class OptionItem
{
    public Button button;
    [Tooltip("Chấm đỏ trên nút (có quà / có thể nhận)")]
    public GameObject notificationDot;
}

/// <summary>
/// Panel - Options (mở bằng nút menu góc trên): các nút Starter Pack, Daily Bonus, Lucky Spin, Daily Tasks, Shop.
/// Mỗi nút có chấm đỏ khi có thứ để nhận; nút menu cũng có chấm đỏ nếu có ít nhất 1 nút có chấm.
/// Starter Pack chỉ hiện khi ưu đãi còn. Bấm nút thì mở panel tương ứng (panel đó tự tắt Options).
/// Gán OnClick các nút trong Editor.
/// </summary>
public class OptionsPanel : PanelBaseUIController
{
    #region VARIABLES

    [Header("--- BUTTONS ---")]
    [SerializeField] OptionItem starterPack;
    [Tooltip("Button - Subscription (VIP) - ẩn khi đã là VIP")]
    [SerializeField] OptionItem subscription;
    [SerializeField] OptionItem dailyBonus;
    [SerializeField] OptionItem luckySpin;
    [SerializeField] OptionItem dailyTasks;
    [SerializeField] OptionItem shop;

    [Header("--- PANELS ---")]
    [SerializeField] StarterPackPanel starterPackPanel;
    [SerializeField] DailyBonusPanel dailyBonusPanel;
    [SerializeField] SpinPanel spinPanel;
    [SerializeField] DailyTasksPanel dailyTasksPanel;
    [SerializeField] ShopPanel shopPanel;
    [SerializeField] SubscriptionPanel subscriptionPanel;

    [Header("--- MENU BUTTON ---")]
    [Tooltip("Chấm đỏ trên nút menu góc trên màn hình chơi (nằm ngoài panel)")]
    [SerializeField] GameObject menuNotificationDot;

    #endregion


    #region PANEL METHODS

    /// <summary>
    /// Gán vào OnClick của nút menu góc trên: cập nhật các nút + chấm đỏ rồi hiện panel.
    /// </summary>
    public void ShowOptions()
    {
        RefreshButtons();
        ShowDelay();
    }

    #endregion


    #region BUTTON METHODS

    // Gán vào OnClick của Button - Starter Pack
    // Gán vào OnClick của Button - Subscription
    public void OnSubscriptionButtonClick()
    {
        if (subscriptionPanel != null)
            subscriptionPanel.ShowSubscription();
    }

    public void OnStarterPackButtonClick()
    {
        if (starterPackPanel != null)
            starterPackPanel.ShowStarterPack();
    }

    // Gán vào OnClick của Button - Daily Bonus
    public void OnDailyBonusButtonClick()
    {
        if (dailyBonusPanel != null)
            dailyBonusPanel.ShowDailyBonus();
    }

    // Gán vào OnClick của Button - Lucky Spin
    public void OnLuckySpinButtonClick()
    {
        if (spinPanel != null)
            spinPanel.ShowSpin();
    }

    // Gán vào OnClick của Button - Daily Tasks
    public void OnDailyTasksButtonClick()
    {
        if (dailyTasksPanel != null)
            dailyTasksPanel.ShowDailyTasks();
    }

    // Gán vào OnClick của Button - Shop
    public void OnShopButtonClick()
    {
        if (shopPanel != null)
            shopPanel.ShowShop();
    }

    // Gán vào OnClick của Button - Close
    public void OnCloseButtonClick()
    {
        Hide();
    }

    #endregion


    #region REFRESH METHODS

    /// <summary>
    /// Ẩn / hiện nút Starter Pack, bật / tắt chấm đỏ từng nút và chấm đỏ trên nút menu.
    /// GameManager gọi định kỳ (panel tắt vẫn cập nhật được chấm đỏ nút menu).
    /// </summary>
    public void RefreshButtons()
    {
        bool hasStarterPack = IsStarterPackAvailable();

        // Đã là VIP thì ẩn nút VIP
        bool isVip = IAPManager.Instance != null && IAPManager.Instance.IsVip;
        if (subscription.button != null)
            subscription.button.gameObject.SetActive(!isVip);

        if (starterPack.button != null)
            starterPack.button.gameObject.SetActive(hasStarterPack);

        bool starterPackDot = hasStarterPack;
        bool dailyBonusDot = dailyBonusPanel != null && dailyBonusPanel.CanClaimToday;
        bool luckySpinDot = spinPanel != null && spinPanel.HasFreeSpin;
        bool dailyTasksDot = DailyTaskManager.HasClaimableTask;

        SetDot(starterPack, starterPackDot);
        SetDot(dailyBonus, dailyBonusDot);
        SetDot(luckySpin, luckySpinDot);
        SetDot(dailyTasks, dailyTasksDot);
        SetDot(shop, false);
        SetDot(subscription, false);

        if (menuNotificationDot != null)
            menuNotificationDot.SetActive(starterPackDot || dailyBonusDot || luckySpinDot || dailyTasksDot);
    }

    bool IsStarterPackAvailable()
    {
        if (starterPackPanel == null)
            return false;

        int level = GameManager.Instance != null ? GameManager.Instance.PlayingLevelNumber : 1;
        return starterPackPanel.IsOfferAvailable(level);
    }

    void SetDot(OptionItem item, bool isActive)
    {
        if (item != null && item.notificationDot != null && item.notificationDot.activeSelf != isActive)
            item.notificationDot.SetActive(isActive);
    }

    #endregion
}