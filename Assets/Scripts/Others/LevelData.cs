using System;
using UnityEngine;

[Serializable]
public class LevelData
{
    #region VARIABLES

    // Hằng số theo luật game
    public const int CATS_PER_BED = 3;
    public const int MIN_CAT_IN_BUBBLE = 1;
    public const int MAX_CAT_IN_BUBBLE = 5;
    public const int FROZEN_BUBBLE_CAT_COUNT = 5;   // bóng đóng băng luôn chứa đủ 5 mèo
    public const int LOCK_BUBBLE_CAT_COUNT = 5;     // bóng khóa và bóng chứa chìa khóa luôn chứa đủ 5 mèo

    [Tooltip("Số thứ tự level")]
    [Min(1)] public int level = 1;

    [Header("Cat")]
    [Tooltip("Tổng số lượng mèo trong level (phải chia hết cho 3)")]
    [Min(CATS_PER_BED)] public int totalCatCount = 9;

    [Tooltip("Tổng số lượng loại mèo trong level")]
    [Min(1)] public int catTypeCount = 3;

    [Header("Bubble")]
    [Tooltip("Số mèo tối thiểu trong 1 bóng")]
    [Range(MIN_CAT_IN_BUBBLE, MAX_CAT_IN_BUBBLE)] public int minCatInBubble = 1;

    [Tooltip("Số mèo tối đa trong 1 bóng")]
    [Range(MIN_CAT_IN_BUBBLE, MAX_CAT_IN_BUBBLE)] public int maxCatInBubble = 5;

    [Header("━━━━━━━━  OBSTACLES  ━━━━━━━━")]

    [Header("1. Frozen Bubble")]
    [Tooltip("Số lượng bóng bị đóng băng (mỗi bóng luôn 5 mèo), vị trí ngẫu nhiên. Bỏ qua nếu đã điền frozenBubbleOrders")]
    [Min(0)] public int frozenBubbleCount;

    [Tooltip("Tự đặt thứ tự sinh của bóng đóng băng (bắt đầu từ 1, VD: 3, 10 = bóng thứ 3 và thứ 10). Để trống thì dùng frozenBubbleCount + vị trí ngẫu nhiên")]
    public int[] frozenBubbleOrders;

    [Header("2. Locked Bubble")]
    [Tooltip("Số cặp bóng khóa + bóng chứa chìa khóa (mỗi bóng luôn 5 mèo), vị trí ngẫu nhiên, chìa luôn sinh trước khóa. Bỏ qua nếu đã điền lockedBubbleOrders")]
    [Min(0)] public int lockedBubbleCount;

    [Tooltip("Tự đặt thứ tự sinh của từng cặp (bắt đầu từ 1): keyOrder = bóng chìa khóa, lockOrder = bóng bị khóa. Để trống thì dùng lockedBubbleCount + vị trí ngẫu nhiên")]
    public LockedBubblePair[] lockedBubbleOrders;

    [Header("3. Mystery Bubble")]
    [Tooltip("Số bóng bí ẩn (lớp phủ che mèo, chạm đáy hộp mới lộ), chọn ngẫu nhiên trong các bóng thường. Bỏ qua nếu đã điền mysteryBubbleOrders")]
    [Min(0)] public int mysteryBubbleCount;

    [Tooltip("Tự đặt thứ tự sinh của bóng bí ẩn (bắt đầu từ 1). Phải trùng với bóng thường, không trùng bóng băng / khóa / chìa. Để trống thì dùng mysteryBubbleCount + vị trí ngẫu nhiên")]
    public int[] mysteryBubbleOrders;

    [Header("4. Shuffling Bubble")]
    [Tooltip("Số bóng xáo trộn (mèo tự đổi chỗ sau mỗi lượt bấm), chọn ngẫu nhiên trong các bóng thường có từ 2 mèo. Bỏ qua nếu đã điền shufflingBubbleOrders")]
    [Min(0)] public int shufflingBubbleCount;

    [Tooltip("Tự đặt thứ tự sinh của bóng xáo trộn (bắt đầu từ 1). Phải là bóng thường có từ 2 mèo, không trùng bóng băng / khóa / chìa / bí ẩn. Để trống thì dùng shufflingBubbleCount + vị trí ngẫu nhiên")]
    public int[] shufflingBubbleOrders;

    [Header("5. Wooden Box")]
    [Tooltip("Số thùng gỗ (vật cản chiếm chỗ giữa các bóng), xuất hiện ngẫu nhiên. Bỏ qua nếu đã điền woodenBoxOrders")]
    [Min(0)] public int woodenBoxCount;

    [Tooltip("Tự đặt lúc xuất hiện của từng thùng gỗ: thùng hiện ngay sau bóng thứ N (0 = hiện ngay đầu level). Để trống thì dùng woodenBoxCount + thời điểm ngẫu nhiên")]
    public int[] woodenBoxOrders;

    [Header("6. Shadow Cat")]
    [Tooltip("Số con mèo bóng đen (chỉ thấy hình bóng, bay đi mới lộ loại), chọn ngẫu nhiên trong cả level (trừ bóng bí ẩn). Bỏ qua nếu đã điền shadowCatOrders")]
    [Min(0)] public int shadowCatCount;

    [Tooltip("Tự đặt bóng chứa mèo bóng đen: bubbleOrder = bóng thứ mấy (bắt đầu từ 1), catCount = mấy con trong bóng đó là bóng đen. Để trống thì dùng shadowCatCount + ngẫu nhiên")]
    public ShadowCatOrder[] shadowCatOrders;

    [Header("7. Twin Cats")]
    [Tooltip("Số bóng có 1 cặp mèo sinh đôi (2 con nối dây, bấm 1 con thì con kia bay theo), chọn ngẫu nhiên trong bóng có từ 2 mèo. Bỏ qua nếu đã điền twinCatBubbleOrders")]
    [Min(0)] public int twinCatCount;

    [Tooltip("Tự đặt bóng thứ mấy có cặp mèo sinh đôi (bắt đầu từ 1, bóng phải có từ 2 mèo, không phải bóng bí ẩn). Để trống thì dùng twinCatCount + ngẫu nhiên")]
    public int[] twinCatBubbleOrders;

    [Header("8. Bomb Bubble")]
    [Tooltip("Số bóng bom (đếm ngược theo lượt bấm, về 0 thì mèo trong bóng bị đẩy hết vào khay), chọn ngẫu nhiên trong các bóng thường. Bỏ qua nếu đã điền bombBubbleOrders")]
    [Min(0)] public int bombBubbleCount;

    [Tooltip("Tự đặt thứ tự sinh của bóng bom (bắt đầu từ 1). Phải là bóng thường, không trùng bóng băng / khóa / chìa / bí ẩn / xáo trộn. Để trống thì dùng bombBubbleCount + ngẫu nhiên")]
    public int[] bombBubbleOrders;

    [Tooltip("Số lượt bấm đếm ngược của bom (tính từ lúc bóng bom xuất hiện trên màn hình)")]
    [Min(1)] public int bombCountdown = 10;

    [Header("9. Shadow Cat Bed")]
    [Tooltip("Số ổ bóng đen (icon mèo của ổ là bóng đen, có mèo đúng loại bay vào mới lộ), chọn ngẫu nhiên trong các ổ đang mở. Bỏ qua nếu đã điền shadowCatBedOrders")]
    [Min(0)] public int shadowCatBedCount;

    [Tooltip("Tự chọn ổ bóng đen theo thứ tự ổ từ trái sang phải (bắt đầu từ 1, VD: 2 = ổ thứ 2). Ổ đang khóa thì khi mở ra trong level sẽ là ổ bóng đen. Để trống thì dùng shadowCatBedCount + ngẫu nhiên")]
    public int[] shadowCatBedOrders;

    #endregion


    #region PROPERTIES

    // Có điền thứ tự sinh thì số bóng đóng băng = số phần tử, không thì dùng frozenBubbleCount
    public bool HasCustomFrozenOrders => frozenBubbleOrders != null && frozenBubbleOrders.Length > 0;
    public int FrozenBubbleTotal => HasCustomFrozenOrders ? frozenBubbleOrders.Length : frozenBubbleCount;

    // Có điền thứ tự sinh thì số cặp khóa - chìa = số phần tử, không thì dùng lockedBubbleCount
    public bool HasCustomLockedOrders => lockedBubbleOrders != null && lockedBubbleOrders.Length > 0;
    public int LockedPairTotal => HasCustomLockedOrders ? lockedBubbleOrders.Length : lockedBubbleCount;

    // Có điền thứ tự sinh thì số bóng bí ẩn = số phần tử, không thì dùng mysteryBubbleCount
    public bool HasCustomMysteryOrders => mysteryBubbleOrders != null && mysteryBubbleOrders.Length > 0;
    public int MysteryBubbleTotal => HasCustomMysteryOrders ? mysteryBubbleOrders.Length : mysteryBubbleCount;

    // Có điền thứ tự sinh thì số bóng xáo trộn = số phần tử, không thì dùng shufflingBubbleCount
    public bool HasCustomShufflingOrders => shufflingBubbleOrders != null && shufflingBubbleOrders.Length > 0;
    public int ShufflingBubbleTotal => HasCustomShufflingOrders ? shufflingBubbleOrders.Length : shufflingBubbleCount;

    // Có điền thứ tự sinh thì số bóng bom = số phần tử, không thì dùng bombBubbleCount
    public bool HasCustomBombOrders => bombBubbleOrders != null && bombBubbleOrders.Length > 0;
    public int BombBubbleTotal => HasCustomBombOrders ? bombBubbleOrders.Length : bombBubbleCount;

    // Có điền thời điểm xuất hiện thì số thùng gỗ = số phần tử, không thì dùng woodenBoxCount
    public bool HasCustomWoodenBoxOrders => woodenBoxOrders != null && woodenBoxOrders.Length > 0;
    public int WoodenBoxTotal => HasCustomWoodenBoxOrders ? woodenBoxOrders.Length : woodenBoxCount;

    public bool HasCustomShadowCatOrders => shadowCatOrders != null && shadowCatOrders.Length > 0;
    public bool HasCustomTwinCatOrders => twinCatBubbleOrders != null && twinCatBubbleOrders.Length > 0;
    public bool HasCustomShadowCatBedOrders => shadowCatBedOrders != null && shadowCatBedOrders.Length > 0;

    // Mỗi bóng khóa có 1 bóng chìa khóa tương ứng
    public int KeyCount => LockedPairTotal;

    // Số mèo lấy trước cho các bóng đặc biệt (đóng băng, khóa, chìa khóa)
    public int SpecialCatCount => FrozenBubbleTotal * FROZEN_BUBBLE_CAT_COUNT + LockedPairTotal * 2 * LOCK_BUBBLE_CAT_COUNT;

    // Số bóng ít nhất / nhiều nhất có thể tạo ra từ tổng số mèo
    public int MinBubbleCount => Mathf.CeilToInt((float)totalCatCount / maxCatInBubble);
    public int MaxBubbleCount => totalCatCount / minCatInBubble;

    #endregion


    #region VALIDATE METHODS

    /// <summary>
    /// Kiểm tra dữ liệu level có hợp lệ với luật game không.
    /// </summary>
    public bool IsValid(out string error)
    {
        // Phần tử mới thêm vào mảng trong Inspector có thể bị toàn số 0
        if (totalCatCount <= 0 || catTypeCount <= 0)
        {
            error = $"Level {level}: tổng số mèo ({totalCatCount}) và số loại mèo ({catTypeCount}) phải lớn hơn 0";
            return false;
        }

        if (minCatInBubble < MIN_CAT_IN_BUBBLE || maxCatInBubble > MAX_CAT_IN_BUBBLE)
        {
            error = $"Level {level}: số mèo trong bóng phải trong khoảng {MIN_CAT_IN_BUBBLE}-{MAX_CAT_IN_BUBBLE} (đang là {minCatInBubble}-{maxCatInBubble})";
            return false;
        }

        if (totalCatCount % CATS_PER_BED != 0)
        {
            error = $"Level {level}: tổng số mèo ({totalCatCount}) phải chia hết cho {CATS_PER_BED}";
            return false;
        }

        if (catTypeCount * CATS_PER_BED > totalCatCount)
        {
            error = $"Level {level}: {catTypeCount} loại mèo cần ít nhất {catTypeCount * CATS_PER_BED} con, đang có {totalCatCount}";
            return false;
        }

        if (minCatInBubble > maxCatInBubble)
        {
            error = $"Level {level}: min mèo trong bóng ({minCatInBubble}) lớn hơn max ({maxCatInBubble})";
            return false;
        }

        // Thứ tự sinh tự đặt (băng + khóa + chìa) phải từ 1 trở lên và không được trùng nhau
        System.Collections.Generic.HashSet<int> usedOrders = new System.Collections.Generic.HashSet<int>();

        if (HasCustomFrozenOrders)
        {
            foreach (int order in frozenBubbleOrders)
            {
                if (!CheckOrder(order, "bóng đóng băng", usedOrders, out error))
                    return false;
            }
        }

        if (HasCustomLockedOrders)
        {
            for (int i = 0; i < lockedBubbleOrders.Length; i++)
            {
                LockedBubblePair pair = lockedBubbleOrders[i];

                if (pair == null)
                {
                    error = $"Level {level}: lockedBubbleOrders phần tử {i} đang trống";
                    return false;
                }

                if (!CheckOrder(pair.keyOrder, $"bóng chìa khóa (cặp {i})", usedOrders, out error) ||
                    !CheckOrder(pair.lockOrder, $"bóng khóa (cặp {i})", usedOrders, out error))
                    return false;
            }
        }

        // Bóng bí ẩn là lớp phủ trên bóng thường, không được trùng thứ tự với bóng băng / khóa / chìa
        if (HasCustomMysteryOrders)
        {
            foreach (int order in mysteryBubbleOrders)
            {
                if (!CheckOrder(order, "bóng bí ẩn", usedOrders, out error))
                    return false;
            }
        }

        if (HasCustomShufflingOrders)
        {
            foreach (int order in shufflingBubbleOrders)
            {
                if (!CheckOrder(order, "bóng xáo trộn", usedOrders, out error))
                    return false;
            }
        }

        if (HasCustomBombOrders)
        {
            foreach (int order in bombBubbleOrders)
            {
                if (!CheckOrder(order, "bóng bom", usedOrders, out error))
                    return false;
            }
        }

        if (HasCustomShadowCatOrders)
        {
            for (int i = 0; i < shadowCatOrders.Length; i++)
            {
                ShadowCatOrder order = shadowCatOrders[i];

                if (order == null || order.bubbleOrder < 1 || order.catCount < 1)
                {
                    error = $"Level {level}: shadowCatOrders phần tử {i} phải có bubbleOrder và catCount từ 1 trở lên";
                    return false;
                }
            }
        }
        else if (shadowCatCount > totalCatCount)
        {
            error = $"Level {level}: số mèo bóng đen ({shadowCatCount}) nhiều hơn tổng số mèo ({totalCatCount})";
            return false;
        }

        if (HasCustomTwinCatOrders)
        {
            foreach (int order in twinCatBubbleOrders)
            {
                if (order < 1)
                {
                    error = $"Level {level}: thứ tự bóng có mèo sinh đôi phải từ 1 trở lên (đang có {order})";
                    return false;
                }
            }
        }

        if (HasCustomShadowCatBedOrders)
        {
            foreach (int order in shadowCatBedOrders)
            {
                if (order < 1)
                {
                    error = $"Level {level}: thứ tự ổ bóng đen phải từ 1 trở lên (đang có {order})";
                    return false;
                }
            }
        }

        // Thùng gỗ không phải bóng nên thứ tự riêng, chỉ cần >= 0 (0 = hiện ngay đầu level)
        if (HasCustomWoodenBoxOrders)
        {
            foreach (int order in woodenBoxOrders)
            {
                if (order < 0)
                {
                    error = $"Level {level}: thời điểm xuất hiện thùng gỗ phải từ 0 trở lên (đang có {order})";
                    return false;
                }
            }
        }

        // Bóng đặc biệt (đóng băng / khóa / chìa khóa) lấy trước 5 mèo / bóng, phần còn lại vẫn phải chia được theo min-max
        int restCatCount = totalCatCount - SpecialCatCount;
        if (restCatCount < 0)
        {
            error = $"Level {level}: {FrozenBubbleTotal} bóng đóng băng + {LockedPairTotal} cặp bóng khóa / chìa khóa cần {SpecialCatCount} mèo, level chỉ có {totalCatCount}";
            return false;
        }

        if (restCatCount > 0 && Mathf.CeilToInt((float)restCatCount / maxCatInBubble) * minCatInBubble > restCatCount)
        {
            error = $"Level {level}: sau khi lấy mèo cho bóng đặc biệt còn {restCatCount} mèo, không chia được thành bóng {minCatInBubble}-{maxCatInBubble} mèo";
            return false;
        }

        error = null;
        return true;
    }

    bool CheckOrder(int order, string bubbleName, System.Collections.Generic.HashSet<int> usedOrders, out string error)
    {
        if (order < 1)
        {
            error = $"Level {level}: thứ tự sinh {bubbleName} phải từ 1 trở lên (đang có {order})";
            return false;
        }

        if (!usedOrders.Add(order))
        {
            error = $"Level {level}: thứ tự sinh {order} bị trùng ({bubbleName})";
            return false;
        }

        error = null;
        return true;
    }

    #endregion
}


/// <summary>
/// Thứ tự sinh của 1 cặp bóng chìa khóa + bóng bị khóa (bắt đầu từ 1).
/// </summary>
[Serializable]
public class LockedBubblePair
{
    [Tooltip("Thứ tự sinh của bóng chứa chìa khóa")]
    [Min(1)] public int keyOrder = 1;

    [Tooltip("Thứ tự sinh của bóng bị khóa")]
    [Min(1)] public int lockOrder = 2;
}


/// <summary>
/// Mèo bóng đen nằm ở bóng thứ bubbleOrder (bắt đầu từ 1), catCount con trong bóng đó là bóng đen (chọn ngẫu nhiên trong bóng).
/// </summary>
[Serializable]
public class ShadowCatOrder
{
    [Tooltip("Bóng thứ mấy theo thứ tự sinh (bắt đầu từ 1)")]
    [Min(1)] public int bubbleOrder = 1;

    [Tooltip("Mấy con trong bóng đó là bóng đen (lớn hơn số mèo trong bóng thì cả bóng là bóng đen)")]
    [Min(1)] public int catCount = 1;
}