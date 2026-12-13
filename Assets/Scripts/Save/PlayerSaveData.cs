/// <summary>
/// 角色保存数据
/// </summary>
[System.Serializable]
public class PlayerSaveData
{
    public int schemaVersion = 3; // 第3版保存独立装备及其等级
    public int level; // 保存时的角色等级
    public int upgradeItemCount; // 剩余升级材料数量
    public string equippedEngineId = "";
    public string equippedEngineInstanceId = "";
    public EngineItemSaveData[] engineItems;
    public string[] equippedDriveDiscIds;
}

[System.Serializable]
public class EngineItemSaveData
{
    public string instanceId;
    public string engineId;
    public int level;
    public int position;
}
