using UnityEngine;
using UnityEngine.UI;

// 给血条 Image 的网格顶点加上从左到右的颜色渐变。
[DisallowMultipleComponent]
[RequireComponent(typeof(Image))]
public sealed class HealthFillGradient : BaseMeshEffect
{
    // 血条左端的顶点颜色。
    [SerializeField] private Color leftColor = new Color32(0, 255, 62, 255);
    // 血条右端的顶点颜色。
    [SerializeField] private Color rightColor = new Color32(209, 254, 0, 255);

    public override void ModifyMesh(VertexHelper vertices)
    {
        if (!IsActive())
        {
            return;
        }

        Rect rect = graphic.GetPixelAdjustedRect();
        UIVertex vertex = default;
        for (int i = 0; i < vertices.currentVertCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            // 把顶点横坐标转换成 0 到 1 的比例，插值颜色后与原顶点颜色相乘。
            float t = Mathf.InverseLerp(rect.xMin, rect.xMax, vertex.position.x);

            vertex.color = (Color)vertex.color * Color.Lerp(leftColor, rightColor, t);
            vertices.SetUIVertex(vertex, i);
        }
    }
}
