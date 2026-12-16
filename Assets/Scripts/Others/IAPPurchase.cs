using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Purchasing;
using UnityEngine.UI;

/// <summary>
/// Gắn lên nút mua 1 gói IAP: hiện giá theo tiền tệ máy (store chưa sẵn sàng thì hiện giá USD dự phòng),
/// bấm thì gọi IAPManager mua, khóa nút trong lúc chờ store.
/// Xu / power-up do IAPManager cộng, nút chỉ gọi onPurchaseSuccess để chạy hiệu ứng.
/// Gói 1 lần (Starter Pack) mua xong thì tự ẩn (hideWhenPurchased).
/// </summary>
public class IAPPurchase : MonoBehaviour
{
    #region VARIABLES

    [Header("--- PRODUCT DATA ---")]
    [Tooltip("Product ID, VD: starter_pack, buy_coin_1000, buy_power_up_pack_3 (xem các hằng số trong IAPManager)")]
    public string productId;
    [Tooltip("Giá USD hiện tạm khi store chưa trả về giá thật (VD trong Editor)")]
    public float priceInUsd = 0.99f;
    public Text priceText;

    [Header("--- BUTTON ---")]
    [Tooltip("Nút mua - khóa lại trong lúc chờ store (để trống thì lấy Button trên object này)")]
    [SerializeField] Button buyButton;
    [Tooltip("Gói chỉ mua 1 lần: mua rồi thì ẩn object (hideTarget, để trống thì ẩn chính object này)")]
    [SerializeField] bool hideWhenPurchased;
    [SerializeField] GameObject hideTarget;

    [Header("--- EVENTS ---")]
    [Tooltip("Mua thành công (đã cộng thưởng): chạy hiệu ứng xu bay, đóng panel...")]
    [SerializeField] UnityEvent onPurchaseSuccess;
    [Tooltip("Mua lỗi / người chơi hủy")]
    [SerializeField] UnityEvent onPurchaseFailed;

    bool isWaiting;     // đang chờ store trả kết quả

    #endregion


    #region UNITY METHODS

    private void Awake()
    {
        if (buyButton == null)
            buyButton = GetComponent<Button>();
    }

    private void OnEnable()
    {
        IAPManager.OnStoreInitialized += CheckProduct;
        IAPManager.OnPurchaseCompleted += OnAnyPurchaseCompleted;
        CheckProduct();
    }

    private void OnDisable()
    {
        IAPManager.OnStoreInitialized -= CheckProduct;
        IAPManager.OnPurchaseCompleted -= OnAnyPurchaseCompleted;
    }

    #endregion


    #region PRODUCT METHODS

    /// <summary>
    /// Cập nhật giá + trạng thái nút (ẩn nếu gói 1 lần đã mua).
    /// </summary>
    public void CheckProduct()
    {
        IAPManager iap = IAPManager.Instance;

        if (iap != null && hideWhenPurchased && iap.IsOneTimePurchased(productId))
        {
            (hideTarget != null ? hideTarget : gameObject).SetActive(false);
            return;
        }

        string localizedPrice = iap != null ? iap.GetLocalizedPrice(productId) : null;

        if (priceText != null)
            priceText.text = !string.IsNullOrEmpty(localizedPrice) ? localizedPrice : "$" + priceInUsd.ToString("0.00");

        if (buyButton != null)
            buyButton.interactable = !isWaiting;
    }

    #endregion


    #region PURCHASE METHODS

    /// <summary>
    /// Gán vào OnClick của nút mua.
    /// </summary>
    public void BuyButtonPress()
    {
        if (isWaiting)
            return;

        if (IAPManager.Instance == null)
        {
            Debug.LogError("[IAP] IAPManager is null.");
            return;
        }

        isWaiting = true;

        if (buyButton != null)
            buyButton.interactable = false;

        IAPManager.Instance.PurchaseButtonClick(productId, OnPurchaseSuccessful, OnPurchaseFailed);
    }

    void OnPurchaseSuccessful(PurchaseEventArgs args)
    {
        isWaiting = false;

        if (this == null)
            return;

        CheckProduct();
        onPurchaseSuccess?.Invoke();
    }

    void OnPurchaseFailed(Product product, PurchaseFailureReason reason)
    {
        isWaiting = false;

        if (this == null)
            return;

        CheckProduct();
        onPurchaseFailed?.Invoke();
    }

    // Gói 1 lần mua ở chỗ khác (VD Starter Pack trong Shop) thì nút này cũng ẩn theo
    void OnAnyPurchaseCompleted(string purchasedId, IAPReward reward)
    {
        if (purchasedId == productId)
            CheckProduct();
    }

    #endregion
}
