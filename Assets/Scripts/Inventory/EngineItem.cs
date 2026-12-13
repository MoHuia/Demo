using Stat = EquipmentGrowth.Stat;

public class EngineItem
{
    public const int MaxLevel = 60;
    public string InstanceId { get; private set; }
    public EngineData Data { get; private set; }
    public int Level { get; private set; }
    public int Position { get; private set; }
    public int LevelLimit => Data.LevelLimit;
    private EquipmentGrowth.Slot Slot => Data.IsDriveDisc && Data.Growth != null
        ? Data.Growth.GetSlot(Position) : default;
    public int AttackBonus => Data.AttackBonus + (Data.IsDriveDisc
        ? (int)Slot.Bonus(Stat.Attack, Level) : Level * Data.AttackPerLevel);
    public int DefenseBonus => Data.DefenseBonus + (Data.IsDriveDisc
        ? (int)Slot.Bonus(Stat.Defense, Level) : Level * Data.DefensePerLevel);
    public int HealthBonus => (int)Slot.Bonus(Stat.Health, Level);
    public float CritChanceBonus => Slot.Bonus(Stat.CritChance, Level);
    public float CritDamageBonus => Slot.Bonus(Stat.CritDamage, Level);

    public EngineItem(string instanceId, EngineData data, int level, int position = 0)
    {
        InstanceId = instanceId;
        Data = data;
        Level = level;
        Position = position;
    }

    public int GetUpgradeCost()
    {
        if (Level >= LevelLimit) return 0;
        return Data.Growth != null ? Data.Growth.Cost(Data.IsDriveDisc, Level) : (Level + 3) / 3;
    }

    // 等级属于这一件持有物品，不修改共用的 EngineData 资源
    internal void IncreaseLevel() => Level++;
}
