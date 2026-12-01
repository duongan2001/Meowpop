using System;
using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public class Cat : MonoBehaviour
{
    #region VARIABLES

    int catID;
    bool isFlying;
    bool isShadow;      // mèo bóng đen: chỉ hiện hình bóng, bay đi mới lộ loại
    Coroutine winkCoroutine;

    RectTransform rectTransform;
    Transform originalParent;
    Vector3 originalScale;
    Vector2 originalAnchoredPosition;
    Quaternion originalLocalRotation;
    bool isUpright;     // đang được xoay thẳng đứng (thuộc nhóm bóng đầu)
    CatBubble catBubble;
    ParticleSystem flyTrail;    // vệt sáng đi theo mèo lúc bay (lấy từ pool của GameManager)

    // Bắn ra khi người chơi bấm vào mèo, logic game lắng nghe để quyết định mèo bay đi đâu
    public event Action<Cat> OnClicked;

    [SerializeField] Image image;
    [SerializeField] Button button;

    [Header("Wink")]
    [Tooltip("Thời gian chờ ngẫu nhiên giữa 2 lần nháy mắt (giây)")]
    [SerializeField] float minWinkDelay = 6f;
    [SerializeField] float maxWinkDelay = 10f;
    [Tooltip("Thời gian nhắm mắt mỗi lần nháy (giây)")]
    [SerializeField] float winkDuration = 0.15f;

    [Header("Upright")]
    [Tooltip("Tốc độ xoay mèo về thẳng đứng (độ/giây). Mèo đã thẳng thì luôn được giữ thẳng dù bóng xoay")]
    [SerializeField] float uprightRotateSpeed = 720f;

    [Header("Fly To Target")]
    [SerializeField] float flyDuration = 0.45f;
    [SerializeField] float flyEndScale = 0.6f;
    [SerializeField] Ease flyEase = Ease.InOutSine;

    #endregion


    #region PROPERTIES

    public int CatID => catID;
    public bool IsFlying => isFlying;
    public bool IsShadow => isShadow;
    public CatBubble Bubble => catBubble;

    // Mèo sinh đôi nối dây với con này (bấm 1 con thì con kia bay theo), null nếu không có
    public Cat TwinPartner { get; set; }
    public Image Image => image;
    // Vị trí gốc của mèo trong bóng
    public Vector2 HomeAnchoredPosition => originalAnchoredPosition;

    #endregion


    #region UNITY METHODS

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        originalParent = rectTransform.parent;
        originalScale = rectTransform.localScale;
        originalAnchoredPosition = rectTransform.anchoredPosition;
        originalLocalRotation = rectTransform.localRotation;
        catBubble = GetComponentInParent<CatBubble>();

        if (image == null)
            image = GetComponent<Image>();

        if (button == null)
            button = GetComponent<Button>();

        if (button != null)
            button.onClick.AddListener(OnButtonClick);
    }

    private void OnEnable()
    {
        // Reset trạng thái khi mèo được lấy lại từ pool
        isFlying = false;
        transform.localScale = originalScale;

        if (button != null)
            button.interactable = true;

        StartWink();
    }

    private void OnDisable()
    {
        StopWink();
        transform.DOKill();
    }

    private void LateUpdate()
    {
        // Giữ mèo thẳng đứng mỗi frame, chạy sau physics / animation của bóng nên bóng lăn mèo vẫn thẳng
        if (!isUpright || isFlying)
            return;

        if (transform.rotation == Quaternion.identity)
            return;

        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.identity, uprightRotateSpeed * Time.deltaTime);
    }

    private void OnDestroy()
    {
        if (button != null)
            button.onClick.RemoveListener(OnButtonClick);
    }

    #endregion


    #region SETUP METHODS

    public void SetUpCat(int targetCatID)
    {
        catID = targetCatID;
        SetEyesOpen(true);
    }

    /// <summary>
    /// Đưa mèo về trạng thái ban đầu trong bóng, dừng bay nếu đang bay dở (dùng khi load level mới).
    /// </summary>
    public void ResetCat()
    {
        // Mèo chưa từng được bật thì chưa chạy Awake, không có gì để reset
        if (rectTransform == null)
            return;

        // DOKill không gọi OnComplete nên sẽ không trừ mèo của bóng / không báo tới ổ
        transform.DOKill();
        DetachTrail(true);
        ReturnToOriginalParent();

        isFlying = false;
        isUpright = false;
        isShadow = false;
        transform.localScale = originalScale;
        SetEyesOpen(true);
    }

    /// <summary>
    /// Bật / tắt chế độ đứng thẳng. Bật thì LateUpdate giữ mèo luôn thẳng (góc world = 0).
    /// animate = false thì xoay thẳng ngay, true thì xoay dần theo uprightRotateSpeed.
    /// Tắt thì trả về góc nghiêng ban đầu trong bóng.
    /// </summary>
    public void SetUpright(bool upright, bool animate)
    {
        // Chưa Awake / đang bay / đã ở đúng trạng thái thì bỏ qua
        if (rectTransform == null || isFlying || isUpright == upright)
            return;

        isUpright = upright;

        if (!upright)
        {
            rectTransform.localRotation = originalLocalRotation;
            return;
        }

        if (!animate || !gameObject.activeInHierarchy)
            transform.rotation = Quaternion.identity;
    }

    void DetachTrail(bool immediate)
    {
        if (flyTrail == null)
            return;

        GameManager.Instance.DetachCatTrail(flyTrail, immediate);
        flyTrail = null;
    }

    void ReturnToOriginalParent()
    {
        if (transform.parent != originalParent)
            transform.SetParent(originalParent, false);

        rectTransform.anchoredPosition = originalAnchoredPosition;

        // Trả lại góc xoay ban đầu trong bóng (khi bay đã bị xoay về 0)
        rectTransform.localRotation = originalLocalRotation;
    }

    #endregion


    #region INTERACT

    void OnButtonClick()
    {
        if (isFlying)
            return;

        // GameManager lắng nghe để chọn đích (ổ / khay) rồi gọi OnCatClick
        OnClicked?.Invoke(this);
    }

    public void OnCatClick(RectTransform target, Action onArrived = null)
    {
        if (isFlying || target == null)
            return;

        isFlying = true;

        // Mèo bóng đen bay đi thì lộ loại
        isShadow = false;

        // Đang nhắm mắt thì mở lại, bay đi không nháy nữa
        StopWink();
        SetEyesOpen(true);

        transform.SetParent(GameManager.Instance.catFlyContainer);
        flyTrail = GameManager.Instance.AttachCatTrail(transform);

        // Trừ mèo ngay khi bấm (mèo đã rời khỏi bóng nên bóng vỡ / tắt cũng không ảnh hưởng mèo đang bay)
        if (catBubble != null)
            catBubble.RemoveCat();

        Vector3 targetPos = GetTargetPosition(target);

        transform.DOKill();
        Sequence flySeq = DOTween.Sequence();
        flySeq.Append(transform.DOMove(targetPos, flyDuration).SetEase(flyEase));
        flySeq.Join(transform.DOScale(originalScale * flyEndScale, flyDuration).SetEase(Ease.InQuad));
        // Xoay dần về thẳng (0, 0, 0) trong lúc bay
        flySeq.Join(transform.DORotate(Vector3.zero, flyDuration).SetEase(flyEase));
        flySeq.SetTarget(transform);
        flySeq.OnComplete(() =>
        {
            onArrived?.Invoke();

            // Tách trail ra cho hạt mờ dần (phải làm trước khi tắt mèo)
            DetachTrail(false);

            // Trả mèo về parent + vị trí cũ trước khi tắt (không được SetParent trong OnDisable)
            ReturnToOriginalParent();
            gameObject.SetActive(false);
        });
    }

    #endregion


    #region SHUFFLE METHODS

    /// <summary>
    /// Bóng xáo trộn gọi: đổi ngay sang loại mèo mới, hình mèo đặt ở vị trí cũ của con đó rồi trượt về chỗ mình.
    /// Bị bấm giữa chừng thì OnCatClick DOKill và bay đi từ vị trí hiện tại, loại mèo đã đúng.
    /// </summary>
    public void PlayShuffleFrom(int newCatID, Vector2 fromAnchoredPosition, float duration)
    {
        if (isFlying || rectTransform == null)
            return;

        SetUpCat(newCatID);

        rectTransform.DOKill();
        rectTransform.anchoredPosition = fromAnchoredPosition;
        rectTransform.DOAnchorPos(originalAnchoredPosition, duration).SetEase(Ease.OutQuad);
    }

    #endregion


    #region WINK METHODS

    void StartWink()
    {
        StopWink();
        winkCoroutine = StartCoroutine(WinkRoutine());
    }

    void StopWink()
    {
        if (winkCoroutine == null)
            return;

        StopCoroutine(winkCoroutine);
        winkCoroutine = null;
    }

    /// <summary>
    /// Chờ ngẫu nhiên rồi đổi sang sprite nhắm mắt trong winkDuration giây, sau đó mở mắt lại. Lặp mãi.
    /// </summary>
    IEnumerator WinkRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(UnityEngine.Random.Range(minWinkDelay, maxWinkDelay));

            if (isFlying)
                yield break;

            // Mèo bóng đen không nháy mắt
            if (isShadow)
                continue;

            SetEyesOpen(false);
            yield return new WaitForSeconds(winkDuration);
            SetEyesOpen(true);
        }
    }

    /// <summary>
    /// Bật / tắt mèo bóng đen (hiện sprite bóng đen thay cho hình thật, không nháy mắt).
    /// </summary>
    public void SetShadow(bool shadow)
    {
        isShadow = shadow;
        SetEyesOpen(true);
    }

    /// <summary>
    /// Đổi sprite mở mắt (catSprites) / nhắm mắt (catWinkSprites) theo loại mèo.
    /// Loại mèo chưa có sprite nhắm mắt thì giữ sprite mở mắt. Mèo bóng đen luôn hiện sprite bóng đen.
    /// </summary>
    void SetEyesOpen(bool isOpen)
    {
        if (image == null)
            return;

        if (isShadow)
        {
            Sprite shadowSprite = GetSprite(GameManager.Instance.catShadowSprites);
            if (shadowSprite == null)
                shadowSprite = GameManager.Instance.catShadowSprite;

            if (shadowSprite != null)
            {
                image.sprite = shadowSprite;
                return;
            }
        }

        Sprite sprite = isOpen ? null : GetSprite(GameManager.Instance.catWinkSprites);

        if (sprite == null)
            sprite = GetSprite(GameManager.Instance.catSprites);

        if (sprite != null)
            image.sprite = sprite;
    }

    Sprite GetSprite(Sprite[] sprites)
    {
        if (sprites == null || catID < 0 || catID >= sprites.Length)
            return null;

        return sprites[catID];
    }

    #endregion


    #region HELPER METHODS

    /// <summary>
    /// Lấy vị trí world của target theo hệ tọa độ canvas của mèo.
    /// Dùng được cả khi target nằm ở canvas khác (Overlay / Camera).
    /// </summary>
    Vector3 GetTargetPosition(RectTransform target)
    {
        Canvas targetCanvas = target.GetComponentInParent<Canvas>();
        Camera targetCam = GetCanvasCamera(targetCanvas);
        Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(targetCam, target.position);

        Canvas myCanvas = GetComponentInParent<Canvas>();
        Camera myCam = GetCanvasCamera(myCanvas);
        RectTransform parentRect = (RectTransform)rectTransform.parent;

        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(parentRect, screenPos, myCam, out Vector3 worldPos))
            return worldPos;

        return target.position;
    }

    Camera GetCanvasCamera(Canvas canvas)
    {
        if (canvas == null)
            return null;

        canvas = canvas.rootCanvas;
        return canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
    }

    #endregion
}