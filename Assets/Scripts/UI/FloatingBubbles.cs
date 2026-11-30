using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// Gắn vào object cha "Bubbles" ở scene Loading: mọi bóng con bay lơ lửng (nhấp nhô lên xuống, lắc ngang,
/// nghiêng nhẹ, phồng xẹp). Mỗi bóng lệch nhịp ngẫu nhiên để không chuyển động giống hệt nhau.
/// Lúc bắt đầu các bóng lần lượt phóng to xuất hiện.
/// </summary>
public class FloatingBubbles : MonoBehaviour
{
    #region VARIABLES

    [Header("--- BUBBLES ---")]
    [Tooltip("Các bóng bay lơ lửng. Để trống thì lấy tất cả object con trực tiếp")]
    [SerializeField] RectTransform[] bubbles;

    [Header("--- FLOAT ---")]
    [Tooltip("Biên độ nhấp nhô lên xuống (pixel)")]
    [SerializeField] float floatHeight = 25f;
    [Tooltip("Thời gian 1 nhịp lên xuống (giây)")]
    [SerializeField] float floatDuration = 2.5f;
    [Tooltip("Biên độ lắc ngang (pixel)")]
    [SerializeField] float swayWidth = 10f;
    [Tooltip("Góc nghiêng qua lại tối đa (độ)")]
    [SerializeField] float tiltAngle = 5f;
    [Tooltip("Độ phồng xẹp (0.03 = to lên 3%)")]
    [SerializeField] float breatheScale = 0.03f;
    [Tooltip("Mỗi bóng nhanh / chậm ngẫu nhiên trong khoảng ± này (0.2 = ±20%)")]
    [Range(0f, 0.5f)][SerializeField] float speedRandomness = 0.2f;

    [Header("--- APPEAR ---")]
    [Tooltip("Bóng phóng to xuất hiện lần lượt khi vào scene")]
    [SerializeField] bool playAppear = true;
    [SerializeField] float appearDuration = 0.4f;
    [SerializeField] float appearStagger = 0.15f;

    readonly List<BubbleState> states = new List<BubbleState>();

    #endregion


    #region UNITY METHODS

    private void Awake()
    {
        CollectBubbles();
    }

    private void OnEnable()
    {
        for (int i = 0; i < states.Count; i++)
        {
            BubbleState state = states[i];
            state.RandomizeTiming(speedRandomness);
            state.startTime = Time.unscaledTime;

            if (!playAppear)
            {
                state.appearScale = 1f;
                continue;
            }

            // Phóng to từ 0 lần lượt từng bóng
            state.appearScale = 0f;
            DOTween.Kill(state);
            DOTween.To(() => state.appearScale, value => state.appearScale = value, 1f, appearDuration)
                .SetDelay(i * appearStagger)
                .SetEase(Ease.OutBack)
                .SetUpdate(true)
                .SetTarget(state);
        }
    }

    private void OnDisable()
    {
        foreach (BubbleState state in states)
        {
            DOTween.Kill(state);
            state.Restore();
        }
    }

    private void Update()
    {
        // Dùng thời gian thực để vẫn chạy khi load scene làm Time.timeScale thay đổi
        float now = Time.unscaledTime;

        foreach (BubbleState state in states)
        {
            float t = (now - state.startTime) * state.speed + state.phase;
            float cycle = Mathf.PI * 2f / Mathf.Max(0.01f, floatDuration);

            // Lên xuống theo sin, lắc ngang theo nhịp chậm hơn để đường bay không lặp lại đều đều
            float offsetY = Mathf.Sin(t * cycle) * floatHeight;
            float offsetX = Mathf.Sin(t * cycle * 0.5f + state.phase) * swayWidth;
            float angle = Mathf.Sin(t * cycle * 0.7f + state.phase * 2f) * tiltAngle;
            float breathe = 1f + Mathf.Sin(t * cycle * 1.3f + state.phase) * breatheScale;

            state.rect.anchoredPosition = state.basePosition + new Vector2(offsetX, offsetY);
            state.rect.localRotation = state.baseRotation * Quaternion.Euler(0f, 0f, angle);
            state.rect.localScale = state.baseScale * (breathe * state.appearScale);
        }
    }

    #endregion


    #region SETUP METHODS

    void CollectBubbles()
    {
        states.Clear();

        if (bubbles == null || bubbles.Length == 0)
        {
            List<RectTransform> children = new List<RectTransform>();
            foreach (Transform child in transform)
            {
                if (child is RectTransform rect)
                    children.Add(rect);
            }

            bubbles = children.ToArray();
        }

        foreach (RectTransform bubble in bubbles)
        {
            if (bubble != null)
                states.Add(new BubbleState(bubble));
        }
    }

    #endregion


    #region BUBBLE STATE

    /// <summary>
    /// Vị trí / góc / scale gốc của 1 bóng + nhịp riêng của bóng đó.
    /// </summary>
    class BubbleState
    {
        public readonly RectTransform rect;
        public readonly Vector2 basePosition;
        public readonly Quaternion baseRotation;
        public readonly Vector3 baseScale;

        public float phase;         // lệch nhịp ngẫu nhiên
        public float speed = 1f;    // nhanh / chậm ngẫu nhiên
        public float startTime;
        public float appearScale = 1f;

        public BubbleState(RectTransform rect)
        {
            this.rect = rect;
            basePosition = rect.anchoredPosition;
            baseRotation = rect.localRotation;
            baseScale = rect.localScale;
        }

        public void RandomizeTiming(float randomness)
        {
            phase = Random.Range(0f, Mathf.PI * 2f);
            speed = 1f + Random.Range(-randomness, randomness);
        }

        public void Restore()
        {
            if (rect == null)
                return;

            rect.anchoredPosition = basePosition;
            rect.localRotation = baseRotation;
            rect.localScale = baseScale;
        }
    }

    #endregion
}