using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_ANDROID
using Unity.Notifications.Android;
#elif UNITY_IOS
using Unity.Notifications.iOS;
#endif

/// <summary>
/// Thông báo đẩy local (package com.unity.mobile.notifications 2.3.x), không cần server.
/// Mỗi lần người chơi rời game (pause / quit): xóa lịch cũ rồi hẹn lại các thông báo:
///  - Daily Bonus sẵn sàng (sáng hôm sau, nếu hôm nay đã nhận; chưa nhận thì tối nay)
///  - Lượt quay Lucky Spin free (chiều hôm sau, nếu hôm nay đã quay; chưa quay thì tối nay)
///  - Nhắc quay lại chơi sau 3 ngày và 7 ngày không vào game
///  - Starter Pack sắp hết hạn (trước khi ưu đãi 3 ngày kết thúc)
/// Vào lại game thì xóa hết thông báo đã hẹn / đang hiện.
/// Nội dung lấy theo ngôn ngữ đang chọn (key noti.* trong file Localization).
/// </summary>
public class NotificationManager : MonoBehaviour
{
    #region VARIABLES

    const string PERMISSION_ASKED_KEY = "notificationPermissionAsked";

    const string CHANNEL_ID = "meowpop_default";
    const string CHANNEL_NAME = "Meowpop";
    const string CHANNEL_DESCRIPTION = "Daily rewards and reminders";

    [Header("--- REFERENCES ---")]
    [SerializeField] DailyBonusPanel dailyBonusPanel;
    [SerializeField] SpinPanel spinPanel;
    [SerializeField] StarterPackPanel starterPackPanel;

    [Header("--- PERMISSION ---")]
    [Tooltip("Từ level này mới hỏi quyền gửi thông báo (để người chơi làm quen game trước)")]
    [SerializeField] int requestPermissionFromLevel = 2;

    [Header("--- SCHEDULE (giờ trên máy người chơi) ---")]
    [Tooltip("Giờ nhắc Daily Bonus khi hôm nay đã nhận (sáng hôm sau)")]
    [Range(0, 23)] [SerializeField] int dailyBonusHour = 9;
    [Tooltip("Giờ nhắc lượt quay free khi hôm nay đã quay (chiều hôm sau)")]
    [Range(0, 23)] [SerializeField] int freeSpinHour = 17;
    [Tooltip("Hôm nay chưa nhận / chưa quay thì nhắc vào giờ này tối nay (nếu chưa qua)")]
    [Range(0, 23)] [SerializeField] int sameDayReminderHour = 20;
    [Tooltip("Không vào game bao nhiêu ngày thì nhắc quay lại")]
    [SerializeField] int[] comebackDays = { 3, 7 };
    [Tooltip("Nhắc Starter Pack trước khi hết hạn bao nhiêu giờ")]
    [SerializeField] float starterPackReminderHours = 6f;
    [Tooltip("Không gửi thông báo trong khoảng đêm này (giờ bắt đầu - giờ kết thúc), dời sang giờ kết thúc")]
    [Range(0, 23)] [SerializeField] int quietStartHour = 22;
    [Range(0, 23)] [SerializeField] int quietEndHour = 8;

    bool isInitialized;

    #endregion


    #region UNITY METHODS

    private void Start()
    {
        InitializeChannel();
        ClearAllNotifications();
        StartCoroutine(RequestPermissionRoutine());
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
            ScheduleAll();
        else
            ClearAllNotifications();
    }

    private void OnApplicationQuit()
    {
        ScheduleAll();
    }

    #endregion


    #region SETUP METHODS

    void InitializeChannel()
    {
        if (isInitialized)
            return;

        isInitialized = true;

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel
        {
            Id = CHANNEL_ID,
            Name = CHANNEL_NAME,
            Description = CHANNEL_DESCRIPTION,
            Importance = Importance.Default
        });
#endif
    }

    /// <summary>
    /// Hỏi quyền 1 lần (Android 13+ / iOS), chỉ khi đã tới requestPermissionFromLevel.
    /// </summary>
    IEnumerator RequestPermissionRoutine()
    {
        if (PlayerPrefs.GetInt(PERMISSION_ASKED_KEY, 0) == 1)
            yield break;

        // Chờ tới level hỏi quyền (người chơi qua level trong lúc chơi thì hỏi luôn)
        while (GameManager.Instance == null || GameManager.Instance.PlayingLevelNumber < requestPermissionFromLevel)
            yield return new WaitForSecondsRealtime(2f);

        // Không hỏi chen vào lúc đang có popup / quảng cáo
        while (PanelBaseUIController.HasOpenPanel
               || (MaxAdManager.Instance != null && MaxAdManager.Instance.IsFullScreenAdShowing))
            yield return new WaitForSecondsRealtime(1f);

        PlayerPrefs.SetInt(PERMISSION_ASKED_KEY, 1);
        PlayerPrefs.Save();

#if UNITY_ANDROID && !UNITY_EDITOR
        PermissionRequest request = new PermissionRequest();
        while (request.Status == PermissionStatus.RequestPending)
            yield return null;

        Debug.Log("[Notification] Android permission: " + request.Status);
#elif UNITY_IOS && !UNITY_EDITOR
        using (AuthorizationRequest request = new AuthorizationRequest(
                   AuthorizationOption.Alert | AuthorizationOption.Badge | AuthorizationOption.Sound, false))
        {
            while (!request.IsFinished)
                yield return null;

            Debug.Log("[Notification] iOS permission granted: " + request.Granted);
        }
#endif
    }

    #endregion


    #region SCHEDULE METHODS

    /// <summary>
    /// Xóa lịch cũ rồi hẹn lại toàn bộ thông báo theo trạng thái hiện tại.
    /// </summary>
    public void ScheduleAll()
    {
        InitializeChannel();
        ClearAllNotifications();

        DateTime now = DateTime.Now;
        List<DateTime> usedTimes = new List<DateTime>();

        // 1. Daily Bonus
        if (dailyBonusPanel != null)
        {
            DateTime time = dailyBonusPanel.CanClaimToday
                ? GetSameDayOrTomorrow(now, sameDayReminderHour, dailyBonusHour)
                : now.Date.AddDays(1).AddHours(dailyBonusHour);

            Schedule("noti.daily_bonus", "Your daily gift is ready! 🎁", "Come back and claim today's reward.", time, usedTimes);
        }

        // 2. Lucky Spin free
        if (spinPanel != null)
        {
            DateTime time = spinPanel.HasFreeSpin
                ? GetSameDayOrTomorrow(now, sameDayReminderHour, freeSpinHour)
                : now.Date.AddDays(1).AddHours(freeSpinHour);

            Schedule("noti.free_spin", "Free spin available!", "Spin the lucky wheel for coins and power-ups.", time, usedTimes);
        }

        // 3. Starter Pack sắp hết hạn
        int level = GameManager.Instance != null ? GameManager.Instance.PlayingLevelNumber : 1;
        if (starterPackPanel != null && starterPackPanel.TryGetOfferEndTime(level, out DateTime offerEnd))
        {
            DateTime time = offerEnd.AddHours(-starterPackReminderHours);
            if (time > now.AddMinutes(30))
                Schedule("noti.starter_pack", "Last chance! ⏰", "Your Starter Pack offer is ending soon.", time, usedTimes);
        }

        // 4. Nhắc quay lại chơi
        if (comebackDays != null)
        {
            foreach (int days in comebackDays)
            {
                if (days > 0)
                    Schedule("noti.comeback", "The cats miss you! 🐱", "New levels are waiting. Come back and play!", now.AddDays(days), usedTimes);
            }
        }
    }

    /// <summary>
    /// Hẹn 1 thông báo: dời khỏi giờ đêm, tránh trùng giờ với thông báo khác (cách nhau ít nhất 1 tiếng).
    /// </summary>
    void Schedule(string keyPrefix, string defaultTitle, string defaultBody, DateTime fireTime, List<DateTime> usedTimes)
    {
        fireTime = MoveOutOfQuietHours(fireTime);

        foreach (DateTime used in usedTimes)
        {
            if (Math.Abs((used - fireTime).TotalMinutes) < 60)
                fireTime = used.AddHours(1);
        }

        fireTime = MoveOutOfQuietHours(fireTime);

        if (fireTime <= DateTime.Now.AddMinutes(1))
            return;

        usedTimes.Add(fireTime);

        string title = MultiLanguageManager.Translate(keyPrefix + ".title", defaultTitle);
        string body = MultiLanguageManager.Translate(keyPrefix + ".body", defaultBody);

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidNotification notification = new AndroidNotification
        {
            Title = title,
            Text = body,
            FireTime = fireTime,
            SmallIcon = "icon_small",
            LargeIcon = "icon_large"
        };

        AndroidNotificationCenter.SendNotification(notification, CHANNEL_ID);
#elif UNITY_IOS && !UNITY_EDITOR
        iOSNotification notification = new iOSNotification
        {
            Identifier = keyPrefix + "_" + fireTime.Ticks,
            Title = title,
            Body = body,
            ShowInForeground = false,
            Badge = 1,
            Trigger = new iOSNotificationTimeIntervalTrigger
            {
                TimeInterval = fireTime - DateTime.Now,
                Repeats = false
            }
        };

        iOSNotificationCenter.ScheduleNotification(notification);
#endif

#if UNITY_EDITOR
        Debug.Log($"[Notification] {fireTime:dd/MM HH:mm} - {title}: {body}");
#endif
    }

    /// <summary>
    /// Xóa thông báo đã hẹn + đang hiện, xóa số trên icon app (iOS).
    /// </summary>
    public void ClearAllNotifications()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidNotificationCenter.CancelAllScheduledNotifications();
        AndroidNotificationCenter.CancelAllDisplayedNotifications();
#elif UNITY_IOS && !UNITY_EDITOR
        iOSNotificationCenter.RemoveAllScheduledNotifications();
        iOSNotificationCenter.RemoveAllDeliveredNotifications();
        iOSNotificationCenter.ApplicationBadge = 0;
#endif
    }

    #endregion


    #region HELPER METHODS

    // Hôm nay còn kịp giờ nhắc tối thì nhắc tối nay, không thì giờ nextDayHour hôm sau
    DateTime GetSameDayOrTomorrow(DateTime now, int sameDayHour, int nextDayHour)
    {
        DateTime today = now.Date.AddHours(sameDayHour);
        return today > now.AddMinutes(30) ? today : now.Date.AddDays(1).AddHours(nextDayHour);
    }

    // Rơi vào giờ đêm (VD 22h - 8h) thì dời tới quietEndHour
    DateTime MoveOutOfQuietHours(DateTime time)
    {
        int hour = time.Hour;
        bool isQuiet = quietStartHour > quietEndHour
            ? hour >= quietStartHour || hour < quietEndHour
            : hour >= quietStartHour && hour < quietEndHour;

        if (!isQuiet)
            return time;

        DateTime end = time.Date.AddHours(quietEndHour);
        if (end <= time)
            end = end.AddDays(1);

        return end;
    }

    #endregion


    #region TEST METHODS

    /// <summary>
    /// Test: hẹn lại toàn bộ thông báo ngay (Editor chỉ in ra Console danh sách thông báo + giờ gửi).
    /// </summary>
    [ContextMenu("Test/Schedule All")]
    public void TestScheduleAll()
    {
        ScheduleAll();
    }

    /// <summary>
    /// Test trên máy thật: gửi 1 thông báo sau 10 giây (thoát game ra ngoài để xem).
    /// </summary>
    [ContextMenu("Test/Send In 10 Seconds")]
    public void TestSendInTenSeconds()
    {
        InitializeChannel();

        string title = MultiLanguageManager.Translate("noti.comeback.title", "The cats miss you! 🐱");
        string body = MultiLanguageManager.Translate("noti.comeback.body", "New levels are waiting. Come back and play!");

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidNotificationCenter.SendNotification(new AndroidNotification
        {
            Title = title,
            Text = body,
            FireTime = DateTime.Now.AddSeconds(10),
            SmallIcon = "icon_small",
            LargeIcon = "icon_large"
        }, CHANNEL_ID);
#elif UNITY_IOS && !UNITY_EDITOR
        iOSNotificationCenter.ScheduleNotification(new iOSNotification
        {
            Identifier = "test_" + DateTime.Now.Ticks,
            Title = title,
            Body = body,
            ShowInForeground = true,
            ForegroundPresentationOption = PresentationOption.Alert | PresentationOption.Sound,
            Trigger = new iOSNotificationTimeIntervalTrigger { TimeInterval = TimeSpan.FromSeconds(10), Repeats = false }
        });
#endif
        Debug.Log("[Notification] Test: thông báo sẽ hiện sau 10 giây");
    }

    #endregion
}
