using UnityEngine;
using UnityEngine.UI;
using System.Collections;

/// <summary>
/// Chạy vệt sáng của shader Custom/Shining: vệt quét chéo trong shiningTime giây, nghỉ 3 giây rồi lặp lại.
/// Image nằm trong Mask / RectMask2D được vẽ bằng bản sao material (có Stencil),
/// nên phải set thuộc tính lên material đang thật sự được vẽ (canvasRenderer), không phải image.material.
/// </summary>
public class Shining : MonoBehaviour
{
    [SerializeField] float width = 0.2f;
    [SerializeField] float shiningTime = 1f;

    Image image;
    SpriteRenderer sprite;

    WaitForSeconds waitForSeconds;

    void Awake()
    {
        image = GetComponent<Image>();
        sprite = GetComponent<SpriteRenderer>();
        waitForSeconds = new WaitForSeconds(3f);
    }

    void OnEnable()
    {
        if (image != null)
        {
            StartCoroutine(Shine());
        }

        if (sprite != null)
        {
            StartCoroutine(Shine2());
        }
    }

    IEnumerator Shine()
    {
        while (true)
        {
            float currentTime = 0;
            float speed = 1f / shiningTime;
            SetImageFloat("_Width", width);
            while (currentTime <= shiningTime)
            {
                currentTime += Time.deltaTime;
                float value = Mathf.Lerp(0, 1, speed * currentTime);
                SetImageFloat("_TimeController", value);
                yield return null;
            }
            yield return waitForSeconds;
            SetImageFloat("_Width", 0);
        }
    }

    /// <summary>
    /// Set lên material gốc + material đang vẽ (trong Mask là bản sao có Stencil, ngoài Mask là chính material gốc).
    /// Set cả 2 để Mask tạo lại bản sao (VD bật / tắt object, cuộn Scroll View) vẫn giữ đúng giá trị.
    /// </summary>
    void SetImageFloat(string property, float value)
    {
        Material baseMaterial = image.material;
        if (baseMaterial != null)
            baseMaterial.SetFloat(property, value);

        Material renderMaterial = image.canvasRenderer.materialCount > 0 ? image.canvasRenderer.GetMaterial(0) : null;
        if (renderMaterial != null && renderMaterial != baseMaterial)
            renderMaterial.SetFloat(property, value);
    }

    IEnumerator Shine2()
    {
        while (true)
        {
            float currentTime = 0;
            float speed = 1f / shiningTime;
            sprite.material.SetFloat("_Width", width);
            while (currentTime <= shiningTime)
            {
                currentTime += Time.deltaTime;
                float value = Mathf.Lerp(0, 1, speed * currentTime);
                sprite.material.SetFloat("_TimeController", value);
                yield return null;
            }
            yield return waitForSeconds;
            sprite.material.SetFloat("_Width", 0);
        }
    }
}