using UnityEngine;

/// <summary>
/// 监听所在对象的扣血事件，在指定 UI 层生成伤害浮字
/// </summary>
[RequireComponent(typeof(Health))]
public class DamageNumberSource : MonoBehaviour
{
    [SerializeField] private RectTransform layer; // 浮字生成后放在哪个 UI 容器下
    [SerializeField] private Camera viewCamera; // 需要用哪个相机来算世界坐标
    [SerializeField] private DamageNumberView prefab; // 浮字模板，需要拖入相应模板
    [SerializeField] private Transform anchor; // 怪物身上的出字锚点，用来取世界坐标

    // 出字偏移表，连续出字时按顺序连换
    private static readonly Vector2[] SpawnOffsets =
    {
        Vector2.zero,
        new Vector2(-36f, 8f),
        new Vector2(36f, 4f),
        new Vector2(-44f, 16f),
        new Vector2(44f, 12f)
    };
    private int m_nextOffsetIndex; // 记录下一个浮字要用哪个偏移
    private Health m_health; // 血量组件

    /// <summary> 初始化血量组件 </summary>
    private void Awake()
    {
        m_health = GetComponent<Health>();
    }

    /// <summary> 组件启用时订阅 Health 的扣血事件 </summary>
    private void OnEnable()
    {
        m_health.Damaged += OnDamaged;
    }

    /// <summary> 组件停用时取消订阅 Health 的扣血事件 </summary>
    private void OnDisable()
    {
        m_health.Damaged -= OnDamaged;
    }

    /// <summary> 收到扣血结果后，选好出字位置并生成浮字 </summary>
    private void OnDamaged(DamageResult result)
    {
        // 没有实际扣血，或浮字所需的组件没准备好，就跳过
        if (result.HealthLost <= 0 || prefab == null || viewCamera == null ||
            layer == null || !layer.gameObject.activeInHierarchy)
        {
            return;
        }

        // 优先用出字锚点，没设置时用怪物根节点上方的位置
        Vector3 point = anchor != null
            ? anchor.position
            : transform.position + Vector3.up * 1.4f;

        Vector2 offset = SpawnOffsets[m_nextOffsetIndex]; // 取出这次用的偏移
        m_nextOffsetIndex = (m_nextOffsetIndex + 1) % SpawnOffsets.Length; // 索引下移

        DamageNumberView view = Instantiate(prefab, layer); // 创建一条浮字
        view.Play(result.HealthLost, result.IsCritical, point, viewCamera, layer, offset); // 把结果播放
    }
}
