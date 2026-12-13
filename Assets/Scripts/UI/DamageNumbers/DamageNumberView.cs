using TMPro;
using UnityEngine;

/// <summary>
/// 控制浮字的显示
/// </summary>
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(TextMeshProUGUI),typeof(CanvasGroup))]
public class DamageNumberView : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float duration = 0.55f; // 单条播放时长
    [SerializeField] private float riseDistance = 36f; // 上浮距离基准值，UI 单位
    // 进度、高度倍率、进入斜率、离开斜率
    [SerializeField] private AnimationCurve riseCurve = new AnimationCurve(
        new Keyframe(0f,   0f,    4.5f, 4.5f),
        new Keyframe(0.2f, 0.70f, 2f,   2f),
        new Keyframe(0.5f, 1.08f, 0f,   0f),
        new Keyframe(1f,   1f,    0f,   0f)
    );

    [SerializeField] private Color normalColor = new Color(1f, 0.88f, 0.65f); // 普通颜色
    [SerializeField] private Color criticalColor = new Color(1f, 0.67f, 0.39f); // 暴击颜色

    private RectTransform m_rect; // 浮字位置组件，用来移动浮字
    private TextMeshProUGUI m_label; // 浮字文字组件
    private CanvasGroup m_group; // 控制浮字透明度

    private Camera m_camera; // 用哪台相机把世界坐标转成屏幕坐标
    private RectTransform m_layer; // 父级浮字层，用来换算 UI 局部坐标
    private Vector3 m_worldPosition; // 生成时记下的世界坐标
    private Vector2 m_spawnOffset; // 浮字错开位置
    private float m_elapsed; // 浮字播放时间
    private float m_baseScale; // 基础缩放倍率

    /// <summary> 缓存浮字的布局、文本和透明度组件 </summary>
    private void Awake()
    {
        m_rect = (RectTransform)transform;
        m_label = GetComponent<TextMeshProUGUI>();
        m_group = GetComponent<CanvasGroup>();
    }

    /// <summary>
    /// 设置浮字的位置和显示样式，并重置播放时间
    /// </summary>
    public void Play(int amount,bool isCritical,Vector3 worldPosition,Camera viewCamera,RectTransform layer, Vector2 spawnOffset)
    {
        m_worldPosition = worldPosition;
        m_spawnOffset = spawnOffset;
        m_camera = viewCamera;
        m_layer = layer;
        m_elapsed = 0;

        m_baseScale = isCritical ? 1.15f : 1f;
        m_label.text = isCritical ? $"{amount}!" : amount.ToString();
        m_label.color = isCritical ? criticalColor : normalColor;

        m_group.alpha = 0f;
    }

    /// <summary> 更新浮字位置和透明度，播放结束后销毁 </summary>
    private void LateUpdate()
    {
        m_elapsed += GameSession.FeedbackDeltaTime; // 菜单暂停时保留浮字的剩余进度
        float progress = Mathf.Clamp01(m_elapsed / duration); // 归一化进度

        // 播放结束，或定位所需的引用丢失时，销毁这条浮字
        if (progress >= 1f || m_camera == null || m_layer == null)
        {
            Destroy(gameObject);
            return;
        }

        // 用相机把怪物身上的世界坐标投到屏幕上
        Vector3 screenPoint = m_camera.WorldToScreenPoint(m_worldPosition);

        // 出字点在相机后方、超出相机画面，或坐标换算失败时，隐藏这一帧
        if (screenPoint.z <= 0f || !m_camera.pixelRect.Contains(screenPoint) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(m_layer,screenPoint,null,out Vector2 localPoint))
        {
            m_group.alpha = 0f;
            return;
        }

        // 从曲线取出当前的上浮倍率，再乘以上浮基准距离
        float rise = riseDistance * riseCurve.Evaluate(progress);
        m_rect.anchoredPosition = localPoint + Vector2.up * rise;

        float pop = Mathf.Lerp(1.25f, 1f, Mathf.Clamp01(progress / 0.22f));

        // 最终位置由出字点、这条浮字的错位偏移和当前上浮高度组成
        m_rect.anchoredPosition = localPoint + m_spawnOffset + Vector2.up * rise;

        // 最后 45% 的时间淡出
        m_group.alpha = 1f - Mathf.InverseLerp(0.55f, 1f, progress);
    }
}
