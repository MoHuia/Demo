using UnityEngine;

// 复用已有配置和目录：驱动盘使用独立资源类型，位置与等级属于持有记录
[CreateAssetMenu(fileName = "DriveDiscData", menuName = "Demo/Drive Disc Data")]
public sealed class DriveDiscData : EngineData
{
    [SerializeField] private Sprite slotIcon;
    public Sprite SlotIcon => slotIcon != null ? slotIcon : Icon;
    public override bool IsDriveDisc => true;
    public const int MaxLevel = 15;
    public override int LevelLimit => MaxLevel;
}
