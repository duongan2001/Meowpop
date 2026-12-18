using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tutorial level 1: màn tối, lỗ tròn sáng quanh bóng có con mèo cần bấm, bàn tay chỉ vào mèo, dòng chữ hướng dẫn.
/// Chỉ bấm được trong lỗ tròn. Bấm đúng mèo là tắt tutorial (tapCount = 1), chỉ hiện 1 lần.
/// Mèo được chỉ: cùng loại với ổ đang mở đầu tiên (bay vào ổ, không vào khay).
/// GameManager gọi TryStartTutorial(level) sau mỗi lần load level.
/// </summary>
public class TutorialPanel : MonoBehaviour
{
    #region VARIABLES

    const string DONE_KEY = "tutorialLevel1Done";

    [Header("--- SETTINGS ---")]
    [Tooltip("Level có tutorial")]
    [SerializeField] int tutorialLevel = 1;
    [Tooltip("Số lần bấm mèo trong tutorial (1 = bấm 1 con là xong)")]
    [SerializeField] int tapCount = 1;
    [Tooltip("Chờ sau khi bóng hiện xong rồi mới bắt đầu (giây)")]
    [SerializeField] float startDelay = 0.5f;
    [Tooltip("Bấm xong chờ bao lâu rồi chỉ con tiếp theo (bóng vỡ / dịch chỗ)")]
    [SerializeField] float nextStepDelay = 0.6f;

    [Header("--- UI ---")]
    [Tooltip("CanvasGroup của panel (fade in / out)")]
    [SerializeField] CanvasGroup canvasGroup;
    [Tooltip("Image lớp tối có gắn TutorialHole (sprite TutorialHole)")]
    [SerializeField] TutorialHole hole;
    [Tooltip("Lỗ rộng hơn bóng bao nhiêu lần")]
    [SerializeField] float holePadding = 1.2f;
    [Tooltip("Bàn tay chỉ")]
    [SerializeField] RectTransform hand;
    [Tooltip("Lệch bàn tay so với con mèo (đầu ngón tay chạm vào mèo)")]
    [SerializeField] Vector2 handOffset = new Vector2(40f, -50f);
    [Tooltip("Khung chữ hướng dẫn - đặt phía trên lỗ")]
    [SerializeField] RectTransform messageBox;
    [SerializeField] Text messageText;
    [Tooltip("Khoảng cách từ mép trên lỗ tới khung chữ")]
    [SerializeField] float messageOffset = 40f;

    [Header("--- ANIMATION ---")]
    [SerializeField] float fadeDuration = 0.25f;
    [Tooltip("Bàn tay nhấn xuống (scale)")]
    [SerializeField] float handTapScale = 0.85f;
    [SerializeField] float handTapDuration = 0.35f;

    Cat targetCat;
    int tappedCount;
    bool isRunning;

    Vector3 handScale = Vector3.one;
    Sequence handSequence;
    Coroutine stepCoroutine;

    RectTransform rectTransform;
    Canvas canvas;

    #endregion


    #region PROPERTIES

    public bool IsRunning => isRunning;
    public static bool IsDone => PlayerPrefs.GetInt(DONE_KEY, 0) == 1;

    #endregion


    #region UNITY METHODS

    private void Awake()
    {
        rectTransform = (RectTransform)transform;
        canvas = GetComponentInParent<Canvas>();
        if (canvas != null)
            canvas = canvas.rootCanvas;

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (hand != null)
            handScale = hand.localScale;

        DisableBlockingRaycasts();
    }

    /// <summary>
    /// Mọi hình / chữ trong panel (trừ lớp tối có lỗ) không được chặn bấm,
    /// nếu không bàn tay nằm đè lên mèo sẽ chặn cú bấm vào mèo.
    /// </summary>
    void DisableBlockingRaycasts()
    {
        foreach (Graphic graphic in GetComponentsInChildren<Graphic>(true))
        {
            if (hole != null && graphic.gameObject == hole.gameObject)
                continue;

            graphic.raycastTarget = false;
        }
    }

    private void LateUpdate()
    {
        if (!isRunning || targetCat == null)
            return;

        FollowTarget();
    }

    private void OnDisable()
    {
        StopHandAnimation();
        UnsubscribeTarget();

        if (stepCoroutine != null)
        {
            StopCoroutine(stepCoroutine);
            stepCoroutine = null;
        }

        isRunning = false;
    }

    #endregion


    #region TUTORIAL METHODS

    /// <summary>
    /// GameManager gọi sau mỗi lần load level: đúng level tutorial và chưa làm thì bắt đầu.
    /// </summary>
    public void TryStartTutorial(int level)
    {
        if (level != tutorialLevel || IsDone || isRunning)
        {
            if (isRunning && level != tutorialLevel)
                StopTutorial(false);

            return;
        }

        gameObject.SetActive(true);
        SetVisible(false, true);

        isRunning = true;
        tappedCount = 0;
        stepCoroutine = StartCoroutine(NextStepRoutine(true));
    }

    IEnumerator NextStepRoutine(bool isFirstStep)
    {
        SetVisible(false, false);

        if (isFirstStep)
        {
            // Chờ bóng hiện xong
            while (GameManager.Instance == null || GameManager.Instance.IsSpawningBubbles)
                yield return null;

            yield return new WaitForSecondsRealtime(startDelay);
        }
        else
            yield return new WaitForSecondsRealtime(nextStepDelay);

        stepCoroutine = null;

        targetCat = FindTargetCat();
        if (targetCat == null)
        {
            // Không còn mèo phù hợp thì kết thúc luôn
            StopTutorial(true);
            yield break;
        }

        targetCat.OnClicked += OnTargetCatClicked;

        if (messageText != null)
            messageText.text = MultiLanguageManager.Translate("tutorial.tap_cat", "Tap the cat to collect");

        FollowTarget();
        SetVisible(true, false);
        PlayHandAnimation();
    }

    void OnTargetCatClicked(Cat cat)
    {
        UnsubscribeTarget();
        StopHandAnimation();

        tappedCount++;

        if (tappedCount >= tapCount)
        {
            StopTutorial(true);
            return;
        }

        stepCoroutine = StartCoroutine(NextStepRoutine(false));
    }

    /// <summary>
    /// Kết thúc tutorial. completed = true thì lưu lại, lần sau không hiện nữa.
    /// </summary>
    public void StopTutorial(bool completed)
    {
        UnsubscribeTarget();
        StopHandAnimation();

        if (stepCoroutine != null)
        {
            StopCoroutine(stepCoroutine);
            stepCoroutine = null;
        }

        isRunning = false;

        if (completed)
        {
            PlayerPrefs.SetInt(DONE_KEY, 1);
            PlayerPrefs.Save();
        }

        SetVisible(false, false, () => gameObject.SetActive(false));
    }

    /// <summary>
    /// Mèo cùng loại với ổ đang mở chưa đầy (bay vào ổ), không có thì con mèo bấm được bất kỳ.
    /// </summary>
    Cat FindTargetCat()
    {
        GameManager gameManager = GameManager.Instance;

        foreach (CatBed bed in gameManager.catBeds)
        {
            if (bed == null || !bed.IsUnlocked || bed.CatID == CatBed.NO_CAT || bed.IsFull)
                continue;

            var cats = gameManager.GetCatsInBubbles(int.MaxValue, bed.CatID, 1);
            if (cats.Count > 0)
                return cats[0];
        }

        var anyCats = gameManager.GetCatsInBubbles(int.MaxValue, -1, 1);
        return anyCats.Count > 0 ? anyCats[0] : null;
    }

    void UnsubscribeTarget()
    {
        if (targetCat != null)
            targetCat.OnClicked -= OnTargetCatClicked;

        targetCat = null;
    }

    #endregion


    #region POSITION METHODS

    /// <summary>
    /// Lỗ tròn ôm bóng chứa con mèo, bàn tay chỉ vào mèo, khung chữ phía trên lỗ (bóng có di chuyển vẫn đi theo).
    /// </summary>
    void FollowTarget()
    {
        CatBubble bubble = targetCat.Bubble;
        Transform bubbleTransform = bubble != null ? bubble.transform : targetCat.transform;

        Vector2 bubbleCenter = WorldToLocal(bubbleTransform.position);
        float bubbleRadius = bubble != null
            ? Vector2.Distance(bubbleCenter, WorldToLocal(bubbleTransform.TransformPoint(Vector3.right * bubble.Radius)))
            : 100f;

        float holeDiameter = bubbleRadius * 2f * holePadding;

        if (hole != null)
        {
            RectTransform holeRect = (RectTransform)hole.transform;
            float size = holeDiameter / Mathf.Max(0.001f, hole.HoleRatio);

            holeRect.anchoredPosition = bubbleCenter;
            holeRect.sizeDelta = new Vector2(size, size);
        }

        if (hand != null)
            hand.anchoredPosition = WorldToLocal(targetCat.transform.position) + handOffset;

        if (messageBox != null)
            messageBox.anchoredPosition = new Vector2(messageBox.anchoredPosition.x, bubbleCenter.y + holeDiameter * 0.5f + messageOffset);
    }

    // Vị trí world (canvas màn chơi) -> vị trí local trong panel tutorial (canvas popup)
    Vector2 WorldToLocal(Vector3 worldPosition)
    {
        Canvas gameplayCanvas = targetCat != null ? targetCat.GetComponentInParent<Canvas>() : null;
        if (gameplayCanvas != null)
            gameplayCanvas = gameplayCanvas.rootCanvas;

        Camera worldCamera = gameplayCanvas != null && gameplayCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? gameplayCanvas.worldCamera
            : null;
        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(worldCamera, worldPosition);

        Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, uiCamera, out Vector2 localPoint);

        return localPoint;
    }

    #endregion


    #region ANIMATION METHODS

    void PlayHandAnimation()
    {
        StopHandAnimation();

        if (hand == null)
            return;

        hand.gameObject.SetActive(true);
        hand.localScale = handScale;

        // Nhấn xuống - nhả ra liên tục
        handSequence = DOTween.Sequence().SetUpdate(true).SetTarget(hand).SetLoops(-1);
        handSequence.Append(hand.DOScale(handScale * handTapScale, handTapDuration).SetEase(Ease.InOutSine));
        handSequence.Append(hand.DOScale(handScale, handTapDuration).SetEase(Ease.InOutSine));
        handSequence.AppendInterval(0.2f);
    }

    void StopHandAnimation()
    {
        handSequence?.Kill();
        handSequence = null;

        if (hand != null)
            hand.localScale = handScale;
    }

    void SetVisible(bool visible, bool instant, System.Action onComplete = null)
    {
        if (canvasGroup == null)
        {
            onComplete?.Invoke();
            return;
        }

        canvasGroup.DOKill();

        // Ẩn giữa 2 bước thì không chặn bấm (bóng đang vỡ / mèo đang bay)
        canvasGroup.blocksRaycasts = visible;
        canvasGroup.interactable = visible;

        if (instant || fadeDuration <= 0f)
        {
            canvasGroup.alpha = visible ? 1f : 0f;
            onComplete?.Invoke();
            return;
        }

        canvasGroup.DOFade(visible ? 1f : 0f, fadeDuration)
            .SetUpdate(true)
            .SetTarget(canvasGroup)
            .OnComplete(() => onComplete?.Invoke());
    }

    #endregion


    #region TEST METHODS

    [ContextMenu("Test/Reset Tutorial")]
    public void TestResetTutorial()
    {
        PlayerPrefs.DeleteKey(DONE_KEY);
        PlayerPrefs.Save();
        Debug.Log("[TutorialPanel] Test: đã reset, load lại level 1 để xem tutorial");
    }

    #endregion
}