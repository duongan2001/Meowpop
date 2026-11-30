using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Thùng gỗ: vật cản nằm giữa các bóng (chiếm chỗ, có collider). Mỗi bóng gần đó vỡ thì thùng nứt thêm 1 lần,
/// nứt đủ crackSprites.Length lần thì vỡ hẳn và biến mất. Gắn vào gốc prefab Wooden Box.
/// </summary>
public class WoodenBox : MonoBehaviour
{
    #region VARIABLES

    [Tooltip("Wooden Box Image")]
    [SerializeField] Image woodenBoxImage;
    [Tooltip("Wooden Box Collider (BoxCollider2D) - dùng tính khoảng cách tới bóng. Để trống thì tự tìm trong object con")]
    [SerializeField] Collider2D boxCollider;
    [Tooltip("Sprite theo số lần đã nứt: [0] bình thường, [1] nứt 1 lần, [2] nứt 2 lần. Nứt thêm lần nữa thì vỡ")]
    [SerializeField] Sprite[] crackSprites;

    [Header("Animation")]
    [SerializeField] float appearDuration = 0.25f;
    [SerializeField] float breakDuration = 0.25f;
    [Tooltip("Prefab VFX khi thùng vỡ hẳn (để trống thì không chạy)")]
    [SerializeField] ParticleSystem breakVfxPrefab;

    int crackCount;
    bool isBroken;
    Vector3 originalScale;
    Vector3 imageScale = Vector3.one;
    ParticleSystem breakVfx;

    #endregion


    #region PROPERTIES

    public bool IsBroken => isBroken;
    public Collider2D BoxCollider => boxCollider;
    public bool IsActive => gameObject.activeSelf && !isBroken;

    // Số lần nứt tối đa trước khi vỡ = số sprite (bình thường + các mức nứt)
    int MaxCrack => crackSprites != null && crackSprites.Length > 0 ? crackSprites.Length : 3;

    // Bán kính dùng để đặt vị trí / tính "gần" (nửa cạnh dài của thùng, tính theo scale gốc).
    // Lấy theo Wooden Box Image vì object gốc có thể để kích thước mặc định khác với hình thật.
    public float Radius
    {
        get
        {
            RectTransform sizeRect = woodenBoxImage != null ? woodenBoxImage.rectTransform : (RectTransform)transform;
            Vector3 sizeScale = sizeRect == transform ? Vector3.one : imageScale;

            float halfSize = Mathf.Max(sizeRect.rect.width * sizeScale.x, sizeRect.rect.height * sizeScale.y) * 0.5f;
            return halfSize * originalScale.x;
        }
    }

    /// <summary>
    /// Gọi khi thùng vỡ hẳn.
    /// </summary>
    public event Action<WoodenBox> OnBroken;

    #endregion


    #region UNITY METHODS

    private void Awake()
    {
        originalScale = transform.localScale;

        if (boxCollider == null)
            boxCollider = GetComponentInChildren<Collider2D>(true);

        if (woodenBoxImage != null)
            imageScale = woodenBoxImage.rectTransform.localScale;
    }

    private void OnDisable()
    {
        transform.DOKill();

        if (woodenBoxImage != null)
            woodenBoxImage.rectTransform.DOKill();
    }

    #endregion


    #region SETUP METHODS

    /// <summary>
    /// Trả thùng về nguyên vẹn, ẩn đi chờ tới lượt hiện.
    /// </summary>
    public void ResetBox()
    {
        transform.DOKill();
        transform.localScale = originalScale;
        transform.localRotation = Quaternion.identity;

        crackCount = 0;
        isBroken = false;

        UpdateSprite();
        gameObject.SetActive(false);
    }

    /// <summary>
    /// Hiện thùng ở vị trí localPosition (trong bubbleContainer), phóng to từ 0.
    /// </summary>
    public void Show(Vector2 localPosition)
    {
        transform.localPosition = localPosition;
        transform.localRotation = Quaternion.identity;
        gameObject.SetActive(true);

        transform.DOKill();

        if (appearDuration <= 0f)
        {
            transform.localScale = originalScale;
            return;
        }

        transform.localScale = Vector3.zero;
        transform.DOScale(originalScale, appearDuration).SetEase(Ease.OutBack);
    }

    #endregion


    #region CRACK METHODS

    /// <summary>
    /// Bóng gần đó vỡ: nứt thêm 1 lần, đủ lần thì vỡ hẳn.
    /// </summary>
    public void Hit()
    {
        if (!IsActive)
            return;

        crackCount++;

        if (crackCount >= MaxCrack)
        {
            Break();
            return;
        }

        UpdateSprite();
        SoundManager.Play(SoundGroup.Bubble, "WoodCrack");

        // Thùng rung nhẹ mỗi lần nứt
        if (woodenBoxImage != null)
        {
            RectTransform rect = woodenBoxImage.rectTransform;
            rect.DOKill();
            rect.localScale = imageScale;
            rect.DOPunchScale(imageScale * 0.12f, 0.2f, 1);
        }
    }

    /// <summary>
    /// Test: cho thùng nứt thêm 1 lần (đang Play, chuột phải component → Test Hit).
    /// </summary>
    [ContextMenu("Test Hit")]
    public void TestHit()
    {
        if (Application.isPlaying)
            Hit();
    }

    void Break()
    {
        isBroken = true;

        PlayBreakVfx();
        SoundManager.Play(SoundGroup.Bubble, "WoodBreak");

        transform.DOKill();
        transform.DOScale(Vector3.zero, breakDuration)
            .SetEase(Ease.InBack)
            .OnComplete(() => gameObject.SetActive(false));

        OnBroken?.Invoke(this);
    }

    void UpdateSprite()
    {
        if (woodenBoxImage == null || crackSprites == null || crackSprites.Length == 0)
            return;

        int index = Mathf.Clamp(crackCount, 0, crackSprites.Length - 1);
        if (crackSprites[index] != null)
            woodenBoxImage.sprite = crackSprites[index];

        woodenBoxImage.rectTransform.DOKill();
        woodenBoxImage.rectTransform.localScale = imageScale;
    }

    /// <summary>
    /// VFX nằm ngoài thùng (cùng cha) để không bị thu nhỏ / tắt theo thùng.
    /// </summary>
    void PlayBreakVfx()
    {
        if (breakVfxPrefab == null)
            return;

        if (breakVfx == null)
        {
            breakVfx = Instantiate(breakVfxPrefab, transform.parent);
            breakVfx.name = $"{name} - Break VFX";
        }

        breakVfx.transform.position = transform.position;
        breakVfx.transform.SetAsLastSibling();

        breakVfx.gameObject.SetActive(true);
        breakVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        breakVfx.Play(true);
    }

    #endregion
}