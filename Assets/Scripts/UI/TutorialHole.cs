using UnityEngine;

/// <summary>
/// Gắn lên Image lớp tối của tutorial (sprite TutorialHole: nền đen, lỗ tròn ở giữa).
/// Chặn bấm ở mọi chỗ, trừ trong lỗ tròn để người chơi bấm được đúng con mèo được chỉ.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class TutorialHole : MonoBehaviour, ICanvasRaycastFilter
{
    #region VARIABLES

    [Tooltip("Đường kính lỗ / kích thước sprite (sprite TutorialHole 1024px, lỗ 64px = 0.0625)")]
    [SerializeField] float holeRatio = 0.0625f;

    RectTransform rectTransform;

    #endregion


    #region PROPERTIES

    public float HoleRatio => holeRatio;

    #endregion


    #region UNITY METHODS

    private void Awake()
    {
        rectTransform = (RectTransform)transform;
    }

    #endregion


    #region RAYCAST METHODS

    /// <summary>
    /// true = chặn bấm (ngoài lỗ), false = cho bấm xuyên xuống màn chơi (trong lỗ).
    /// </summary>
    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        if (rectTransform == null)
            rectTransform = (RectTransform)transform;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out Vector2 localPoint))
            return true;

        float holeRadius = rectTransform.rect.width * holeRatio * 0.5f;
        Vector2 center = rectTransform.rect.center;

        return (localPoint - center).sqrMagnitude > holeRadius * holeRadius;
    }

    #endregion
}
