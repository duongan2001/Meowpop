using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Loại nhiệm vụ hằng ngày. Tên enum dùng làm key PlayerPrefs + key đa ngôn ngữ (dailytask.&lt;Type&gt;), thêm mới luôn ở cuối.
/// </summary>
public enum DailyTaskType
{
    ClaimDailyBonus,
    SpinWheel,
    PopBubbles,
    MatchCats,
    UsePowerUps,
    WinLevels,
    WatchAds
}

/// <summary>
/// Cấu hình 1 nhiệm vụ: mục tiêu, thưởng xu, mô tả mặc định (tiếng Anh, {0} = mục tiêu).
/// </summary>
public class DailyTaskDefinition
{
    public DailyTaskType type;
    public int target;
    public int rewardCoin;
    public string defaultDescription;

    public DailyTaskDefinition(DailyTaskType type, int target, int rewardCoin, string defaultDescription)
    {
        this.type = type;
        this.target = target;
        this.rewardCoin = rewardCoin;
        this.defaultDescription = defaultDescription;
    }
}

/// <summary>
/// Dữ liệu nhiệm vụ hằng ngày (static, không cần gắn vào object): mỗi ngày làm đủ các nhiệm vụ trong Definitions
/// (đúng thứ tự), lưu tiến trình + trạng thái đã nhận bằng PlayerPrefs, sang ngày mới thì reset về 0.
/// Các script gameplay gọi DailyTaskManager.AddProgress(type, amount) khi người chơi làm việc tương ứng.
/// </summary>
public static class DailyTaskManager
{
    #region VARIABLES

    public const int TASKS_PER_DAY = 4;     // số ô nhiệm vụ trên panel

    const string DATE_KEY = "dailyTaskDate";                 // ngày của bộ nhiệm vụ hiện tại (yyyyMMdd)
    const string PROGRESS_KEY_PREFIX = "dailyTaskProgress_"; // + tên nhiệm vụ
    const string CLAIMED_KEY_PREFIX = "dailyTaskClaimed_";   // + tên nhiệm vụ

    /// <summary>
    /// Danh sách nhiệm vụ mỗi ngày, hiện đúng thứ tự này (Task 1 -> Task 4). Sửa mục tiêu / thưởng ở đây.
    /// Các loại khác trong enum (SpinWheel, PopBubbles, WinLevels) vẫn đếm được nếu sau này thêm vào danh sách.
    /// </summary>
    public static readonly DailyTaskDefinition[] Definitions =
    {
        new DailyTaskDefinition(DailyTaskType.MatchCats, 60, 80, "Match {0} cats"),
        new DailyTaskDefinition(DailyTaskType.UsePowerUps, 2, 80, "Use {0} power-ups"),
        new DailyTaskDefinition(DailyTaskType.WatchAds, 3, 100, "Watch {0} ads"),
        new DailyTaskDefinition(DailyTaskType.ClaimDailyBonus, 1, 30, "Claim the daily bonus"),
    };

    /// <summary>
    /// Gọi khi tiến trình thay đổi / sang ngày mới (panel đang mở thì cập nhật lại).
    /// </summary>
    public static event Action OnTasksChanged;

    static readonly List<DailyTaskType> todayTasks = new List<DailyTaskType>();

    #endregion


    #region PUBLIC METHODS

    /// <summary>
    /// Các nhiệm vụ của hôm nay (sang ngày mới thì tự chọn bộ mới).
    /// </summary>
    public static IReadOnlyList<DailyTaskType> GetTodayTasks()
    {
        EnsureToday();
        return todayTasks;
    }

    /// <summary>
    /// Cộng tiến trình cho nhiệm vụ (chỉ tính nếu hôm nay có nhiệm vụ đó và chưa đủ mục tiêu).
    /// </summary>
    public static void AddProgress(DailyTaskType type, int amount = 1)
    {
        if (amount <= 0)
            return;

        EnsureToday();

        if (!todayTasks.Contains(type))
            return;

        DailyTaskDefinition definition = GetDefinition(type);
        if (definition == null)
            return;

        int progress = GetProgress(type);
        if (progress >= definition.target)
            return;

        PlayerPrefs.SetInt(PROGRESS_KEY_PREFIX + type, Mathf.Min(definition.target, progress + amount));
        PlayerPrefs.Save();

        OnTasksChanged?.Invoke();
    }

    public static int GetProgress(DailyTaskType type)
    {
        return PlayerPrefs.GetInt(PROGRESS_KEY_PREFIX + type, 0);
    }

    public static bool IsCompleted(DailyTaskType type)
    {
        DailyTaskDefinition definition = GetDefinition(type);
        return definition != null && GetProgress(type) >= definition.target;
    }

    public static bool IsClaimed(DailyTaskType type)
    {
        return PlayerPrefs.GetInt(CLAIMED_KEY_PREFIX + type, 0) == 1;
    }

    // Có nhiệm vụ đã xong mà chưa nhận (dùng cho chấm đỏ trên nút Daily Tasks nếu cần)
    public static bool HasClaimableTask
    {
        get
        {
            foreach (DailyTaskType type in GetTodayTasks())
            {
                if (IsCompleted(type) && !IsClaimed(type))
                    return true;
            }

            return false;
        }
    }

    /// <summary>
    /// Đánh dấu đã nhận + cộng xu thưởng. Trả về false nếu chưa xong / đã nhận.
    /// </summary>
    public static bool Claim(DailyTaskType type, out int rewardCoin)
    {
        rewardCoin = 0;
        EnsureToday();

        DailyTaskDefinition definition = GetDefinition(type);
        if (definition == null || !todayTasks.Contains(type) || !IsCompleted(type) || IsClaimed(type))
            return false;

        rewardCoin = definition.rewardCoin;

        PlayerPrefs.SetInt(CLAIMED_KEY_PREFIX + type, 1);
        DataManager.Instance.SaveCoinData(DataManager.Instance.LoadCoinData() + rewardCoin);
        PlayerPrefs.Save();

        OnTasksChanged?.Invoke();
        return true;
    }

    public static DailyTaskDefinition GetDefinition(DailyTaskType type)
    {
        foreach (DailyTaskDefinition definition in Definitions)
        {
            if (definition.type == type)
                return definition;
        }

        return null;
    }

    /// <summary>
    /// Thời gian còn lại tới 0h (lúc đổi bộ nhiệm vụ).
    /// </summary>
    public static TimeSpan GetTimeUntilReset()
    {
        DateTime now = DateTime.Now;
        return now.Date.AddDays(1) - now;
    }

    /// <summary>
    /// Test: reset tiến trình nhiệm vụ hôm nay về 0 như sang ngày mới.
    /// </summary>
    public static void ResetToday()
    {
        PlayerPrefs.DeleteKey(DATE_KEY);
        PlayerPrefs.Save();

        todayTasks.Clear();
        EnsureToday();
    }

    /// <summary>
    /// Test: hoàn thành ngay toàn bộ nhiệm vụ hôm nay (chưa nhận thưởng).
    /// </summary>
    public static void CompleteAllToday()
    {
        foreach (DailyTaskType type in GetTodayTasks())
        {
            DailyTaskDefinition definition = GetDefinition(type);
            if (definition != null)
                PlayerPrefs.SetInt(PROGRESS_KEY_PREFIX + type, definition.target);
        }

        PlayerPrefs.Save();
        OnTasksChanged?.Invoke();
    }

    #endregion


    #region DAY METHODS

    /// <summary>
    /// Nhiệm vụ hôm nay = toàn bộ Definitions theo đúng thứ tự. Sang ngày mới thì xóa tiến trình + trạng thái nhận.
    /// </summary>
    static void EnsureToday()
    {
        if (todayTasks.Count != Definitions.Length)
        {
            todayTasks.Clear();
            foreach (DailyTaskDefinition definition in Definitions)
                todayTasks.Add(definition.type);
        }

        string today = DateTime.Now.ToString("yyyyMMdd");
        if (PlayerPrefs.GetString(DATE_KEY, "") == today)
            return;

        // Ngày mới: reset tiến trình + trạng thái nhận của mọi loại nhiệm vụ
        foreach (DailyTaskType type in Enum.GetValues(typeof(DailyTaskType)))
        {
            PlayerPrefs.DeleteKey(PROGRESS_KEY_PREFIX + type);
            PlayerPrefs.DeleteKey(CLAIMED_KEY_PREFIX + type);
        }

        PlayerPrefs.SetString(DATE_KEY, today);
        PlayerPrefs.Save();

        OnTasksChanged?.Invoke();
    }

    #endregion
}