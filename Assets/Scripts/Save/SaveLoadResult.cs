/// <summary>
/// 读档结果分类
/// </summary>
public enum SaveLoadStatus
{
    Loaded, // 已读取
    NotFound, // 未找到
    InvalidData, // 数据不合法
    FutureVersion, // 来自更新版本
    IoError, // 文件访问错误
    RecoveredBackup // 已从备份恢复
}

public class SaveLoadResult
{
    public SaveLoadStatus status;
    public PlayerSaveData data;
    public string message;
    // 是否从旧结构转换而来，恢复成功后需要保存为当前版本
    public bool migrated;
}
