using UnityEngine;

// 把世界中的目标点投影到 Canvas，摆放血条和指向线。较晚更新以读到本帧相机和目标的位置。
[DefaultExecutionOrder(100)]
public class WorldHealthBarFollow : MonoBehaviour
{
    // 界面指向的世界坐标锚点。
    [SerializeField] private Transform target;
    // 负责把目标投影到屏幕上的场景相机。
    [SerializeField] private Camera viewCamera;
    // 整体控制血条透明度的 CanvasGroup。
    [SerializeField] private CanvasGroup visibilityGroup;
    // 普通距离下血条相对目标投影点的 UI 偏移。
    [SerializeField] private Vector2 barOffset = new Vector2(56.6f, 75.4f);

    // 用于连接目标与血条的指向线控件。
    [SerializeField] private RectTransform targetLine;
    // 指向线应连接到血条上的端点。
    [SerializeField] private RectTransform targetLineEnd;
    // 期望的指向线缩放，会换算到面板局部空间以抵消面板缩放。
    [SerializeField, Min(0.01f)] private float pointerScale = 0.8f;
    // 指向线末端预留的间距，避免贴死在终点上。
    [SerializeField, Min(0f)] private float lineEndGap = 4f;

    [Header("Distance layout")]
    // 近距离布局的面板缩放，为 0 时不启用远近插值。
    [SerializeField, Min(0f)] private float nearScale;
    // 视空间深度达到或小于此值时使用近距离布局。
    [SerializeField, Min(0.01f)] private float nearDepth = 8f;
    // 视空间深度达到或大于此值时使用普通布局。
    [SerializeField, Min(0.01f)] private float farDepth = 14f;
    // 近距离下血条相对目标投影点的偏移。
    [SerializeField] private Vector2 nearBarOffset = new Vector2(84f, 99f);

    // 当前脚本所在的血条面板。
    private RectTransform m_panel;
    // 面板父级坐标空间，用于把屏幕点换算成局部坐标。
    private RectTransform m_parentRect;
    // 面板在场景中原本的缩放，作为普通距离布局的缩放。
    private Vector3 m_farScale;

    private void Awake()
    {
        m_panel = (RectTransform)transform;
        m_parentRect = m_panel.parent as RectTransform;
        m_farScale = m_panel.localScale;
    }

    private void LateUpdate()
    {
        if (visibilityGroup == null)
        {
            return;
        }

        if (target == null || !target.gameObject.activeInHierarchy || viewCamera == null || m_parentRect == null)
        {
            visibilityGroup.alpha = 0f;
            return;
        }

        // 世界坐标转屏幕坐标，再转成 UI 父节点的局部坐标。屏幕外或相机背后的目标隐藏。
        Vector3 pointer = viewCamera.WorldToScreenPoint(target.position);
        if (pointer.z <= 0f || !viewCamera.pixelRect.Contains(pointer) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                m_parentRect, pointer, null, out Vector2 pointerPoint))
        {
            visibilityGroup.alpha = 0f;
            return;
        }

        Vector2 displayOffset = barOffset;
        if (nearScale > 0f)
        {
            // 用视空间深度插值面板的大小和偏移。
            float distanceBlend = Mathf.InverseLerp(nearDepth, farDepth, pointer.z);
            float scale = Mathf.Lerp(nearScale, m_farScale.x, distanceBlend);
            m_panel.localScale = new Vector3(scale, scale, m_farScale.z);
            displayOffset = Vector2.Lerp(nearBarOffset, barOffset, distanceBlend);
        }

        Vector3 barPosition = m_parentRect.TransformPoint(pointerPoint + displayOffset);
        if (targetLineEnd != null)
        {
            // 配置了指向线终点时，以这个终点对齐布局位置。
            m_panel.position += barPosition - targetLineEnd.position;
        }
        else
        {
            m_panel.position = barPosition;
        }
        visibilityGroup.alpha = 1f;

        if (targetLine != null && targetLineEnd != null)
        {
            // 在面板局部坐标里算出线条的方向和长度，再抵消面板缩放的影响。
            Vector2 start = m_panel.InverseTransformPoint(m_parentRect.TransformPoint(pointerPoint));
            Vector2 end = m_panel.InverseTransformPoint(targetLineEnd.position);
            Vector2 direction = end - start;

            float panelScale = Mathf.Max(0.01f, m_panel.localScale.x);
            float lineScale = pointerScale / panelScale;
            targetLine.localPosition = start;
            targetLine.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            targetLine.localScale = new Vector3(lineScale, lineScale, 1f);
            targetLine.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                Mathf.Max(0f, (direction.magnitude * panelScale - lineEndGap) / pointerScale));
        }
    }
}
