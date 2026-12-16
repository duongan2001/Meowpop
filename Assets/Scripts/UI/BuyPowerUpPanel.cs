using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Panel mua power-up: mở khi bấm nút power-up đã hết lượt.
/// Mua bằng xu hoặc nhận qua quảng cáo thưởng (Claim). Gán OnClick các nút trong Editor.
/// </summary>
public class BuyPowerUpPanel : PanelBaseUIController
{
    #region VARIABLES

    [Header("--- POWER-UP UI ---")]
    [Tooltip("Power-up Name")]
    [SerializeField] Text powerUpNameText;
    [Tooltip("Power-up Icon")]
    [SerializeField] Image powerUpIcon;
    [Tooltip("Text \"+1\" trên icon - số lượt nhận được")]
    [SerializeField] Text amountText;
    [Tooltip("Power-up Des")]
    [SerializeField] Text powerUpDescriptionText;

    [Header("--- BUTTONS ---")]
    [Tooltip("Nút mua bằng xu")]
    [SerializeField] Button coinButton;
    [Tooltip("Text giá trên nút xu (VD: 1000)")]
    [SerializeField] Text priceText;
    [Tooltip("Nút Claim (xem quảng cáo)")]
    [SerializeField] Button claimButton;
    [Tooltip("Nút X (đóng) - khóa lại trong lúc xem quảng cáo, để trống cũng được")]
    [SerializeField] Button closeButton;

    [Header("--- CLAIM BUTTON PULSE ---")]
    [Tooltip("Nút Claim (quảng cáo) phóng to / thu nhỏ liên tục tới scale này (so với scale gốc)")]
    [SerializeField] float claimPulseScale = 1.1f;
    [Tooltip("Thời gian 1 lần phóng to (thu nhỏ lại cũng bằng thời gian này)")]
    [SerializeField] float claimPulseDuration = 0.5f;

    [Header("--- VFX ---")]
    [SerializeField] ParticleSystem sparkleVfx;

    PowerUpType currentType;
    bool hasPowerUp;
    bool isWatchingAd;          // đang xem quảng cáo để nhận power-up

    Vector3 claimButtonScale = Vector3.one;
    Tween claimPulseTween;

    #endregion


    #region PROPERTIES

    public PowerUpType CurrentType => currentType;

    #endregion


    #region UNITY METHODS

    protected override void Awake()
    {
        base.Awake();

        if (claimButton != null)
            claimButtonScale = claimButton.transform.localScale;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        StopVfx();
        StopClaimPulse();
    }

    #endregion


    #region PANEL METHODS

    /// <summary>
    /// PowerUpManager gọi: load thông tin power-up cần mua rồi hiện panel.
    /// </summary>
    public void ShowBuyPowerUp(PowerUpType type)
    {
        PowerUpData data = PowerUpManager.Instance != null ? PowerUpManager.Instance.GetPowerUpData(type) : null;

        if (data == null)
        {
            Debug.LogWarning($"[BuyPowerUpPanel] Chưa cấu hình PowerUpData cho {type}");
            return;
        }

        currentType = type;
        hasPowerUp = true;
        isWatchingAd = false;

        if (powerUpNameText != null)
            powerUpNameText.text = MultiLanguageManager.Translate($"powerup.{type}.title", data.title);

        // Không có icon thì giữ ảnh mặc định đang đặt sẵn trong panel
        if (powerUpIcon != null && data.icon != null)
            powerUpIcon.sprite = data.icon;

        if (amountText != null)
            amountText.text = $"+{data.buyAmount}";

        if (powerUpDescriptionText != null)
            powerUpDescriptionText.text = MultiLanguageManager.Translate($"powerup.{type}.description", data.description);

        if (priceText != null)
            priceText.text = data.coinPrice.ToString();

        SetButtonsInteractable(true);
        ShowDelay();
    }

    public override void Show()
    {
        base.Show();
        PlayVfx();
        StartClaimPulse();
    }

    public override void Hide()
    {
        hasPowerUp = false;
        SetButtonsInteractable(false);
        StopVfx();
        StopClaimPulse();
        base.Hide();
    }

    #endregion


    #region BUTTON METHODS

    /// <summary>
    /// Gán vào OnClick của nút xu: đủ xu thì mua, đóng panel rồi icon rơi vào nút power-up.
    /// </summary>
    public void OnBuyWithCoinButtonClick()
    {
        if (!hasPowerUp || isWatchingAd || PowerUpManager.Instance == null)
            return;

        if (!PowerUpManager.Instance.CanAfford(currentType))
        {
            GameManager.Instance.OpenBuyCoinPanel();
            return;
        }

        PowerUpType type = currentType;

        // Đóng panel trước để thấy hiệu ứng icon rơi vào nút
        Hide();
        PowerUpManager.Instance.TryBuyPowerUp(type);
    }

    /// <summary>
    /// Gán vào OnClick của nút Claim: xem đủ quảng cáo thưởng thì nhận lượt power-up.
    /// </summary>
    public void OnClaimButtonClick()
    {
        if (!hasPowerUp || isWatchingAd || PowerUpManager.Instance == null)
            return;

        MaxAdManager adManager = MaxAdManager.Instance;

        if (adManager == null)
        {
            Debug.LogWarning("[BuyPowerUpPanel] Chưa có MaxAdManager trong scene");
            OnAdNotAvailable();
            return;
        }

        isWatchingAd = true;
        SetButtonsInteractable(false);
        StopClaimPulse();

        bool isShowing = adManager.ShowRewarded(OnAdRewarded, OnAdClosed);

        if (!isShowing)
        {
            isWatchingAd = false;
            OnAdNotAvailable();
        }
    }

    /// <summary>
    /// Gán vào OnClick của nút X (đóng). Đang xem quảng cáo thì không cho đóng.
    /// </summary>
    public void OnCloseButtonClick()
    {
        if (isWatchingAd)
            return;

        Hide();
    }

    #endregion


    #region REWARDED AD METHODS

    // Xem đủ quảng cáo (gọi sau khi quảng cáo đóng): đóng panel, icon rơi vào nút power-up
    void OnAdRewarded()
    {
        isWatchingAd = false;

        if (!hasPowerUp || PowerUpManager.Instance == null)
            return;

        PowerUpType type = currentType;
        PowerUpData data = PowerUpManager.Instance.GetPowerUpData(type);

        Hide();
        PowerUpManager.Instance.AddPowerUp(type, data != null ? data.buyAmount : 1, true);
    }

    // Quảng cáo đóng (gọi sau OnAdRewarded nếu có thưởng). Không xem đủ thì mở lại các nút
    void OnAdClosed()
    {
        if (!isWatchingAd)
            return;

        isWatchingAd = false;

        if (hasPowerUp && gameObject.activeInHierarchy)
        {
            SetButtonsInteractable(true);
            StartClaimPulse();
        }
    }

    // Chưa có quảng cáo: mở lại các nút, nút Claim lắc nhẹ báo hiệu
    void OnAdNotAvailable()
    {
        SetButtonsInteractable(true);

        if (claimButton == null)
            return;

        StopClaimPulse();

        // Lắc xong thì zoom lại như cũ
        Transform buttonTransform = claimButton.transform;
        buttonTransform.DOKill(true);
        buttonTransform.localScale = claimButtonScale;
        buttonTransform.DOShakePosition(0.3f, new Vector3(15f, 0f, 0f), 20, 0f)
            .SetUpdate(true)
            .OnComplete(StartClaimPulse);
    }

    /// <summary>
    /// Nút Claim phóng to / thu nhỏ liên tục khi chưa nhận (không chạy khi đang xem quảng cáo / panel đóng).
    /// </summary>
    void StartClaimPulse()
    {
        if (claimButton == null || !hasPowerUp || isWatchingAd || !gameObject.activeInHierarchy)
            return;

        StopClaimPulse();

        Transform buttonTransform = claimButton.transform;
        buttonTransform.localScale = claimButtonScale;

        claimPulseTween = buttonTransform.DOScale(claimButtonScale * claimPulseScale, claimPulseDuration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetUpdate(true);
    }

    void StopClaimPulse()
    {
        if (claimPulseTween == null)
            return;

        claimPulseTween.Kill();
        claimPulseTween = null;

        if (claimButton != null)
            claimButton.transform.localScale = claimButtonScale;
    }

    #endregion


    #region VFX METHODS

    void PlayVfx()
    {
        if (sparkleVfx == null)
            return;

        sparkleVfx.gameObject.SetActive(true);
        sparkleVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        sparkleVfx.Play(true);
    }

    void StopVfx()
    {
        if (sparkleVfx == null)
            return;

        sparkleVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    #endregion


    #region HELPER METHODS

    // Khóa nút khi đang đóng panel / xem quảng cáo, tránh bấm 2 lần
    void SetButtonsInteractable(bool interactable)
    {
        if (coinButton != null)
            coinButton.interactable = interactable;

        if (claimButton != null)
            claimButton.interactable = interactable;

        if (closeButton != null)
            closeButton.interactable = interactable;
    }

    #endregion
}