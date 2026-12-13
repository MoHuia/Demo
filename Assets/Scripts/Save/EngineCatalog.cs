using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 按配置 ID 解析音擎和驱动盘
/// </summary>
[CreateAssetMenu(fileName = "EngineCatalog",menuName = "Demo/Engine Catalog")]
public class EngineCatalog : ScriptableObject
{
    [SerializeField]
    private EngineData[] engines = Array.Empty<EngineData>();
    private readonly Dictionary<string, EngineData> m_byId = new Dictionary<string, EngineData>();

    public void Build()
    {
        m_byId.Clear();

        foreach (EngineData engine in engines)
        {
            if (engine == null)
            {
                throw new InvalidOperationException("装备目录存在空引用");
            }

            if (string.IsNullOrWhiteSpace(engine.Id))
            {
                throw new InvalidOperationException("装备缺少 ID：" + engine.name);
            }

            if (m_byId.ContainsKey(engine.Id))
            {
                throw new InvalidOperationException("装备 ID 重复：" + engine.Id);
            }

            m_byId.Add(engine.Id, engine);
        }
    }

    /// <summary>
    /// 空字符串表示未装备，null 或未知 ID 表示解析失败
    /// </summary>
    public bool TryResolve(string id, out EngineData engine)
    {
        engine = null;

        if (id == "")
        {
            return true;
        }

        if (id == null)
        {
            return false;
        }

        return m_byId.TryGetValue(id, out engine);
    }
}
