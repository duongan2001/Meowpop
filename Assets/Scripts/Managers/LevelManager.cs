using System.Collections.Generic;
using UnityEngine;

public class LevelManager : MonoBehaviour
{
    #region VARIABLES

    public static LevelManager Instance;

    const string CURRENT_LEVEL_KEY = "CurrentLevel";

    public LevelData[] levelDatas;

    LevelData currentLevel;
    int currentLevelNumber;

    // Kết quả random của level hiện tại
    List<int> levelCatIDs = new List<int>();           // các loại mèo xuất hiện trong level
    int[] catCountEachType;                              // số mèo của từng loại (cùng index với levelCatIDs)
    List<int> allCats = new List<int>();               // toàn bộ mèo của level (đã trộn)
    List<int[]> bubbleCatIDs = new List<int[]>();      // mèo trong từng bóng
    readonly HashSet<int> frozenBubbleIndexes = new HashSet<int>();   // index các bóng bị đóng băng
    readonly Dictionary<int, int> lockedBubblePairs = new Dictionary<int, int>();  // index bóng khóa -> id cặp
    readonly Dictionary<int, int> keyBubblePairs = new Dictionary<int, int>();     // index bóng chìa khóa -> id cặp
    readonly HashSet<int> mysteryBubbleIndexes = new HashSet<int>();  // index các bóng bí ẩn (là bóng thường có lớp phủ)
    readonly HashSet<int> shufflingBubbleIndexes = new HashSet<int>();    // index các bóng xáo trộn
    readonly HashSet<int> bombBubbleIndexes = new HashSet<int>();         // index các bóng bom
    readonly List<int> woodenBoxShowAfter = new List<int>();             // mỗi thùng gỗ hiện ngay sau bóng thứ N
    readonly List<bool[]> shadowCatFlags = new List<bool[]>();          // [bóng][mèo] = true nếu là mèo bóng đen
    readonly Dictionary<int, Vector2Int> twinCatPairs = new Dictionary<int, Vector2Int>();  // index bóng -> 2 index mèo sinh đôi

    #endregion


    #region PROPERTIES

    public LevelData CurrentLevel => currentLevel;
    public IReadOnlyList<int> LevelCatIDs => levelCatIDs;
    public IReadOnlyList<int> CatCountEachType => catCountEachType;
    public IReadOnlyList<int[]> BubbleCatIDs => bubbleCatIDs;

    public bool IsBubbleFrozen(int bubbleIndex) => frozenBubbleIndexes.Contains(bubbleIndex);
    public bool IsBubbleMystery(int bubbleIndex) => mysteryBubbleIndexes.Contains(bubbleIndex);
    public bool IsBubbleShuffling(int bubbleIndex) => shufflingBubbleIndexes.Contains(bubbleIndex);

    // Số lượt đếm ngược của bóng bom, 0 nếu không phải bóng bom
    public int GetBombCountdown(int bubbleIndex) => bombBubbleIndexes.Contains(bubbleIndex) ? currentLevel.bombCountdown : 0;

    /// <summary>
    /// Cờ mèo bóng đen của bóng thứ bubbleIndex (cùng thứ tự với mèo trong bóng), null nếu không có.
    /// </summary>
    public bool[] GetShadowCatFlags(int bubbleIndex)
    {
        return bubbleIndex >= 0 && bubbleIndex < shadowCatFlags.Count ? shadowCatFlags[bubbleIndex] : null;
    }

    /// <summary>
    /// 2 con mèo sinh đôi (index trong bóng) của bóng thứ bubbleIndex, không có thì trả về -1, -1.
    /// </summary>
    public void GetTwinCatIndexes(int bubbleIndex, out int catA, out int catB)
    {
        if (twinCatPairs.TryGetValue(bubbleIndex, out Vector2Int pair))
        {
            catA = pair.x;
            catB = pair.y;
            return;
        }

        catA = catB = -1;
    }

    // Mỗi phần tử là 1 thùng gỗ: hiện ngay sau khi bóng thứ N xuất hiện (0 = đầu level)
    public IReadOnlyList<int> WoodenBoxShowAfter => woodenBoxShowAfter;

    /// <summary>
    /// Bóng là bóng khóa / bóng chìa khóa / bóng thường. pairId: id cặp khóa - chìa (bóng thường = -1).
    /// </summary>
    public BubbleLockType GetBubbleLockType(int bubbleIndex, out int pairId)
    {
        if (lockedBubblePairs.TryGetValue(bubbleIndex, out pairId))
            return BubbleLockType.Locked;

        if (keyBubblePairs.TryGetValue(bubbleIndex, out pairId))
            return BubbleLockType.Key;

        pairId = -1;
        return BubbleLockType.None;
    }

    #endregion


    #region UNITY METHODS

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        currentLevelNumber = PlayerPrefs.GetInt(CURRENT_LEVEL_KEY, 1);
    }

    #endregion


    #region LEVEL METHODS

    public int GetCurrentLevel()
    {
        return currentLevelNumber;
    }

    /// <summary>
    /// Đặt level hiện tại. saveProgress = false: chỉ đổi level đang chơi, không ghi đè tiến trình đã lưu
    /// (dùng khi chơi lại level đã thắng).
    /// </summary>
    public void SetCurrentLevel(int level, bool saveProgress = true)
    {
        currentLevelNumber = Mathf.Max(1, level);

        if (!saveProgress)
            return;

        PlayerPrefs.SetInt(CURRENT_LEVEL_KEY, currentLevelNumber);
        PlayerPrefs.Save();
    }

    public void LoadLevelData()
    {
        if (levelDatas == null || levelDatas.Length == 0)
        {
            Debug.LogError("[LevelManager] Chưa có dữ liệu level");
            return;
        }

        // Vượt quá số level đã thiết kế thì dùng lại level cuối
        int index = Mathf.Clamp(currentLevelNumber - 1, 0, levelDatas.Length - 1);
        LevelData levelData = levelDatas[index];

        // Dữ liệu sai thì dừng luôn, không random tiếp (tránh vòng lặp vô hạn / lỗi index)
        if (!levelData.IsValid(out string error))
        {
            Debug.LogError($"[LevelManager] {error}");
            currentLevel = null;
            return;
        }

        if (GameManager.Instance.catSprites == null || GameManager.Instance.catSprites.Length == 0)
        {
            Debug.LogError("[LevelManager] GameManager chưa gán catSprites");
            currentLevel = null;
            return;
        }

        currentLevel = levelData;

        RandomCatIDs();
        RandomCatNumberEachType();
        BuildAndShuffleAllCats();
        SplitCatsIntoBubbles();
    }

    #endregion


    #region RANDOM METHODS

    /// <summary>
    /// Chọn ngẫu nhiên catTypeCount loại mèo khác nhau từ toàn bộ loại mèo trong game.
    /// </summary>
    void RandomCatIDs()
    {
        int totalCatType = GameManager.Instance.catSprites.Length;
        int typeCount = Mathf.Min(currentLevel.catTypeCount, totalCatType);

        if (typeCount < currentLevel.catTypeCount)
            Debug.LogWarning($"[LevelManager] Level cần {currentLevel.catTypeCount} loại mèo nhưng game chỉ có {totalCatType}");

        List<int> allIDs = new List<int>(totalCatType);
        for (int i = 0; i < totalCatType; i++)
            allIDs.Add(i);

        Shuffle(allIDs);

        levelCatIDs.Clear();
        levelCatIDs.AddRange(allIDs.GetRange(0, typeCount));
    }

    /// <summary>
    /// Chia random tổng số mèo cho từng loại. Mỗi loại là bội số của 3 và có ít nhất 3 con.
    /// </summary>
    void RandomCatNumberEachType()
    {
        int typeCount = levelCatIDs.Count;
        int groupCount = currentLevel.totalCatCount / LevelData.CATS_PER_BED; // số nhóm 3 con

        catCountEachType = new int[typeCount];

        // Mỗi loại nhận trước 1 nhóm
        for (int i = 0; i < typeCount; i++)
            catCountEachType[i] = LevelData.CATS_PER_BED;

        // Các nhóm còn lại chia ngẫu nhiên
        for (int g = typeCount; g < groupCount; g++)
            catCountEachType[Random.Range(0, typeCount)] += LevelData.CATS_PER_BED;
    }

    /// <summary>
    /// Tạo danh sách toàn bộ mèo của level theo số lượng từng loại rồi trộn lên.
    /// </summary>
    void BuildAndShuffleAllCats()
    {
        allCats.Clear();

        for (int i = 0; i < levelCatIDs.Count; i++)
        {
            for (int j = 0; j < catCountEachType[i]; j++)
                allCats.Add(levelCatIDs[i]);
        }

        Shuffle(allCats);
    }

    /// <summary>
    /// Chia mèo vào các bóng, mỗi bóng có từ minCatInBubble đến maxCatInBubble con.
    /// Bóng đặc biệt (đóng băng, khóa, chìa khóa - luôn 5 mèo) được lấy trước rồi chèn vào thứ tự sinh.
    /// </summary>
    void SplitCatsIntoBubbles()
    {
        bubbleCatIDs.Clear();
        frozenBubbleIndexes.Clear();
        lockedBubblePairs.Clear();
        keyBubblePairs.Clear();
        mysteryBubbleIndexes.Clear();
        shufflingBubbleIndexes.Clear();
        bombBubbleIndexes.Clear();

        // 1. Lấy trước mèo cho các bóng đặc biệt
        int startIndex = 0;
        List<int[]> frozenBubbles = TakeSpecialBubbles(currentLevel.FrozenBubbleTotal, LevelData.FROZEN_BUBBLE_CAT_COUNT, ref startIndex);
        List<int[]> lockedBubbles = TakeSpecialBubbles(currentLevel.LockedPairTotal, LevelData.LOCK_BUBBLE_CAT_COUNT, ref startIndex);
        List<int[]> keyBubbles = TakeSpecialBubbles(currentLevel.LockedPairTotal, LevelData.LOCK_BUBBLE_CAT_COUNT, ref startIndex);

        // 2. Chia phần còn lại thành bóng thường
        // Min phải >= 1, nếu không size = 0 sẽ lặp vô hạn
        int min = Mathf.Max(1, currentLevel.minCatInBubble);
        int max = Mathf.Max(min, currentLevel.maxCatInBubble);
        int remaining = allCats.Count - startIndex;
        List<int> validSizes = new List<int>(max);

        while (remaining > 0)
        {
            // Chỉ chọn kích thước bóng mà phần mèo còn lại vẫn chia tiếp được
            validSizes.Clear();
            for (int s = min; s <= Mathf.Min(max, remaining); s++)
            {
                if (CanSplit(remaining - s, min, max))
                    validSizes.Add(s);
            }

            // Dữ liệu không thể chia đúng min-max thì dồn hết phần còn lại vào 1 bóng
            int size = validSizes.Count > 0
                ? validSizes[Random.Range(0, validSizes.Count)]
                : remaining;

            bubbleCatIDs.Add(allCats.GetRange(startIndex, size).ToArray());

            startIndex += size;
            remaining -= size;
        }

        // 3. Bóng đặc biệt KHÔNG tự đặt thứ tự: chèn ngẫu nhiên trước
        if (!currentLevel.HasCustomLockedOrders)
        {
            // Chìa khóa luôn đứng trước bóng khóa của nó
            for (int i = 0; i < lockedBubbles.Count; i++)
            {
                int lockIndex = Random.Range(Mathf.Min(1, bubbleCatIDs.Count), bubbleCatIDs.Count + 1);
                bubbleCatIDs.Insert(lockIndex, lockedBubbles[i]);

                // Chèn chìa vào trước bóng khóa (bóng khóa bị đẩy lùi 1 vị trí)
                bubbleCatIDs.Insert(Random.Range(0, lockIndex + 1), keyBubbles[i]);
            }
        }

        if (!currentLevel.HasCustomFrozenOrders)
        {
            foreach (int[] frozenBubble in frozenBubbles)
                bubbleCatIDs.Insert(Random.Range(0, bubbleCatIDs.Count + 1), frozenBubble);
        }

        // 4. Bóng đặc biệt CÓ tự đặt thứ tự (băng / khóa / chìa): gom lại rồi chèn đúng thứ tự sinh
        InsertCustomOrderBubbles(frozenBubbles, lockedBubbles, keyBubbles);

        // 5. Ghi lại index của từng loại bóng đặc biệt (so sánh theo tham chiếu mảng)
        for (int i = 0; i < bubbleCatIDs.Count; i++)
        {
            int[] bubble = bubbleCatIDs[i];

            if (frozenBubbles.Contains(bubble))
            {
                frozenBubbleIndexes.Add(i);
                continue;
            }

            int pairId = lockedBubbles.IndexOf(bubble);
            if (pairId >= 0)
            {
                lockedBubblePairs[i] = pairId;
                continue;
            }

            pairId = keyBubbles.IndexOf(bubble);
            if (pairId >= 0)
                keyBubblePairs[i] = pairId;
        }

        // 6. Chọn bóng có lớp phủ trong các bóng thường (bí ẩn trước, xáo trộn sau, không trùng nhau)
        ChooseOverlayBubbles(currentLevel.MysteryBubbleTotal, currentLevel.mysteryBubbleOrders,
            currentLevel.HasCustomMysteryOrders, mysteryBubbleIndexes, "bí ẩn", 1);

        // Bóng xáo trộn đặt trúng bóng chỉ có 1 mèo thì dời sang bóng thường đầu tiên phía sau có từ 2 mèo
        ChooseOverlayBubbles(currentLevel.ShufflingBubbleTotal, currentLevel.shufflingBubbleOrders,
            currentLevel.HasCustomShufflingOrders, shufflingBubbleIndexes, "xáo trộn", 2, true);

        ChooseOverlayBubbles(currentLevel.BombBubbleTotal, currentLevel.bombBubbleOrders,
            currentLevel.HasCustomBombOrders, bombBubbleIndexes, "bom", 1);

        // 7. Thời điểm xuất hiện của thùng gỗ
        ChooseWoodenBoxes();

        // 8. Mèo bóng đen
        ChooseShadowCats();

        // 9. Cặp mèo sinh đôi
        ChooseTwinCats();
    }

    /// <summary>
    /// Mỗi bóng được chọn có 1 cặp mèo sinh đôi (2 con ngẫu nhiên trong bóng).
    /// Bóng phải có từ 2 mèo và không phải bóng bí ẩn. Theo twinCatBubbleOrders nếu có, không thì ngẫu nhiên.
    /// </summary>
    void ChooseTwinCats()
    {
        twinCatPairs.Clear();

        List<int> bubbleIndexes = new List<int>();

        if (currentLevel.HasCustomTwinCatOrders)
        {
            // Các bóng đã đặt sẵn cho mèo sinh đôi (để khi dời không dời trúng bóng có rope khác)
            HashSet<int> reservedIndexes = new HashSet<int>();
            foreach (int order in currentLevel.twinCatBubbleOrders)
                reservedIndexes.Add(order - 1);

            List<int> orders = new List<int>(currentLevel.twinCatBubbleOrders);
            orders.Sort();

            foreach (int order in orders)
            {
                int index = order - 1;

                // Bóng không đủ 2 mèo (hoặc bóng bí ẩn) thì dời sang bóng sau nó,
                // bóng sau cũng có rope (đã chọn / đã đặt sẵn) thì tìm tiếp bóng sau nữa
                if (!CanHaveTwinCats(index) || bubbleIndexes.Contains(index))
                {
                    int nextIndex = FindNextTwinBubble(index, reservedIndexes, bubbleIndexes);

                    if (nextIndex < 0)
                    {
                        Debug.LogWarning($"[LevelManager] Level {currentLevel.level}: từ bóng thứ {order} trở về sau không còn bóng nào có từ 2 mèo, bỏ qua cặp mèo sinh đôi này");
                        continue;
                    }

                    index = nextIndex;
                }

                bubbleIndexes.Add(index);
            }
        }
        else if (currentLevel.twinCatCount > 0)
        {
            List<int> candidates = new List<int>();
            for (int i = 0; i < bubbleCatIDs.Count; i++)
            {
                if (CanHaveTwinCats(i))
                    candidates.Add(i);
            }

            if (candidates.Count < currentLevel.twinCatCount)
                Debug.LogWarning($"[LevelManager] Level {currentLevel.level}: cần {currentLevel.twinCatCount} bóng có mèo sinh đôi nhưng chỉ có {candidates.Count} bóng phù hợp");

            Shuffle(candidates);

            for (int i = 0; i < currentLevel.twinCatCount && i < candidates.Count; i++)
                bubbleIndexes.Add(candidates[i]);
        }

        foreach (int bubbleIndex in bubbleIndexes)
        {
            // Chọn ngẫu nhiên 2 con khác nhau trong bóng
            int catCount = bubbleCatIDs[bubbleIndex].Length;
            int catA = Random.Range(0, catCount);
            int catB = (catA + Random.Range(1, catCount)) % catCount;

            twinCatPairs[bubbleIndex] = new Vector2Int(catA, catB);
        }
    }

    /// <summary>
    /// Bóng đầu tiên sau index có thể có mèo sinh đôi, bỏ qua bóng đã có / đã đặt rope. Không có thì -1.
    /// </summary>
    int FindNextTwinBubble(int index, HashSet<int> reservedIndexes, List<int> chosenIndexes)
    {
        for (int i = Mathf.Max(0, index + 1); i < bubbleCatIDs.Count; i++)
        {
            if (reservedIndexes.Contains(i) || chosenIndexes.Contains(i))
                continue;

            if (CanHaveTwinCats(i))
                return i;
        }

        return -1;
    }

    bool CanHaveTwinCats(int bubbleIndex)
    {
        return bubbleIndex >= 0 && bubbleIndex < bubbleCatIDs.Count
            && bubbleCatIDs[bubbleIndex].Length >= 2
            && !mysteryBubbleIndexes.Contains(bubbleIndex);
    }

    /// <summary>
    /// Chọn ngẫu nhiên shadowCatCount con mèo làm bóng đen, trong mọi bóng trừ bóng bí ẩn (đã bị che sẵn).
    /// </summary>
    void ChooseShadowCats()
    {
        shadowCatFlags.Clear();

        List<Vector2Int> candidates = new List<Vector2Int>();   // (index bóng, index mèo trong bóng)

        for (int b = 0; b < bubbleCatIDs.Count; b++)
        {
            shadowCatFlags.Add(null);

            if (mysteryBubbleIndexes.Contains(b))
                continue;

            for (int c = 0; c < bubbleCatIDs[b].Length; c++)
                candidates.Add(new Vector2Int(b, c));
        }

        if (currentLevel.HasCustomShadowCatOrders)
        {
            ChooseShadowCatsByOrder();
            return;
        }

        int total = currentLevel.shadowCatCount;
        if (total <= 0)
            return;

        if (candidates.Count < total)
            Debug.LogWarning($"[LevelManager] Level {currentLevel.level}: cần {total} mèo bóng đen nhưng chỉ có {candidates.Count} mèo phù hợp");

        Shuffle(candidates);

        for (int i = 0; i < total && i < candidates.Count; i++)
        {
            Vector2Int cat = candidates[i];

            if (shadowCatFlags[cat.x] == null)
                shadowCatFlags[cat.x] = new bool[bubbleCatIDs[cat.x].Length];

            shadowCatFlags[cat.x][cat.y] = true;
        }
    }

    /// <summary>
    /// Mèo bóng đen theo shadowCatOrders: ở bóng thứ bubbleOrder, chọn ngẫu nhiên catCount con trong bóng đó.
    /// Bóng bí ẩn / vượt quá số bóng thì bỏ qua và cảnh báo.
    /// </summary>
    void ChooseShadowCatsByOrder()
    {
        foreach (ShadowCatOrder order in currentLevel.shadowCatOrders)
        {
            int bubbleIndex = order.bubbleOrder - 1;

            if (bubbleIndex >= bubbleCatIDs.Count || mysteryBubbleIndexes.Contains(bubbleIndex))
            {
                Debug.LogWarning($"[LevelManager] Level {currentLevel.level}: bóng thứ {order.bubbleOrder} là bóng bí ẩn hoặc vượt quá {bubbleCatIDs.Count} bóng, bỏ qua mèo bóng đen này");
                continue;
            }

            int catCount = bubbleCatIDs[bubbleIndex].Length;

            if (shadowCatFlags[bubbleIndex] == null)
                shadowCatFlags[bubbleIndex] = new bool[catCount];

            // Chọn ngẫu nhiên các con chưa là bóng đen trong bóng
            List<int> catIndexes = new List<int>();
            for (int c = 0; c < catCount; c++)
            {
                if (!shadowCatFlags[bubbleIndex][c])
                    catIndexes.Add(c);
            }

            Shuffle(catIndexes);

            for (int i = 0; i < order.catCount && i < catIndexes.Count; i++)
                shadowCatFlags[bubbleIndex][catIndexes[i]] = true;
        }
    }

    /// <summary>
    /// Thùng gỗ hiện ngay sau bóng thứ N: theo woodenBoxOrders nếu có, không thì ngẫu nhiên trong cả level.
    /// N lớn hơn tổng số bóng thì hiện sau bóng cuối.
    /// </summary>
    void ChooseWoodenBoxes()
    {
        woodenBoxShowAfter.Clear();

        int bubbleCount = bubbleCatIDs.Count;

        if (currentLevel.HasCustomWoodenBoxOrders)
        {
            foreach (int order in currentLevel.woodenBoxOrders)
                woodenBoxShowAfter.Add(Mathf.Clamp(order, 0, bubbleCount));
        }
        else
        {
            for (int i = 0; i < currentLevel.WoodenBoxTotal; i++)
                woodenBoxShowAfter.Add(Random.Range(0, bubbleCount + 1));
        }

        woodenBoxShowAfter.Sort();
    }

    /// <summary>
    /// Chọn total bóng thường (không phải băng / khóa / chìa, chưa có lớp phủ khác, có ít nhất minCats mèo)
    /// cho vào result. Có thứ tự tự điền thì lấy đúng thứ tự đó, không thì chọn ngẫu nhiên.
    /// moveForwardIfTooFewCats: bóng tự điền là bóng thường nhưng không đủ minCats mèo
    /// thì dời sang bóng thường đầu tiên phía sau đủ mèo (bỏ qua bóng đã đặt sẵn cho lớp phủ khác).
    /// </summary>
    void ChooseOverlayBubbles(int total, int[] customOrders, bool useCustomOrders, HashSet<int> result, string bubbleName, int minCats, bool moveForwardIfTooFewCats = false)
    {
        if (total <= 0)
            return;

        if (useCustomOrders)
        {
            HashSet<int> reservedIndexes = moveForwardIfTooFewCats ? GetReservedOverlayIndexes() : null;

            List<int> orders = new List<int>(customOrders);
            orders.Sort();

            foreach (int order in orders)
            {
                int index = order - 1;

                if (index < 0 || index >= bubbleCatIDs.Count)
                {
                    Debug.LogWarning($"[LevelManager] Level {currentLevel.level}: bóng thứ tự {order} vượt quá {bubbleCatIDs.Count} bóng, bỏ qua bóng {bubbleName} này");
                    continue;
                }

                if (!IsNormalBubble(index, minCats))
                {
                    // Chỉ dời khi đúng là bóng thường mà thiếu mèo (bóng băng / khóa / chìa / lớp phủ khác thì bỏ qua như cũ)
                    int nextIndex = moveForwardIfTooFewCats && IsNormalBubble(index)
                        ? FindNextOverlayBubble(index, minCats, reservedIndexes)
                        : -1;

                    if (nextIndex < 0)
                    {
                        Debug.LogWarning($"[LevelManager] Level {currentLevel.level}: bóng thứ tự {order} không phải bóng thường có từ {minCats} mèo, bỏ qua bóng {bubbleName} này");
                        continue;
                    }

                    index = nextIndex;
                }

                result.Add(index);
            }

            return;
        }

        List<int> normalIndexes = new List<int>();
        for (int i = 0; i < bubbleCatIDs.Count; i++)
        {
            if (IsNormalBubble(i, minCats))
                normalIndexes.Add(i);
        }

        if (normalIndexes.Count < total)
            Debug.LogWarning($"[LevelManager] Level {currentLevel.level}: cần {total} bóng {bubbleName} nhưng chỉ có {normalIndexes.Count} bóng thường phù hợp");

        Shuffle(normalIndexes);

        for (int i = 0; i < total && i < normalIndexes.Count; i++)
            result.Add(normalIndexes[i]);
    }

    /// <summary>
    /// Bóng thường đầu tiên sau index có từ minCats mèo, không nằm trong reservedIndexes. Không có thì -1.
    /// </summary>
    int FindNextOverlayBubble(int index, int minCats, HashSet<int> reservedIndexes)
    {
        for (int i = index + 1; i < bubbleCatIDs.Count; i++)
        {
            if (reservedIndexes != null && reservedIndexes.Contains(i))
                continue;

            if (IsNormalBubble(i, minCats))
                return i;
        }

        return -1;
    }

    /// <summary>
    /// Các bóng đã đặt sẵn thứ tự cho lớp phủ (xáo trộn, bom) và mèo sinh đôi, để khi dời bóng không dời trúng.
    /// </summary>
    HashSet<int> GetReservedOverlayIndexes()
    {
        HashSet<int> reserved = new HashSet<int>();

        if (currentLevel.HasCustomShufflingOrders)
            foreach (int order in currentLevel.shufflingBubbleOrders)
                reserved.Add(order - 1);

        if (currentLevel.HasCustomBombOrders)
            foreach (int order in currentLevel.bombBubbleOrders)
                reserved.Add(order - 1);

        if (currentLevel.HasCustomTwinCatOrders)
            foreach (int order in currentLevel.twinCatBubbleOrders)
                reserved.Add(order - 1);

        return reserved;
    }

    // Bóng thường: không phải băng / khóa / chìa, chưa có lớp phủ, đủ số mèo tối thiểu
    bool IsNormalBubble(int index, int minCats = 1)
    {
        return !frozenBubbleIndexes.Contains(index)
            && !lockedBubblePairs.ContainsKey(index)
            && !keyBubblePairs.ContainsKey(index)
            && !mysteryBubbleIndexes.Contains(index)
            && !shufflingBubbleIndexes.Contains(index)
            && !bombBubbleIndexes.Contains(index)
            && bubbleCatIDs[index].Length >= minCats;
    }

    /// <summary>
    /// Lấy count bóng, mỗi bóng catCount mèo, từ đầu danh sách mèo đã trộn.
    /// </summary>
    List<int[]> TakeSpecialBubbles(int count, int catCount, ref int startIndex)
    {
        List<int[]> bubbles = new List<int[]>(count);

        for (int i = 0; i < count; i++)
        {
            bubbles.Add(allCats.GetRange(startIndex, catCount).ToArray());
            startIndex += catCount;
        }

        return bubbles;
    }

    /// <summary>
    /// Đặt các bóng đặc biệt có thứ tự tự điền (frozenBubbleOrders, lockedBubbleOrders) đúng thứ tự sinh (bắt đầu từ 1).
    /// Gom chung rồi chèn theo thứ tự tăng dần để vị trí của bóng chèn trước không bị lệch.
    /// Thứ tự vượt quá tổng số bóng thì đặt cuối cùng.
    /// </summary>
    void InsertCustomOrderBubbles(List<int[]> frozenBubbles, List<int[]> lockedBubbles, List<int[]> keyBubbles)
    {
        List<KeyValuePair<int, int[]>> customBubbles = new List<KeyValuePair<int, int[]>>();

        if (currentLevel.HasCustomFrozenOrders)
        {
            for (int i = 0; i < frozenBubbles.Count; i++)
                customBubbles.Add(new KeyValuePair<int, int[]>(currentLevel.frozenBubbleOrders[i], frozenBubbles[i]));
        }

        if (currentLevel.HasCustomLockedOrders)
        {
            for (int i = 0; i < lockedBubbles.Count; i++)
            {
                LockedBubblePair pair = currentLevel.lockedBubbleOrders[i];
                customBubbles.Add(new KeyValuePair<int, int[]>(pair.keyOrder, keyBubbles[i]));
                customBubbles.Add(new KeyValuePair<int, int[]>(pair.lockOrder, lockedBubbles[i]));
            }
        }

        customBubbles.Sort((a, b) => a.Key.CompareTo(b.Key));

        foreach (KeyValuePair<int, int[]> customBubble in customBubbles)
        {
            int index = customBubble.Key - 1;

            if (index > bubbleCatIDs.Count)
            {
                Debug.LogWarning($"[LevelManager] Level {currentLevel.level}: bóng đặc biệt thứ tự {customBubble.Key} vượt quá số bóng ({bubbleCatIDs.Count + 1}), đặt ở cuối");
                index = bubbleCatIDs.Count;
            }

            bubbleCatIDs.Insert(index, customBubble.Value);
        }
    }

    /// <summary>
    /// Kiểm tra số mèo có chia được thành các bóng, mỗi bóng từ min đến max con hay không.
    /// </summary>
    bool CanSplit(int catCount, int min, int max)
    {
        if (catCount == 0)
            return true;

        int leastBubbleCount = Mathf.CeilToInt((float)catCount / max);
        return leastBubbleCount * min <= catCount;
    }

    void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    #endregion
}