using Firebase.Analytics;
using UnityEngine;

/// <summary>
/// Gom các event Firebase về hành vi chơi level vào 1 chỗ (static, không cần gắn vào object).
/// Theo dõi lượt chơi hiện tại: số lần thử level, thời gian chơi, số power-up đã dùng, số lần cứu khay đầy.
///
/// Event:
///  level_start     level, attempt
///  level_win       level, attempt, duration_sec, power_ups_used, continues_used
///  level_lose      level, attempt, duration_sec, progress, power_ups_used, continues_used, reason
///  level_retry     level, attempt, duration_sec, after_lose (1 = chơi lại sau khi thua, 0 = bỏ dở giữa chừng)
///  level_continue  level, method (coin / ad), continue_index
///  power_up_use    level, power_up
///  catbed_unlock   level, method (coin / ad)
/// </summary>
public static class GameAnalytics
{
    #region VARIABLES

    const string ATTEMPT_KEY_PREFIX = "analyticsLevelAttempt_";

    static int level;
    static int attempt;
    static float startTime;
    static int powerUpsUsed;
    static int continuesUsed;
    static bool isLevelEnded;   // đã thắng / thua (bấm chơi lại lúc này không tính là bỏ dở)

    #endregion


    #region LEVEL EVENTS

    /// <summary>
    /// GameManager gọi mỗi lần load level (vào game, qua level, chơi lại).
    /// </summary>
    public static void LevelStart(int levelNumber)
    {
        level = levelNumber;

        // Số lần thử level này (cộng dồn qua các lần mở game)
        attempt = PlayerPrefs.GetInt(ATTEMPT_KEY_PREFIX + level, 0) + 1;
        PlayerPrefs.SetInt(ATTEMPT_KEY_PREFIX + level, attempt);
        PlayerPrefs.Save();

        startTime = Time.realtimeSinceStartup;
        powerUpsUsed = 0;
        continuesUsed = 0;
        isLevelEnded = false;

        Log("level_start",
            new Parameter("level", level),
            new Parameter("attempt", attempt));
    }

    public static void LevelWin()
    {
        if (isLevelEnded)
            return;

        isLevelEnded = true;

        Log("level_win",
            new Parameter("level", level),
            new Parameter("attempt", attempt),
            new Parameter("duration_sec", GetDuration()),
            new Parameter("power_ups_used", powerUpsUsed),
            new Parameter("continues_used", continuesUsed));
    }

    /// <summary>
    /// collectedCats / totalCats: tiến trình lúc thua (%) để biết người chơi kẹt ở đoạn nào.
    /// </summary>
    public static void LevelLose(int collectedCats, int totalCats, string reason)
    {
        if (isLevelEnded)
            return;

        isLevelEnded = true;

        Log("level_lose",
            new Parameter("level", level),
            new Parameter("attempt", attempt),
            new Parameter("duration_sec", GetDuration()),
            new Parameter("progress", GetProgressPercent(collectedCats, totalCats)),
            new Parameter("power_ups_used", powerUpsUsed),
            new Parameter("continues_used", continuesUsed),
            new Parameter("reason", reason ?? ""));
    }

    /// <summary>
    /// Gọi trước khi load lại level (nút Retry ở panel thua, hoặc chơi lại giữa chừng).
    /// </summary>
    public static void LevelRetry()
    {
        Log("level_retry",
            new Parameter("level", level),
            new Parameter("attempt", attempt),
            new Parameter("duration_sec", GetDuration()),
            new Parameter("after_lose", isLevelEnded ? 1 : 0));
    }

    #endregion


    #region GAMEPLAY EVENTS

    /// <summary>
    /// Khay đầy được cứu bằng Panel - Full Tray. method = "coin" / "ad".
    /// </summary>
    public static void LevelContinue(string method)
    {
        continuesUsed++;

        Log("level_continue",
            new Parameter("level", level),
            new Parameter("method", method ?? ""),
            new Parameter("continue_index", continuesUsed));
    }

    public static void PowerUpUsed(PowerUpType type)
    {
        powerUpsUsed++;

        Log("power_up_use",
            new Parameter("level", level),
            new Parameter("power_up", type.ToString()));
    }

    /// <summary>
    /// Mở thêm ổ ở Panel - Buy Catbed. method = "coin" / "ad".
    /// </summary>
    public static void CatbedUnlock(string method)
    {
        Log("catbed_unlock",
            new Parameter("level", level),
            new Parameter("method", method ?? ""));
    }

    #endregion


    #region HELPER METHODS

    static long GetDuration()
    {
        return Mathf.RoundToInt(Time.realtimeSinceStartup - startTime);
    }

    static long GetProgressPercent(int collected, int total)
    {
        return total > 0 ? Mathf.RoundToInt(100f * collected / total) : 0;
    }

    static void Log(string eventName, params Parameter[] parameters)
    {
        if (FirebaseManager.Instance != null)
            FirebaseManager.Instance.LogEvent(eventName, parameters);

#if UNITY_EDITOR
        Debug.Log($"[GameAnalytics] {eventName}");
#endif
    }

    #endregion
}
