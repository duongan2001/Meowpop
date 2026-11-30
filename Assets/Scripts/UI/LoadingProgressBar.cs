using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// Thanh loading dùng Image kiểu Sliced (giữ bo tròn 2 đầu) thay cho Filled:
/// đổi độ dài thanh bằng cách kéo mép phải của RectTransform, không đổi Image Type.
/// Gắn vào Loading Progress Value Image. Bật autoLoadScene thì tự load scene game và chạy thanh theo tiến trình.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class LoadingProgressBar : MonoBehaviour
{
    #region VARIABLES

    [Header("--- BAR ---")]
    [Tooltip("Độ dài nhỏ nhất của thanh (để 2 đầu bo tròn không bị bóp méo). Để 0 thì lấy bằng chiều cao thanh")]
    [SerializeField] float minWidth = 0f;
    [Tooltip("Chỉ dùng khi tự gọi SetProgress từ script khác: tốc độ thanh chạy đuổi theo giá trị mới")]
    [SerializeField] float fillSpeed = 3f;

    [Header("--- LOAD SCENE ---")]
    [Tooltip("Tự load scene game khi vào scene Loading")]
    [SerializeField] bool autoLoadScene = true;
    [Tooltip("Tên scene cần load (phải có trong Build Settings)")]
    [SerializeField] string sceneName = "Gameplay";
    [Tooltip("Thanh chạy đều từ 0 tới đầy trong đúng số giây này, đầy thì chuyển scene")]
    [FormerlySerializedAs("minLoadDuration")]
    [SerializeField] float loadDuration = 5f;

    RectTransform barRect;
    RectTransform parentRect;
    float leftPadding;      // khoảng cách mép trái thanh tới mép trái nền (Left)
    float rightPadding;     // khoảng cách mép phải thanh tới mép phải nền (Right)

    float targetProgress;
    float displayedProgress;

    #endregion


    #region PROPERTIES

    public float Progress => displayedProgress;

    #endregion


    #region UNITY METHODS

    private void Awake()
    {
        barRect = (RectTransform)transform;
        parentRect = barRect.parent as RectTransform;

        // Lấy Left / Right đang chỉnh trong Inspector (anchor stretch)
        leftPadding = barRect.offsetMin.x;
        rightPadding = -barRect.offsetMax.x;

        SetProgressImmediate(0f);
    }

    private void Start()
    {
        if (autoLoadScene)
            StartCoroutine(LoadSceneRoutine());
    }

    private void Update()
    {
        // Thanh chạy mượt đuổi theo tiến trình thật
        if (!Mathf.Approximately(displayedProgress, targetProgress))
        {
            displayedProgress = Mathf.MoveTowards(displayedProgress, targetProgress, fillSpeed * Time.unscaledDeltaTime);
            ApplyProgress(displayedProgress);
        }
    }

    #endregion


    #region PROGRESS METHODS

    /// <summary>
    /// Đặt tiến trình 0 - 1, thanh chạy mượt tới giá trị này.
    /// </summary>
    public void SetProgress(float progress)
    {
        targetProgress = Mathf.Clamp01(progress);
    }

    /// <summary>
    /// Đặt tiến trình 0 - 1 ngay lập tức, không chạy mượt.
    /// </summary>
    public void SetProgressImmediate(float progress)
    {
        targetProgress = displayedProgress = Mathf.Clamp01(progress);
        ApplyProgress(displayedProgress);
    }

    /// <summary>
    /// Kéo mép phải của thanh: 0 = dài bằng minWidth, 1 = đầy nền (trừ Left / Right).
    /// </summary>
    void ApplyProgress(float progress)
    {
        if (parentRect == null)
            return;

        float fullWidth = parentRect.rect.width - leftPadding - rightPadding;
        float startWidth = Mathf.Min(minWidth > 0f ? minWidth : barRect.rect.height, fullWidth);
        float width = Mathf.Lerp(startWidth, fullWidth, progress);

        Vector2 offsetMax = barRect.offsetMax;
        offsetMax.x = -(rightPadding + fullWidth - width);
        barRect.offsetMax = offsetMax;
    }

    #endregion


    #region LOAD SCENE METHODS

    /// <summary>
    /// Thanh chạy đều trong đúng loadDuration giây; trong lúc đó scene game được load sẵn ở nền.
    /// Đầy thanh thì chuyển scene ngay (scene nặng chưa load xong thì chờ thêm cho xong).
    /// </summary>
    IEnumerator LoadSceneRoutine()
    {
        AsyncOperation loadOperation = SceneManager.LoadSceneAsync(sceneName);
        if (loadOperation == null)
        {
            Debug.LogError($"[LoadingProgressBar] Không load được scene \"{sceneName}\", kiểm tra tên và Build Settings");
            yield break;
        }

        // Load sẵn nhưng chưa chuyển, chờ thanh chạy đầy
        loadOperation.allowSceneActivation = false;

        float elapsed = 0f;
        while (elapsed < loadDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            SetProgressImmediate(elapsed / loadDuration);
            yield return null;
        }

        SetProgressImmediate(1f);

        // Unity load tới 0.9 là xong, chờ cho phép chuyển scene
        while (loadOperation.progress < 0.9f)
            yield return null;

        loadOperation.allowSceneActivation = true;
    }

    #endregion
}