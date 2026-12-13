using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
[DisallowMultipleComponent]
public sealed class ImageColorPulse : MonoBehaviour
{
    [SerializeField] private Color colorA = Color.white;
    [SerializeField] private Color colorB = Color.gray;

    // 从 A 到 B，再回到 A 的完整时间
    [SerializeField, Min(0.1f)] private float duration = 2f;

    private Image m_image;
    private Color m_originalColor;
    private float m_elapsed;

    private void Awake()
    {
        m_image = GetComponent<Image>();
    }

    private void OnEnable()
    {
        m_originalColor = m_image.color;
        m_elapsed = 0f;
        m_image.color = colorA;
    }

    private void Update()
    {
        m_elapsed = Mathf.Repeat(
            m_elapsed + Time.unscaledDeltaTime,
            duration);

        float progress = m_elapsed / duration;

        // 产生从 0 到 1，再回到 0 的平滑变化
        float t = 0.5f - 0.5f *
            Mathf.Cos(progress * Mathf.PI * 2f);

        m_image.color = Color.Lerp(colorA, colorB, t);
    }

    private void OnDisable()
    {
        if (m_image != null)
            m_image.color = m_originalColor;
    }
}
