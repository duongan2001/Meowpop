using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Loại bóng theo cơ chế khóa: bóng thường / bóng bị khóa / bóng chứa chìa khóa.
/// </summary>
public enum BubbleLockType
{
    None,
    Locked,     // bóng bị khóa: không bấm được mèo, mở khi bóng chìa khóa cùng cặp vỡ
    Key,        // bóng chứa chìa khóa: lấy hết mèo thì chìa bay tới mở bóng khóa
}

public class CatBubble : MonoBehaviour
{
    #region VARIABLES

    // Phần tử thứ i dùng cho bóng có (i + 1) con mèo
    // VD: catContainerObjects[0] = container 1 mèo, bubbleScales[4] = scale bóng 5 mèo
    [SerializeField] GameObject[] catContainerObjects;
    [SerializeField] float[] bubbleScales;

    [SerializeField] Image catBubbleImage;
    [SerializeField] CircleCollider2D bubbleCollider;

    [Header("Appear")]
    [Tooltip("Thời gian hiệu ứng bóng phóng to khi xuất hiện, = 0 thì hiện ngay")]
    [SerializeField] float appearDuration = 0.25f;

    [Header("Pop")]
    [SerializeField] float popDuration = 0.2f;
    [Tooltip("Prefab VFX chạy khi bóng vỡ (để trống thì không chạy)")]
    [SerializeField] ParticleSystem popVfxPrefab;

    [Header("Frozen")]
    [Tooltip("Frozen Bubble Image - lớp băng phủ bóng, bóng thường thì tắt")]
    [SerializeField] Image frozenBubbleImage;
    [Tooltip("Frozen Break Count Text - số lần còn phải bấm mèo bên cạnh để phá băng")]
    [SerializeField] Text frozenBreakCountText;
    [Tooltip("Số lần bấm mèo ở bóng bên cạnh để phá băng")]
    [Min(1)][SerializeField] int frozenBreakCount = 3;
    [Tooltip("Prefab VFX băng vỡ (để trống thì không chạy)")]
    [SerializeField] ParticleSystem iceBreakVfxPrefab;
    [SerializeField] float frozenFadeDuration = 0.3f;
    [Tooltip("Lớp băng rung khi bấm vào mèo trong bóng đang đóng băng, = 0 thì tắt")]
    [SerializeField] float frozenShakeStrength = 12f;

    [Header("Lock")]
    [Tooltip("Locked Bubble Image - ổ khóa trên bóng bị khóa")]
    [SerializeField] Image lockedBubbleImage;
    [Tooltip("Key Bubble Image - chìa khóa trên bóng chứa chìa")]
    [SerializeField] Image keyBubbleImage;
    [Tooltip("Prefab VFX khi ổ khóa mở (để trống thì không chạy)")]
    [SerializeField] ParticleSystem unlockVfxPrefab;
    [Tooltip("Thời gian ổ khóa phóng to rồi biến mất khi mở")]
    [SerializeField] float unlockDuration = 0.35f;
    [Tooltip("Ổ khóa rung khi bấm vào mèo trong bóng đang khóa, = 0 thì tắt")]
    [SerializeField] float lockedShakeStrength = 12f;

    [Header("Mystery")]
    [Tooltip("Mystery Bubble Image - lớp phủ che mèo, bóng thường thì tắt")]
    [SerializeField] Image mysteryBubbleImage;
    [Tooltip("Question Mark Image - luôn đứng thẳng khi bóng xoay")]
    [SerializeField] RectTransform questionMarkImage;
    [Tooltip("Prefab VFX khi lớp phủ biến mất (để trống thì không chạy)")]
    [SerializeField] ParticleSystem mysteryRevealVfxPrefab;
    [Tooltip("Thời gian lớp phủ phồng lên rồi mờ đi khi lộ mèo")]
    [SerializeField] float mysteryRevealDuration = 0.35f;
    [Tooltip("Lớp phủ rung khi bấm vào bóng bí ẩn, = 0 thì tắt")]
    [SerializeField] float mysteryShakeStrength = 12f;
    [Tooltip("Layer của collider đáy hộp: bóng bí ẩn va chạm với layer này thì lộ mèo")]
    [SerializeField] LayerMask mysteryRevealLayers;

    [Header("Shuffling")]
    [Tooltip("Icon xáo trộn trên bóng (VD mũi tên vòng), bóng thường thì tắt. Luôn đứng thẳng, xoay 1 vòng mỗi lần xáo")]
    [SerializeField] RectTransform shufflingIcon;
    [Tooltip("Thời gian mèo trượt từ chỗ cũ sang chỗ mới khi xáo")]
    [SerializeField] float shuffleMoveDuration = 0.3f;

    [Header("Twin Cats")]
    [Tooltip("Rope - dây nối 2 mèo sinh đôi (Image, pivot giữa), bóng thường thì tắt")]
    [SerializeField] RectTransform twinRope;
    [Tooltip("Vị trí đầu dây so với tâm mỗi con mèo (theo hệ tọa độ của mèo, xoay theo mèo)")]
    [SerializeField] Vector2 ropeEndOffset = new Vector2(-20f, -50f);
    [Tooltip("Dây dài thêm so với khoảng cách 2 đầu dây (âm = ngắn lại)")]
    [SerializeField] float ropeExtraLength = 0f;
    [Tooltip("Thời gian dây đứt (thu mỏng + mờ) khi 1 con bay đi")]
    [SerializeField] float ropeBreakDuration = 0.2f;

    [Header("Bomb")]
    [Tooltip("Bomb Image - quả bom trên bóng, bóng thường thì tắt")]
    [SerializeField] RectTransform bombImage;
    [Tooltip("Bomb Explosion Count Text - số lượt bấm còn lại trước khi nổ")]
    [SerializeField] Text bombCountText;
    [Tooltip("Prefab VFX bom nổ (để trống thì không chạy)")]
    [SerializeField] ParticleSystem bombExplodeVfxPrefab;
    [Tooltip("Còn bao nhiêu lượt thì bom bắt đầu rung báo nguy hiểm")]
    [SerializeField] int bombWarningCount = 3;
    [Tooltip("Còn 1 lượt: bom phóng to / thu nhỏ liên tục, to nhất bằng scale gốc x số này")]
    [SerializeField] float bombLastPulseScale = 1.25f;
    [Tooltip("Thời gian 1 nhịp phóng to hoặc thu nhỏ khi còn 1 lượt")]
    [SerializeField] float bombLastPulseDuration = 0.3f;

    readonly Vector2 bubbleBaseSize = new Vector2(463, 463);

    Cat[] cats;
    Cat[] allCats;      // toàn bộ mèo của mọi container, kể cả mèo đang bay (đã rời khỏi bóng)
    int remainingCat;
    Vector3 originalScale;
    ParticleSystem popVfx;      // bản VFX của riêng bóng này, tạo lần đầu vỡ rồi dùng lại
    ParticleSystem iceBreakVfx;
    ParticleSystem unlockVfx;

    bool isFrozen;
    int frozenHitLeft;              // số lần còn phải bấm để phá băng
    CanvasGroup frozenCanvasGroup;  // fade cả lớp băng lẫn text số
    Vector2 frozenImagePosition;
    Vector3 frozenTextScale = Vector3.one;

    BubbleLockType lockType;
    int lockPairId = -1;
    bool isLocked;
    Vector3 lockImageScale = Vector3.one;
    Vector2 lockImagePosition;
    Color lockImageColor = Color.white;
    Vector3 keyImageScale = Vector3.one;

    bool isShuffling;

    int bombCountLeft;          // > 0: là bóng bom, còn bao nhiêu lượt thì nổ
    ParticleSystem bombExplodeVfx;
    Vector3 bombImageScale = Vector3.one;
    Vector3 bombTextScale = Vector3.one;

    Cat twinA;
    Cat twinB;
    bool isRopeConnected;
    Vector3 ropeScale = Vector3.one;

    bool isMystery;
    ParticleSystem mysteryRevealVfx;
    CanvasGroup mysteryCanvasGroup;     // fade cả lớp phủ lẫn dấu hỏi
    Vector3 mysteryImageScale = Vector3.one;
    Vector2 mysteryImagePosition;

    #endregion


    #region PROPERTIES

    public Cat[] Cats => cats;
    public Cat[] AllCats => allCats;
    public int RemainingCat => remainingCat;
    public float Radius => bubbleCollider.radius;
    public Collider2D Collider => bubbleCollider;
    public bool IsFrozen => isFrozen;

    public bool IsLocked => isLocked;
    public bool IsKey => lockType == BubbleLockType.Key;
    public bool IsMystery => isMystery;
    public bool IsShuffling => isShuffling;
    public bool HasTwinCats => isRopeConnected;
    public bool IsBomb => bombCountLeft > 0;
    public int BombCountLeft => bombCountLeft;
    public int LockPairId => lockPairId;
    public Image KeyImage => keyBubbleImage;

    // Bóng đang đóng băng / bị khóa / bí ẩn thì không bấm được mèo
    public bool IsBlocked => isFrozen || isLocked || isMystery;

    // Vị trí ổ khóa (đích bay tới của chìa khóa)
    public Vector3 LockWorldPosition
    {
        get
        {
            if (lockedBubbleImage == null)
                return transform.position;

            RectTransform rect = lockedBubbleImage.rectTransform;
            return rect.TransformPoint(rect.rect.center);
        }
    }

    /// <summary>
    /// Gọi ngay khi bóng hết mèo và bắt đầu vỡ. GameManager nghe để bật thêm bóng mới / dùng chìa khóa.
    /// </summary>
    public event Action<CatBubble> OnPopped;

    #endregion


    #region UNITY METHODS

    private void Awake()
    {
        originalScale = transform.localScale;
        allCats = GetComponentsInChildren<Cat>(true);

        if (frozenBubbleImage != null)
        {
            frozenImagePosition = frozenBubbleImage.rectTransform.anchoredPosition;

            frozenCanvasGroup = frozenBubbleImage.GetComponent<CanvasGroup>();
            if (frozenCanvasGroup == null)
                frozenCanvasGroup = frozenBubbleImage.gameObject.AddComponent<CanvasGroup>();
        }

        if (frozenBreakCountText != null)
            frozenTextScale = frozenBreakCountText.transform.localScale;

        if (lockedBubbleImage != null)
        {
            lockImageScale = lockedBubbleImage.rectTransform.localScale;
            lockImagePosition = lockedBubbleImage.rectTransform.anchoredPosition;
            lockImageColor = lockedBubbleImage.color;
        }

        if (keyBubbleImage != null)
            keyImageScale = keyBubbleImage.rectTransform.localScale;

        if (twinRope != null)
            ropeScale = twinRope.localScale;

        if (bombImage != null)
            bombImageScale = bombImage.localScale;

        if (bombCountText != null)
            bombTextScale = bombCountText.transform.localScale;

        if (mysteryBubbleImage != null)
        {
            mysteryImageScale = mysteryBubbleImage.rectTransform.localScale;
            mysteryImagePosition = mysteryBubbleImage.rectTransform.anchoredPosition;

            mysteryCanvasGroup = mysteryBubbleImage.GetComponent<CanvasGroup>();
            if (mysteryCanvasGroup == null)
                mysteryCanvasGroup = mysteryBubbleImage.gameObject.AddComponent<CanvasGroup>();
        }
    }

    private void LateUpdate()
    {
        // Bóng có thể bị xoay (lăn / va chạm), giữ số trên lớp băng, ổ khóa, chìa khóa luôn thẳng đứng
        if (isFrozen)
            KeepUpright(frozenBreakCountText);

        if (lockedBubbleImage != null && lockedBubbleImage.gameObject.activeSelf)
            KeepUpright(lockedBubbleImage);

        if (IsKey)
            KeepUpright(keyBubbleImage);

        if (isMystery)
            KeepUpright(questionMarkImage);

        // Icon xáo đang xoay (tween) thì không ép thẳng
        if (isShuffling && shufflingIcon != null && !DOTween.IsTweening(shufflingIcon))
            KeepUpright(shufflingIcon);

        // Quả bom + số đếm luôn đứng thẳng
        if (IsBomb)
            KeepUpright(bombImage);

        UpdateTwinRope();
    }

    private void OnDisable()
    {
        transform.DOKill();
    }

    // Bóng bí ẩn chạm đáy hộp thì lộ mèo
    private void OnCollisionEnter2D(Collision2D collision)
    {
        CheckMysteryReveal(collision.collider);
    }

    #endregion


    #region SETUP METHODS

    /// <summary>
    /// Setup bóng theo danh sách ID mèo, số mèo = catIDs.Length.
    /// </summary>
    public void SetUpCatBubble(int[] catIDs)
    {
        SetUpCatBubble(catIDs.Length);

        if (cats.Length != catIDs.Length)
            Debug.LogError($"[CatBubble] Container {catIDs.Length} mèo đang có {cats.Length} object Cat, kiểm tra lại prefab bóng", this);

        for (int i = 0; i < cats.Length && i < catIDs.Length; i++)
            cats[i].SetUpCat(catIDs[i]);
    }

    public void SetUpCatBubble(int numberOfCat)
    {
        numberOfCat = Mathf.Clamp(numberOfCat, 1, catContainerObjects.Length);
        remainingCat = numberOfCat;

        ResetBubble();
        gameObject.SetActive(true);

        SetUpCatContainer(numberOfCat);
        SetUpBubbleImage(numberOfCat);
        SetUpBubbleCollider();
    }

    /// <summary>
    /// Dừng hiệu ứng vỡ bóng, kéo mọi con mèo (kể cả đang bay dở) về lại bóng.
    /// </summary>
    public void ResetBubble()
    {
        transform.DOKill();
        transform.localScale = originalScale;

        // Mặc định là bóng thường, GameManager gọi SetFrozen / SetLockType sau nếu là bóng đặc biệt
        SetFrozen(false);
        SetLockType(BubbleLockType.None, -1);
        SetMystery(false);
        SetShuffling(false);
        SetTwinCats(-1, -1);
        SetBomb(0);

        if (allCats == null)
            return;

        foreach (Cat cat in allCats)
            cat.ResetCat();
    }

    void SetUpCatContainer(int numberOfCat)
    {
        int activeIndex = numberOfCat - 1;

        for (int i = 0; i < catContainerObjects.Length; i++)
            catContainerObjects[i].SetActive(i == activeIndex);

        // Lấy mèo trong container đang bật, bật lại các con đã bay đi ở lần chơi trước
        cats = catContainerObjects[activeIndex].GetComponentsInChildren<Cat>(true);
        foreach (Cat cat in cats)
            cat.gameObject.SetActive(true);
    }

    void SetUpBubbleImage(int numberOfCat)
    {
        int index = Mathf.Clamp(numberOfCat - 1, 0, bubbleScales.Length - 1);
        catBubbleImage.rectTransform.sizeDelta = bubbleBaseSize * bubbleScales[index];
    }

    void SetUpBubbleCollider()
    {
        bubbleCollider.radius = catBubbleImage.rectTransform.rect.height / 2f;
    }

    #endregion


    #region CAT METHODS

    /// <summary>
    /// Gọi từ Cat ngay khi mèo được bấm và bắt đầu bay. Hết mèo thì bóng vỡ và tắt luôn.
    /// </summary>
    public void RemoveCat()
    {
        if (remainingCat <= 0)
            return;

        remainingCat--;

        if (remainingCat == 0)
        {
            PopBubble();
            OnPopped?.Invoke(this);
        }
    }

    /// <summary>
    /// Đặt mèo bóng đen theo thứ tự mèo trong bóng (shadowFlags[i] = true thì con thứ i là bóng đen).
    /// </summary>
    public void SetShadowCats(bool[] shadowFlags)
    {
        if (cats == null)
            return;

        for (int i = 0; i < cats.Length; i++)
            cats[i].SetShadow(shadowFlags != null && i < shadowFlags.Length && shadowFlags[i]);
    }

    /// <summary>
    /// Xoay mọi mèo còn trong bóng về thẳng đứng hoặc về góc nghiêng ban đầu.
    /// </summary>
    public void SetCatsUpright(bool upright, bool animate)
    {
        if (cats == null)
            return;

        foreach (Cat cat in cats)
        {
            if (cat.gameObject.activeSelf)
                cat.SetUpright(upright, animate);
        }
    }

    #endregion


    #region FROZEN METHODS

    /// <summary>
    /// Bật / tắt trạng thái đóng băng ngay (không hiệu ứng). Bóng đóng băng: hiện lớp băng + số lần cần bấm, không bấm được mèo.
    /// </summary>
    public void SetFrozen(bool frozen)
    {
        isFrozen = frozen;
        frozenHitLeft = frozen ? frozenBreakCount : 0;

        if (frozenBubbleImage == null)
            return;

        ResetFrozenImage();
        UpdateFrozenCountText();
        frozenBubbleImage.gameObject.SetActive(frozen);
    }

    /// <summary>
    /// GameManager gọi khi bấm mèo ở bóng bên cạnh: trừ 1 lần, hết thì phá băng.
    /// </summary>
    public void HitFrozen()
    {
        if (!isFrozen)
            return;

        frozenHitLeft--;

        if (frozenHitLeft <= 0)
        {
            Unfreeze();
            return;
        }

        UpdateFrozenCountText();
        PlayFrozenShake();

        // Số nảy lên mỗi lần bị trừ
        if (frozenBreakCountText != null)
        {
            Transform text = frozenBreakCountText.transform;
            text.DOKill();
            text.localScale = frozenTextScale;
            text.DOPunchScale(frozenTextScale * 0.3f, 0.25f, 1);
        }
    }

    /// <summary>
    /// Phá băng ngay: lớp băng mờ dần rồi tắt, chạy VFX băng vỡ, bóng trở về bình thường.
    /// </summary>
    public void Unfreeze()
    {
        if (!isFrozen)
            return;

        isFrozen = false;
        frozenHitLeft = 0;
        PlayVfx(iceBreakVfxPrefab, ref iceBreakVfx, "Ice Break VFX");
        SoundManager.Play(SoundGroup.Bubble, "IceBreak");

        if (frozenBubbleImage == null)
            return;

        ResetFrozenImage();

        if (frozenFadeDuration <= 0f || !frozenBubbleImage.gameObject.activeInHierarchy)
        {
            frozenBubbleImage.gameObject.SetActive(false);
            return;
        }

        frozenCanvasGroup.DOFade(0f, frozenFadeDuration)
            .SetEase(Ease.OutQuad)
            .SetTarget(frozenBubbleImage)
            .OnComplete(() =>
            {
                frozenBubbleImage.gameObject.SetActive(false);
                ResetFrozenImage();
            });
    }

    /// <summary>
    /// Lớp băng rung nhẹ (bấm vào bóng đang đóng băng / bị trừ 1 lần).
    /// </summary>
    public void PlayFrozenShake()
    {
        if (!isFrozen || frozenBubbleImage == null || frozenShakeStrength <= 0f)
            return;

        RectTransform rect = frozenBubbleImage.rectTransform;
        rect.DOKill();
        rect.anchoredPosition = frozenImagePosition;
        rect.DOShakeAnchorPos(0.25f, frozenShakeStrength, 20)
            .OnComplete(() => rect.anchoredPosition = frozenImagePosition);
    }

    void UpdateFrozenCountText()
    {
        if (frozenBreakCountText != null)
            frozenBreakCountText.text = frozenHitLeft.ToString();
    }

    // Dừng tween, trả lớp băng về alpha / vị trí / scale gốc
    void ResetFrozenImage()
    {
        DOTween.Kill(frozenBubbleImage);
        frozenBubbleImage.rectTransform.DOKill();
        frozenBubbleImage.rectTransform.anchoredPosition = frozenImagePosition;

        if (frozenCanvasGroup != null)
            frozenCanvasGroup.alpha = 1f;

        if (frozenBreakCountText != null)
        {
            frozenBreakCountText.transform.DOKill();
            frozenBreakCountText.transform.localScale = frozenTextScale;
        }
    }

    #endregion


    #region LOCK METHODS

    /// <summary>
    /// Đặt loại bóng khóa (không hiệu ứng): Locked hiện ổ khóa, Key hiện chìa khóa, None tắt cả 2.
    /// pairId: bóng khóa và bóng chìa cùng cặp có cùng id.
    /// </summary>
    public void SetLockType(BubbleLockType type, int pairId)
    {
        lockType = type;
        lockPairId = pairId;
        isLocked = type == BubbleLockType.Locked;

        if (lockedBubbleImage != null)
        {
            ResetLockImage();
            lockedBubbleImage.gameObject.SetActive(isLocked);
        }

        if (keyBubbleImage != null)
        {
            keyBubbleImage.rectTransform.DOKill();
            keyBubbleImage.rectTransform.localScale = keyImageScale;
            keyBubbleImage.gameObject.SetActive(type == BubbleLockType.Key);
        }
    }

    /// <summary>
    /// Mở khóa: ổ khóa phóng to rồi thu nhỏ + mờ dần, chạy VFX. animate = false thì tắt ổ khóa ngay.
    /// </summary>
    public void Unlock(bool animate)
    {
        if (!isLocked)
            return;

        isLocked = false;

        if (lockedBubbleImage == null)
            return;

        ResetLockImage();

        if (!animate || unlockDuration <= 0f || !lockedBubbleImage.gameObject.activeInHierarchy)
        {
            lockedBubbleImage.gameObject.SetActive(false);
            return;
        }

        PlayVfx(unlockVfxPrefab, ref unlockVfx, "Unlock VFX");

        RectTransform rect = lockedBubbleImage.rectTransform;

        Sequence unlockSeq = DOTween.Sequence().SetTarget(lockedBubbleImage);
        unlockSeq.Append(rect.DOScale(lockImageScale * 1.25f, unlockDuration * 0.4f).SetEase(Ease.OutQuad));
        unlockSeq.Append(rect.DOScale(Vector3.zero, unlockDuration * 0.6f).SetEase(Ease.InBack));
        unlockSeq.Join(lockedBubbleImage.DOFade(0f, unlockDuration * 0.6f));
        unlockSeq.OnComplete(() =>
        {
            lockedBubbleImage.gameObject.SetActive(false);
            ResetLockImage();
        });
    }

    /// <summary>
    /// Ổ khóa rung nhẹ khi bấm vào mèo trong bóng đang khóa.
    /// </summary>
    public void PlayLockedShake()
    {
        if (!isLocked || lockedBubbleImage == null || lockedShakeStrength <= 0f)
            return;

        RectTransform rect = lockedBubbleImage.rectTransform;
        rect.DOKill();
        rect.anchoredPosition = lockImagePosition;
        rect.DOShakeAnchorPos(0.25f, lockedShakeStrength, 20)
            .OnComplete(() => rect.anchoredPosition = lockImagePosition);
    }

    /// <summary>
    /// Ẩn chìa khóa trên bóng (GameManager đã tạo bản sao bay tới ổ khóa).
    /// </summary>
    public void HideKeyImage()
    {
        if (keyBubbleImage != null)
            keyBubbleImage.gameObject.SetActive(false);
    }

    // Dừng tween, trả ổ khóa về scale / vị trí / màu gốc
    void ResetLockImage()
    {
        DOTween.Kill(lockedBubbleImage);

        RectTransform rect = lockedBubbleImage.rectTransform;
        rect.DOKill();
        rect.localScale = lockImageScale;
        rect.anchoredPosition = lockImagePosition;

        lockedBubbleImage.color = lockImageColor;
    }

    #endregion


    #region BOMB METHODS

    /// <summary>
    /// Đặt bóng bom với countdown lượt bấm, 0 = bóng thường (tắt quả bom).
    /// </summary>
    public void SetBomb(int countdown)
    {
        bombCountLeft = Mathf.Max(0, countdown);

        if (bombImage != null)
        {
            bombImage.DOKill();
            bombImage.localScale = bombImageScale;
            bombImage.gameObject.SetActive(IsBomb);
        }

        UpdateBombText();

        if (bombCountLeft == 1)
            PlayBombLastPulse();
    }

    /// <summary>
    /// Trừ 1 lượt. Trả về true nếu bom về 0 (GameManager đẩy mèo vào khay rồi gọi ExplodeBomb).
    /// </summary>
    public bool TickBomb()
    {
        if (!IsBomb || remainingCat <= 0)
            return false;

        bombCountLeft--;
        UpdateBombText();

        if (bombCountLeft <= 0)
            return true;

        // Số nảy lên mỗi lượt, gần nổ thì cả quả bom rung
        if (bombCountText != null)
        {
            Transform text = bombCountText.transform;
            text.DOKill();
            text.localScale = bombTextScale;
            text.DOPunchScale(bombTextScale * 0.3f, 0.25f, 1);
        }

        // Còn 1 lượt: phóng to / thu nhỏ liên tục cho tới khi nổ hoặc bóng vỡ
        if (bombCountLeft == 1)
            PlayBombLastPulse();
        else if (bombImage != null && bombCountLeft <= bombWarningCount)
        {
            bombImage.DOKill();
            bombImage.localScale = bombImageScale;
            bombImage.DOShakeScale(0.3f, 0.15f, 15);
        }

        return false;
    }

    void PlayBombLastPulse()
    {
        if (bombImage == null)
            return;

        bombImage.DOKill();
        bombImage.localScale = bombImageScale;
        bombImage.DOScale(bombImageScale * bombLastPulseScale, bombLastPulseDuration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo);
    }

    /// <summary>
    /// Bom nổ: chạy VFX, quả bom biến mất. Mèo trong bóng do GameManager đẩy vào khay.
    /// </summary>
    public void ExplodeBomb()
    {
        bombCountLeft = 0;

        PlayVfx(bombExplodeVfxPrefab, ref bombExplodeVfx, "Bomb Explode VFX");
        SoundManager.Play(SoundGroup.Bubble, "BombExplode");

        if (bombImage == null)
            return;

        bombImage.DOKill();

        if (!bombImage.gameObject.activeInHierarchy)
        {
            bombImage.gameObject.SetActive(false);
            return;
        }

        bombImage.DOScale(bombImageScale * 1.4f, 0.15f)
            .SetEase(Ease.OutQuad)
            .OnComplete(() =>
            {
                bombImage.gameObject.SetActive(false);
                bombImage.localScale = bombImageScale;
            });
    }

    /// <summary>
    /// Mèo còn trong bóng (chưa bay đi) - dùng khi bom nổ đẩy mèo vào khay.
    /// </summary>
    public System.Collections.Generic.List<Cat> GetRemainingCats()
    {
        System.Collections.Generic.List<Cat> result = new System.Collections.Generic.List<Cat>();

        if (cats == null)
            return result;

        foreach (Cat cat in cats)
        {
            if (cat.gameObject.activeSelf && !cat.IsFlying)
                result.Add(cat);
        }

        return result;
    }

    void UpdateBombText()
    {
        if (bombCountText != null)
            bombCountText.text = bombCountLeft.ToString();
    }

    #endregion


    #region TWIN CAT METHODS

    /// <summary>
    /// Nối 2 con mèo thứ indexA và indexB trong bóng bằng dây. Truyền -1 để bỏ nối.
    /// </summary>
    public void SetTwinCats(int indexA, int indexB)
    {
        // Bỏ nối cũ
        if (twinA != null) twinA.TwinPartner = null;
        if (twinB != null) twinB.TwinPartner = null;
        twinA = twinB = null;
        isRopeConnected = false;

        if (cats != null && indexA >= 0 && indexB >= 0 && indexA != indexB && indexA < cats.Length && indexB < cats.Length)
        {
            twinA = cats[indexA];
            twinB = cats[indexB];
            twinA.TwinPartner = twinB;
            twinB.TwinPartner = twinA;
            isRopeConnected = true;
        }

        if (twinRope == null)
            return;

        twinRope.DOKill();
        twinRope.localScale = ropeScale;
        twinRope.gameObject.SetActive(isRopeConnected);

        if (isRopeConnected)
            UpdateTwinRope();
    }

    /// <summary>
    /// Mỗi frame: dây nằm giữa 2 mèo, dài bằng khoảng cách 2 tâm, xoay theo hướng nối (bóng lăn vẫn khớp).
    /// 1 trong 2 con bay đi / biến mất thì dây đứt.
    /// </summary>
    void UpdateTwinRope()
    {
        if (!isRopeConnected)
            return;

        if (twinA == null || twinB == null || twinA.IsFlying || twinB.IsFlying
            || !twinA.gameObject.activeSelf || !twinB.gameObject.activeSelf)
        {
            BreakTwinRope();
            return;
        }

        if (twinRope == null)
            return;

        Transform ropeParent = twinRope.parent;
        Vector3 posA = ropeParent.InverseTransformPoint(GetRopeEnd(twinA));
        Vector3 posB = ropeParent.InverseTransformPoint(GetRopeEnd(twinB));
        Vector3 direction = posB - posA;

        twinRope.localPosition = (posA + posB) * 0.5f;
        twinRope.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);

        Vector2 size = twinRope.sizeDelta;
        size.x = Mathf.Max(0f, direction.magnitude + ropeExtraLength);
        twinRope.sizeDelta = size;
    }

    /// <summary>
    /// Dây đứt: bỏ nối 2 con, dây thu mỏng + mờ rồi tắt.
    /// </summary>
    void BreakTwinRope()
    {
        if (twinA != null) twinA.TwinPartner = null;
        if (twinB != null) twinB.TwinPartner = null;
        twinA = twinB = null;
        isRopeConnected = false;

        if (twinRope == null || !twinRope.gameObject.activeSelf)
            return;

        if (ropeBreakDuration <= 0f || !twinRope.gameObject.activeInHierarchy)
        {
            twinRope.gameObject.SetActive(false);
            return;
        }

        twinRope.DOKill();
        twinRope.DOScale(new Vector3(ropeScale.x, 0f, ropeScale.z), ropeBreakDuration)
            .SetEase(Ease.InBack)
            .OnComplete(() =>
            {
                twinRope.gameObject.SetActive(false);
                twinRope.localScale = ropeScale;
            });
    }

    // Điểm buộc dây trên mèo: tâm mèo + ropeEndOffset (theo hệ tọa độ của mèo)
    Vector3 GetRopeEnd(Cat cat)
    {
        RectTransform rect = (RectTransform)cat.transform;
        return rect.TransformPoint(rect.rect.center + ropeEndOffset);
    }

    #endregion


    #region SHUFFLING METHODS

    /// <summary>
    /// Bật / tắt bóng xáo trộn (hiện icon). Bóng xáo trộn vẫn bấm được bình thường.
    /// </summary>
    public void SetShuffling(bool shuffling)
    {
        isShuffling = shuffling;

        if (shufflingIcon == null)
            return;

        shufflingIcon.DOKill();
        shufflingIcon.rotation = Quaternion.identity;
        shufflingIcon.gameObject.SetActive(shuffling);
    }

    /// <summary>
    /// Đổi chỗ các con mèo còn trong bóng: đổi loại mèo ngay (logic luôn đúng),
    /// hình mèo trượt từ chỗ cũ sang chỗ mới cho giống đang đổi chỗ. Trả về true nếu có đổi.
    /// </summary>
    public bool ShuffleCats()
    {
        if (!isShuffling || cats == null || !gameObject.activeInHierarchy)
            return false;

        // Mèo còn nằm trong bóng
        System.Collections.Generic.List<Cat> remainingCats = new System.Collections.Generic.List<Cat>();
        foreach (Cat cat in cats)
        {
            if (cat.gameObject.activeSelf && !cat.IsFlying)
                remainingCats.Add(cat);
        }

        if (remainingCats.Count < 2)
            return false;

        // Hoán vị vòng ngẫu nhiên: mỗi con lấy loại + vị trí của con kế tiếp -> chắc chắn mọi con đều đổi chỗ
        for (int i = remainingCats.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (remainingCats[i], remainingCats[j]) = (remainingCats[j], remainingCats[i]);
        }

        int count = remainingCats.Count;
        int[] oldIDs = new int[count];
        Vector2[] oldPositions = new Vector2[count];

        for (int i = 0; i < count; i++)
        {
            oldIDs[i] = remainingCats[i].CatID;
            oldPositions[i] = remainingCats[i].HomeAnchoredPosition;
        }

        for (int i = 0; i < count; i++)
        {
            int from = (i + 1) % count;     // con mèo i nhận loại của con "from", hình trượt từ chỗ con "from" về
            remainingCats[i].PlayShuffleFrom(oldIDs[from], oldPositions[from], shuffleMoveDuration);
        }

        // Icon xoay 1 vòng
        if (shufflingIcon != null)
        {
            shufflingIcon.DOKill();
            shufflingIcon.rotation = Quaternion.identity;
            shufflingIcon.DORotate(new Vector3(0f, 0f, -360f), shuffleMoveDuration, RotateMode.FastBeyond360)
                .SetEase(Ease.OutQuad);
        }

        return true;
    }

    #endregion


    #region MYSTERY METHODS

    /// <summary>
    /// Bật / tắt lớp phủ bí ẩn ngay (không hiệu ứng). Bóng bí ẩn che mèo, không bấm được cho tới khi lộ.
    /// </summary>
    public void SetMystery(bool mystery)
    {
        isMystery = mystery;

        if (mysteryBubbleImage == null)
            return;

        ResetMysteryImage();
        mysteryBubbleImage.gameObject.SetActive(mystery);
    }

    /// <summary>
    /// Lộ mèo: lớp phủ phồng lên rồi mờ đi, chạy VFX. animate = false thì tắt lớp phủ ngay.
    /// </summary>
    public void RevealMystery(bool animate)
    {
        if (!isMystery)
            return;

        isMystery = false;

        if (mysteryBubbleImage == null)
            return;

        ResetMysteryImage();

        if (!animate || mysteryRevealDuration <= 0f || !mysteryBubbleImage.gameObject.activeInHierarchy)
        {
            mysteryBubbleImage.gameObject.SetActive(false);
            return;
        }

        PlayVfx(mysteryRevealVfxPrefab, ref mysteryRevealVfx, "Mystery Reveal VFX");

        RectTransform rect = mysteryBubbleImage.rectTransform;

        Sequence revealSeq = DOTween.Sequence().SetTarget(mysteryBubbleImage);
        revealSeq.Append(rect.DOScale(mysteryImageScale * 1.15f, mysteryRevealDuration).SetEase(Ease.OutQuad));
        revealSeq.Join(mysteryCanvasGroup.DOFade(0f, mysteryRevealDuration).SetEase(Ease.InQuad));
        revealSeq.OnComplete(() =>
        {
            mysteryBubbleImage.gameObject.SetActive(false);
            ResetMysteryImage();
        });
    }

    void CheckMysteryReveal(Collider2D other)
    {
        if (!isMystery || remainingCat <= 0 || other == null)
            return;

        if ((mysteryRevealLayers.value & (1 << other.gameObject.layer)) != 0)
            RevealMystery(true);
    }

    /// <summary>
    /// Lớp phủ rung nhẹ khi bấm vào bóng bí ẩn.
    /// </summary>
    public void PlayMysteryShake()
    {
        if (!isMystery || mysteryBubbleImage == null || mysteryShakeStrength <= 0f)
            return;

        RectTransform rect = mysteryBubbleImage.rectTransform;
        rect.DOKill();
        rect.anchoredPosition = mysteryImagePosition;
        rect.DOShakeAnchorPos(0.25f, mysteryShakeStrength, 20)
            .OnComplete(() => rect.anchoredPosition = mysteryImagePosition);
    }

    // Dừng tween, trả lớp phủ về alpha / scale / vị trí gốc
    void ResetMysteryImage()
    {
        DOTween.Kill(mysteryBubbleImage);

        RectTransform rect = mysteryBubbleImage.rectTransform;
        rect.DOKill();
        rect.localScale = mysteryImageScale;
        rect.anchoredPosition = mysteryImagePosition;

        if (mysteryCanvasGroup != null)
            mysteryCanvasGroup.alpha = 1f;
    }

    #endregion


    #region ANIMATION METHODS

    /// <summary>
    /// Hiệu ứng bóng phóng to từ 0 khi được sinh ra.
    /// </summary>
    public void PlayAppear()
    {
        transform.DOKill();

        if (appearDuration <= 0f)
        {
            transform.localScale = originalScale;
            return;
        }

        transform.localScale = Vector3.zero;
        transform.DOScale(originalScale, appearDuration).SetEase(Ease.OutBack);
    }

    void PopBubble()
    {
        PlayVfx(popVfxPrefab, ref popVfx, "Pop VFX");
        SoundManager.Play(SoundGroup.Bubble, "BubblePop");

        transform.DOKill();
        transform.DOScale(Vector3.zero, popDuration)
            .SetEase(Ease.InBack)
            .OnComplete(() => gameObject.SetActive(false));
    }

    /// <summary>
    /// Chạy VFX tại vị trí bóng (vỡ bóng / băng vỡ / mở khóa). VFX nằm ngoài bóng (cùng cha với bóng)
    /// để không bị thu nhỏ theo bóng và không bị tắt khi bóng SetActive(false). Mỗi bóng giữ 1 bản, dùng lại.
    /// </summary>
    void PlayVfx(ParticleSystem prefab, ref ParticleSystem instance, string vfxName)
    {
        if (prefab == null)
            return;

        if (instance == null)
        {
            instance = Instantiate(prefab, transform.parent);
            instance.name = $"{name} - {vfxName}";
        }

        Transform vfxTransform = instance.transform;
        vfxTransform.position = transform.position;
        vfxTransform.SetAsLastSibling();    // vẽ đè lên các bóng khác

        instance.gameObject.SetActive(true);
        instance.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        instance.Play(true);
    }

    static void KeepUpright(Component component)
    {
        if (component == null || !component.gameObject.activeInHierarchy)
            return;

        Transform target = component.transform;
        if (target.rotation != Quaternion.identity)
            target.rotation = Quaternion.identity;
    }

    #endregion
}