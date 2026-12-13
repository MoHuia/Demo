using System;
using System.Collections.Generic;

public class InventoryModel
{
    // 每件音擎和驱动盘都有独立的实例编号
    private List<EngineItem> items = new List<EngineItem>();

    public int Count => items.Count;
    // 界面可以遍历，但不能通过这个接口增删物品
    public IReadOnlyList<EngineItem> Items => items;
    public event Action Changed;

    public bool TryAdd(EngineItem item)
    {
        if (item == null || item.Data == null || string.IsNullOrWhiteSpace(item.InstanceId)) return false;
        foreach (var id in items)
        {
            if (id.InstanceId == item.InstanceId) return false;
        }
        items.Add(item);
        Changed?.Invoke();
        return true;
    }

    // 按实例编号查找，区分共用同一份配置的物品
    public bool TryGet(string instanceId, out EngineItem item)
    {
        item = null;
        foreach (var id in items)
        {
            if (id.InstanceId == instanceId)
            {
                item = id;
                return true;
            }
        }
        return false;
    }

    // 回收一件持有记录，使用实例编号区分同款物品
    public bool TryRemove(string instanceId)
    {
        if (string.IsNullOrWhiteSpace(instanceId)) return false;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].InstanceId != instanceId) continue;
            items.RemoveAt(i);
            Changed?.Invoke();
            return true;
        }
        return false;
    }

    public bool TryUpgrade(string instanceId, CharacterRuntimeData character)
    {
        if (character == null || !TryGet(instanceId, out EngineItem item)) return false;
        if (!character.TryUpgradeEngine(item)) return false;
        Changed?.Invoke();
        return true;
    }

    // 读档先验证并创建完整列表，成功后统一替换，避免恢复一半
    public void Restore(System.Collections.Generic.IEnumerable<EngineItem> restored)
    {
        var next = new List<EngineItem>();
        var ids = new HashSet<string>();
        foreach (EngineItem item in restored)
        {
            if (item == null || item.Data == null || string.IsNullOrWhiteSpace(item.InstanceId) ||
                item.Level < 0 || item.Level > item.LevelLimit || !ids.Add(item.InstanceId) ||
                (item.Data.IsDriveDisc ? item.Position < 1 || item.Position > 6 : item.Position != 0))
                throw new ArgumentException("背包持有记录不合法");
            next.Add(item);
        }
        items = next;
        Changed?.Invoke();
    }

    public int CountOf(bool driveDiscs)
    {
        int count = 0;
        foreach (EngineItem item in items) if (item.Data.IsDriveDisc == driveDiscs) count++;
        return count;
    }
}
