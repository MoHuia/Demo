using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
[DisallowMultipleComponent]
public sealed class SpriteLoop : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;

    // 每秒播放多少张图片
    [SerializeField, Min(1f)] private float framesPerSecond = 25f;

    private Image m_image;
    private float m_framePosition;
    private bool m_loop = true;
    private bool m_playing = true;
    private System.Action m_completed;

    public void SetFrames(Sprite[] nextFrames)
        => Play(nextFrames);

    public void Play(Sprite[] nextFrames, bool loop = true, System.Action completed = null)
    {
        frames = nextFrames;
        m_framePosition = 0;
        m_loop = loop; m_playing = true; m_completed = completed;
        if (m_image == null) m_image = GetComponent<Image>();
        if (frames != null && frames.Length > 0) m_image.sprite = frames[0];
    }

    private void Awake()
    {
        m_image = GetComponent<Image>();
    }

    private void OnEnable()
    {
        // 每次打开页面都从第一帧开始
        m_framePosition = 0f;

        if (frames != null && frames.Length > 0)
            m_image.sprite = frames[0];
    }

    private void Update()
    {
        if (!m_playing || frames == null || frames.Length == 0)
            return;

        // 按实际经过的时间推进帧位置，不受游戏暂停影响
        m_framePosition += Time.unscaledDeltaTime * framesPerSecond;
        if (!m_loop && m_framePosition >= frames.Length)
        {
            m_image.sprite = frames[frames.Length - 1];
            m_playing = false;
            var completed = m_completed; m_completed = null;
            completed?.Invoke();
            return;
        }
        m_framePosition = Mathf.Repeat(m_framePosition, frames.Length);

        int index = Mathf.Min((int)m_framePosition, frames.Length - 1);

        // 到达下一张图片时才更新 Image
        if (m_image.sprite != frames[index])
            m_image.sprite = frames[index];
    }
}
