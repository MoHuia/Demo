using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 控制角色展示页的大字背景、胶片印花和边框循环滚动
/// </summary>
[DisallowMultipleComponent]
public sealed class CharacterPanelBackground : MonoBehaviour
{
    // 一排横向背景，由多张图片首尾衔接组成
    [Serializable]
    private struct HorizontalBand
    {
        public RectTransform root; // 这一排图片的父物体，也是坐标换算的基准
        public RectTransform[] tiles; // 参与循环的图片
        public float spacing; // 相邻图片起点之间的距离，包含图片宽度和间隔
    }

    // 一个纵向循环的图案，印花和边框共用这组数据
    [Serializable]
    private struct VerticalBand
    {
        public RectTransform graphic; // 实际移动的 Image 所在物体
        public float repeatDistance; // 图案重复一次所需的位移，不一定等于整个矩形的高度
    }

    // 将横向文字、纵向印花和边框整理成相同的运行数据
    private struct ScrollBand
    {
        public RectTransform[] graphics;
        public Vector2[] origins;
        public int axis; // 0 对应 X，1 对应 Y
        public int sourceIndex; // 对应原配置数组中的位置
        public bool useFrameCycle;
    }

    // 可视区域用于计算横向图片什么时候离开画面
    [SerializeField] private RectTransform viewport;
    // 三组数据分别对应横向文字、纵向印花和纵向边框
    [SerializeField] private HorizontalBand[] horizontalBands = Array.Empty<HorizontalBand>();
    [SerializeField] private VerticalBand[] verticalBands = Array.Empty<VerticalBand>();
    [SerializeField] private VerticalBand[] frameBands = Array.Empty<VerticalBand>();

    [SerializeField, Min(0f), Tooltip("背景横向滚动速度，单位为 UI 单位/秒")]
    private float horizontalSpeed = 30f;

    [SerializeField, Min(0.01f), Tooltip("胶片印花循环一周所需的时间，单位为秒")]
    private float verticalCycleDuration = 13f;

    [SerializeField, Min(0.01f), Tooltip("胶片边框循环一周所需的时间，单位为秒")]
    private float frameCycleDuration = 2.5f;

    // 复用数组保存可视区域的四个世界坐标角点，避免每帧创建数组
    private readonly Vector3[] m_corners = new Vector3[4];
    // 所有背景共用更新和还原流程，原配置仍保留在 Inspector 中
    private ScrollBand[] m_scrollBands;
    // 本次打开面板后，背景动画已经播放的时间
    private float m_elapsed;

    /// <summary>
    /// 打开面板时记录初始位置，并从头开始播放背景动画
    /// </summary>
    private void OnEnable()
    {
        // 编辑状态下不初始化动画，保留场景中设置好的位置
        if (!Application.isPlaying) return;
        m_elapsed = 0f;
        var bands = new List<ScrollBand>(horizontalBands.Length + verticalBands.Length + frameBands.Length);

        // 横向一组有多张图，纵向每条图案作为只有一张图的一组
        for (int i = 0; i < horizontalBands.Length; i++)
            bands.Add(CreateScrollBand(horizontalBands[i].tiles, 0, i));

        AddVerticalBands(bands, verticalBands, false);
        AddVerticalBands(bands, frameBands, true);
        m_scrollBands = bands.ToArray();
        // 立即把横向图片放进循环区间，避免第一帧出现边缘空白
        ApplyMotion();
    }

    /// <summary>
    /// 累计播放时间，并更新这一帧的背景位置
    /// </summary>
    private void Update()
    {
        // 不受游戏时间缩放影响，游戏暂停或慢放时 UI 背景仍能正常滚动
        m_elapsed += Time.unscaledDeltaTime;
        ApplyMotion();
    }

    /// <summary>
    /// 关闭面板时还原位置，避免下次打开后继续累加偏移
    /// </summary>
    private void OnDisable()
    {
        // 尚未完成初始化时，没有需要还原的位置
        if (m_scrollBands == null) return;

        foreach (ScrollBand band in m_scrollBands)
        {
            for (int i = 0; i < band.graphics.Length; i++)
            {
                RectTransform graphic = band.graphics[i];
                if (graphic != null) graphic.anchoredPosition = band.origins[i];
            }
        }
    }

    /// <summary>
    /// 根据各组的轴向和循环范围，统一计算所有背景的位置
    /// </summary>
    private void ApplyMotion()
    {
        if (viewport == null || m_scrollBands == null) return;
        // 取得可视区域的四个世界坐标角点
        viewport.GetWorldCorners(m_corners);

        foreach (ScrollBand band in m_scrollBands)
        {
            float left = 0f;
            float offset;
            float period;
            float unitSize = 1f;

            if (band.axis == 0)
            {
                HorizontalBand source = horizontalBands[band.sourceIndex];
                if (source.root == null || band.graphics.Length == 0 || source.spacing <= 0f) continue;

                // 横向先将四个角换到这一排的局部空间，确定回收边界
                left = float.PositiveInfinity;
                for (int i = 0; i < m_corners.Length; i++)
                    left = Mathf.Min(left, source.root.InverseTransformPoint(m_corners[i]).x);

                float scale = viewport.lossyScale.x / Mathf.Max(0.01f, Mathf.Abs(source.root.lossyScale.x));
                offset = -horizontalSpeed * m_elapsed * scale;
                period = source.spacing * band.graphics.Length;
            }
            else
            {
                VerticalBand source = band.useFrameCycle ? frameBands[band.sourceIndex] : verticalBands[band.sourceIndex];
                float duration = band.useFrameCycle ? frameCycleDuration : verticalCycleDuration;
                if (duration <= 0f || source.repeatDistance <= 0f) continue;

                // 纵向使用播放轮数，循环后的 0～1 再换算成图案位移
                offset = m_elapsed / duration;
                period = 1f;
                unitSize = source.repeatDistance * (band.useFrameCycle ? -1f : 1f);
            }

            for (int i = 0; i < band.graphics.Length; i++)
            {
                RectTransform graphic = band.graphics[i];
                if (graphic == null) continue;

                Vector2 position = band.origins[i];
                float start = position[band.axis];
                float value = offset;
                if (band.axis == 0)
                {
                    // 图完全离开左侧后再回收，并带上这张图自己的初始位置
                    start = left - graphic.rect.width * Mathf.Abs(graphic.localScale.x);
                    value = position.x + offset - start;
                }

                // 两个方向共用同一次循环计算，按轴向写回 X 或 Y
                position[band.axis] = start + unitSize * Mathf.Repeat(value, period);
                graphic.anchoredPosition = position;
            }
        }
    }

    /// <summary>
    /// 为一组图片记录起点，并保存它的轴向和配置来源
    /// </summary>
    private static ScrollBand CreateScrollBand(RectTransform[] graphics, int axis, int sourceIndex, bool useFrameCycle = false)
    {
        graphics = graphics ?? Array.Empty<RectTransform>();
        var origins = new Vector2[graphics.Length];
        for (int i = 0; i < graphics.Length; i++)
        {
            if (graphics[i] != null) origins[i] = graphics[i].anchoredPosition;
        }

        return new ScrollBand
        {
            graphics = graphics,
            origins = origins,
            axis = axis,
            sourceIndex = sourceIndex,
            useFrameCycle = useFrameCycle
        };
    }

    /// <summary>
    /// 将纵向印花或边框放进统一的滚动列表
    /// </summary>
    private static void AddVerticalBands(List<ScrollBand> target, VerticalBand[] source, bool useFrameCycle)
    {
        for (int i = 0; i < source.Length; i++)
            target.Add(CreateScrollBand(new[] { source[i].graphic }, 1, i, useFrameCycle));
    }
}
