using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.UI;

/// <summary>
/// Panel VIP (Subscription): toggle "Enable yearly VIP" chọn gói năm (trả phí ngay) hoặc gói tuần (dùng thử 3 ngày).
/// Đổi gói thì đổi các text: tên gói, dùng thử, giá, điều khoản gia hạn, chữ trên nút Continue.
/// Mua xong: đóng panel, ẩn nút VIP trong Panel - Options. Gán OnClick các nút trong Editor.
/// </summary>
public class SubscriptionPanel : PanelBaseUIController
{
    #region VARIABLES

    [Header("--- TEXTS (đổi theo gói) ---")]
    [Tooltip("Sub Pack Name Text - VD: Gói năm - thanh toán ngay / Gói tuần - dùng thử 3 ngày")]
    [SerializeField] Text packNameText;
    [Tooltip("Free Trial Des Text - VD: Không có bản dùng thử miễn phí / Miễn phí 3 ngày đầu")]
    [SerializeField] Text freeTrialText;
    [Tooltip("Price Des Text - VD: Tiếp tục với giá / Sau đó chỉ")]
    [SerializeField] Text priceDesText;
    [Tooltip("Price Text - VD: $39.99 / năm")]
    [SerializeField] Text priceText;
    [Tooltip("Extend Pack Des Text - điều khoản thanh toán / gia hạn")]
    [SerializeField] Text extendDesText;
    [Tooltip("(Không bắt buộc) Text trên Button - Continue: Continue / Start free trial")]
    [SerializeField] Text continueButtonText;

    [Header("--- FALLBACK PRICE (USD) ---")]
    [Tooltip("Giá hiện tạm khi store chưa trả về giá thật")]
    [SerializeField] float yearlyPriceUsd = 39.99f;
    [SerializeField] float weeklyPriceUsd = 2.99f;
    [Tooltip("Số ngày dùng thử của gói tuần (phải khớp với offer cài trên store)")]
    [SerializeField] int weeklyTrialDays = 3;

    [Header("--- TOGGLE (Enable yearly VIP) ---")]
    [Tooltip("Toggle Image - đổi sprite bật / tắt")]
    [SerializeField] Image toggleImage;
    [SerializeField] Sprite toggleOnSprite;
    [SerializeField] Sprite toggleOffSprite;
    [Tooltip("Mở panel thì mặc định chọn gói năm")]
    [SerializeField] bool yearlyByDefault = true;

    [Header("--- BUTTONS ---")]
    [Tooltip("Button - Continue")]
    [SerializeField] Button continueButton;
    [Tooltip("Button - Close (dấu X)")]
    [SerializeField] Button closeButton;
    [Tooltip("(Không bắt buộc) Nút bấm của Toggle Area")]
    [SerializeField] Button toggleButton;

    [Header("--- AUTO SHOW ---")]
    [Tooltip("Mở game, loading xong thì tự hiện panel (1 lần mỗi lần mở game, VIP thì không hiện)")]
    [SerializeField] bool autoShowOnStart = true;
    [Tooltip("Level tối thiểu để tự hiện (level 1 đang có tutorial)")]
    [SerializeField] int autoShowMinLevel = 2;
    [Tooltip("Chờ thêm bao lâu sau khi vào game rồi mới hiện (giây)")]
    [SerializeField] float autoShowDelay = 0.3f;

    [Header("--- CONTINUE BUTTON PULSE ---")]
    [SerializeField] float continuePulseScale = 1.06f;
    [SerializeField] float continuePulseDuration = 0.5f;

    bool isYearly;
    bool isPurchasing;
    bool bannerHidden;

    static bool hasAutoShownThisSession;    // mỗi lần mở game chỉ tự hiện 1 lần (không hiện lại khi đổi scene)

    /// <summary>
    /// Đang chờ tự hiện lúc vào game. Daily Bonus / Starter Pack chờ panel này hiện + đóng xong mới tự hiện.
    /// </summary>
    public static bool IsAutoShowPending { get; private set; }

    Vector3 continueButtonScale = Vector3.one;
    Tween continuePulseTween;

    #endregion


    #region PROPERTIES

    string SelectedProductId => isYearly ? IAPManager.SUB_YEARLY : IAPManager.SUB_WEEKLY;

    #endregion


    #region UNITY METHODS

    protected override void Awake()
    {
        base.Awake();

        if (continueButton != null)
            continueButtonScale = continueButton.transform.localScale;
    }

    void OnEnable()
    {
        IAPManager.OnStoreInitialized += RefreshTexts;
    }

    protected override void OnDisable()
    {
        base.OnDisable();

        IAPManager.OnStoreInitialized -= RefreshTexts;
        StopContinuePulse();
        SetBannerHidden(false);
    }

    #endregion


    #region PANEL METHODS

    /// <summary>
    /// Gán vào OnClick của nút VIP trong Panel - Options. Đã là VIP thì không mở.
    /// </summary>
    public void ShowSubscription()
    {
        if (IAPManager.Instance != null && IAPManager.Instance.IsVip)
            return;

        isPurchasing = false;
        isYearly = yearlyByDefault;

        RefreshToggle();
        RefreshTexts();
        SetButtonsInteractable(true);

        SetBannerHidden(true);
        ShowDelay();
    }

    /// <summary>
    /// GameManager chạy lúc vào game (sau khi loading xong): chờ App Open, popup thử thách, tutorial xong rồi hiện.
    /// </summary>
    public IEnumerator AutoShowRoutine()
    {
        if (!autoShowOnStart || hasAutoShownThisSession || !CanAutoShow())
            yield break;

        hasAutoShownThisSession = true;
        IsAutoShowPending = true;

        // Chờ 1 frame để MaxAdManager kịp bắt đầu chờ App Open của lần vào game
        yield return null;

        while (true)
        {
            if (!CanAutoShow())
            {
                IsAutoShowPending = false;
                yield break;
            }

            if (!IsBlockedForAutoShow())
            {
                yield return new WaitForSecondsRealtime(autoShowDelay);

                if (!IsBlockedForAutoShow())
                    break;
            }

            yield return null;
        }

        ShowSubscription();
        IsAutoShowPending = false;
    }

    bool CanAutoShow()
    {
        if (IAPManager.Instance != null && IAPManager.Instance.IsVip)
            return false;

        return GameManager.Instance == null || GameManager.Instance.PlayingLevelNumber >= autoShowMinLevel;
    }

    bool IsBlockedForAutoShow()
    {
        if (PanelBaseUIController.HasOpenPanel)
            return true;

        if (ChallengeManager.Instance != null && ChallengeManager.Instance.HasPendingIntro)
            return true;

        MaxAdManager ads = MaxAdManager.Instance;
        return ads != null && (ads.IsFullScreenAdShowing || ads.IsStartAppOpenPending);
    }

    public override void Show()
    {
        base.Show();
        StartContinuePulse();
    }

    public override void Hide()
    {
        SetButtonsInteractable(false);
        SetBannerHidden(false);
        base.Hide();
    }

    // Mở panel thì ẩn banner, đóng panel thì hiện lại
    void SetBannerHidden(bool hidden)
    {
        if (bannerHidden == hidden)
            return;

        bannerHidden = hidden;

        if (MaxAdManager.Instance != null)
            MaxAdManager.Instance.SetBannerSuppressed(hidden);
    }

    #endregion


    #region BUTTON METHODS

    /// <summary>
    /// Gán vào OnClick của nút trong Toggle Area: bật = gói năm, tắt = gói tuần (dùng thử).
    /// </summary>
    public void OnToggleClick()
    {
        if (isPurchasing)
            return;

        isYearly = !isYearly;

        RefreshToggle();
        RefreshTexts();

        if (toggleImage != null)
        {
            Transform toggleTransform = toggleImage.transform;
            toggleTransform.DOKill(true);
            toggleTransform.DOPunchScale(Vector3.one * 0.1f, 0.2f, 1).SetUpdate(true);
        }
    }

    /// <summary>
    /// Gán vào OnClick của Button - Continue: mua gói đang chọn.
    /// </summary>
    public void OnContinueButtonClick()
    {
        if (isPurchasing || IAPManager.Instance == null)
            return;

        isPurchasing = true;
        SetButtonsInteractable(false);

        IAPManager.Instance.PurchaseButtonClick(SelectedProductId, OnPurchaseSuccessful, OnPurchaseFailed);
    }

    /// <summary>
    /// Gán vào OnClick của Button - Close. Đang chờ store thì không cho đóng.
    /// </summary>
    public void OnCloseButtonClick()
    {
        if (isPurchasing)
            return;

        Hide();
    }

    // Đã thành VIP: đóng panel, ẩn nút VIP trong Options
    void OnPurchaseSuccessful(PurchaseEventArgs args)
    {
        isPurchasing = false;

        if (this == null)
            return;

        SoundManager.Play(SoundGroup.UI, SoundNames.CLAIM_COIN);
        Hide();

        if (GameManager.Instance != null)
            GameManager.Instance.RefreshOptionButtons();
    }

    void OnPurchaseFailed(Product product, PurchaseFailureReason reason)
    {
        isPurchasing = false;

        if (this == null || !gameObject.activeInHierarchy)
            return;

        SetButtonsInteractable(true);
    }

    #endregion


    #region REFRESH METHODS

    void RefreshToggle()
    {
        if (toggleImage == null)
            return;

        Sprite sprite = isYearly ? toggleOnSprite : toggleOffSprite;
        if (sprite != null)
            toggleImage.sprite = sprite;
    }

    /// <summary>
    /// Đổi nội dung theo gói: năm (trả phí ngay, không dùng thử) / tuần (dùng thử weeklyTrialDays ngày).
    /// </summary>
    void RefreshTexts()
    {
        string price = GetPrice(SelectedProductId, isYearly ? yearlyPriceUsd : weeklyPriceUsd);
        string storeName = Application.platform == RuntimePlatform.IPhonePlayer ? "App Store" : "Google Play";

        if (isYearly)
        {
            SetText(packNameText, MultiLanguageManager.Translate("sub.yearly.name", "Yearly plan - pay now"));
            SetText(freeTrialText, MultiLanguageManager.Translate("sub.yearly.trial", "No free trial"));
            SetText(priceDesText, MultiLanguageManager.Translate("sub.yearly.price_des", "Continue for"));
            SetText(priceText, MultiLanguageManager.TranslateFormat("sub.price_year", "{0} / year", price));
            SetText(extendDesText, MultiLanguageManager.TranslateFormat("sub.yearly.extend",
                "You will be charged immediately after confirming. Auto-renews yearly until canceled on {0}.", storeName));
            SetText(continueButtonText, MultiLanguageManager.Translate("sub.continue", "Continue"));
        }
        else
        {
            SetText(packNameText, MultiLanguageManager.TranslateFormat("sub.weekly.name", "Weekly plan - {0}-day free trial", weeklyTrialDays));
            SetText(freeTrialText, MultiLanguageManager.TranslateFormat("sub.weekly.trial", "Free for the first {0} days", weeklyTrialDays));
            SetText(priceDesText, MultiLanguageManager.Translate("sub.weekly.price_des", "Then only"));
            SetText(priceText, MultiLanguageManager.TranslateFormat("sub.price_week", "{0} / week", price));
            SetText(extendDesText, MultiLanguageManager.TranslateFormat("sub.weekly.extend",
                "No charge during the {0}-day trial. Auto-renews weekly after the trial until canceled on {1}.", weeklyTrialDays, storeName));
            SetText(continueButtonText, MultiLanguageManager.Translate("sub.start_trial", "Start free trial"));
        }
    }

    // Giá thật theo tiền tệ máy, store chưa sẵn sàng thì giá USD dự phòng
    string GetPrice(string productId, float fallbackUsd)
    {
        string localizedPrice = IAPManager.Instance != null ? IAPManager.Instance.GetLocalizedPrice(productId) : null;
        return !string.IsNullOrEmpty(localizedPrice) ? localizedPrice : "$" + fallbackUsd.ToString("0.00");
    }

    void SetText(Text text, string value)
    {
        if (text != null)
            text.text = value;
    }

    void SetButtonsInteractable(bool interactable)
    {
        if (continueButton != null)
            continueButton.interactable = interactable;

        if (closeButton != null)
            closeButton.interactable = interactable;

        if (toggleButton != null)
            toggleButton.interactable = interactable;

        if (interactable)
            StartContinuePulse();
        else
            StopContinuePulse();
    }

    #endregion


    #region ANIMATION METHODS

    void StartContinuePulse()
    {
        if (continueButton == null || isPurchasing || !gameObject.activeInHierarchy)
            return;

        StopContinuePulse();

        Transform buttonTransform = continueButton.transform;
        buttonTransform.localScale = continueButtonScale;

        continuePulseTween = buttonTransform.DOScale(continueButtonScale * continuePulseScale, continuePulseDuration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetUpdate(true);
    }

    void StopContinuePulse()
    {
        if (continuePulseTween == null)
            return;

        continuePulseTween.Kill();
        continuePulseTween = null;

        if (continueButton != null)
            continueButton.transform.localScale = continueButtonScale;
    }

    #endregion


    #region TEST METHODS

    [ContextMenu("Test/Show Panel")]
    public void TestShowPanel()
    {
        if (!Application.isPlaying)
            return;

        isPurchasing = false;
        isYearly = yearlyByDefault;
        RefreshToggle();
        RefreshTexts();
        SetButtonsInteractable(true);
        SetBannerHidden(true);
        ShowDelay();
    }

    #endregion
}