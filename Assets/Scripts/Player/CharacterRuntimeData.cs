using System;

public enum EquipmentChangeResult
{
    Changed,
    Unchanged,
    InvalidItem
}

/// <summary>
/// 角色运行数据
/// </summary>
public sealed class CharacterRuntimeData
{
    public const int MaxLevel = 60;

    private readonly int m_baseAttack;
    private readonly int m_baseDefense;
    private readonly int m_maxHealth;
    private readonly int m_maxEnergy;
    private readonly float m_critChance;
    private readonly float m_critMultiplier;
    private readonly PlayerStats.LevelGrowth[] m_levels;

    public EngineData EquippedEngine { get; private set; }
    public EngineItem EquippedEngineItem { get; private set; }
    private readonly EngineItem[] m_driveDiscs = new EngineItem[6];
    public EngineItem GetDriveDisc(int position) => position >= 1 && position <= 6 ? m_driveDiscs[position - 1] : null;
    public bool IsEquipped(EngineItem item)
    {
        if (item == null) return false;
        if (EquippedEngineItem == item) return true;
        foreach (EngineItem disc in m_driveDiscs) if (disc == item) return true;
        return false;
    }
    public CharacterStatsSnapshot Stats { get; private set; }
    public int Level { get; private set; } = 1;
    public int UpgradeItemCount { get; private set; } = 999;
    public event Action<CharacterStatsSnapshot> Changed;

    public CharacterRuntimeData(int baseAttack, int maxHealth, int maxEnergy,
        float critChance, float critMultiplier, EngineData startingEngine, int baseDefense = 0,
        PlayerStats.LevelGrowth[] levels = null)
    {
        m_baseAttack = baseAttack;
        m_baseDefense = baseDefense;
        m_maxHealth = maxHealth;
        m_maxEnergy = maxEnergy;
        m_critChance = critChance;
        m_critMultiplier = critMultiplier;
        m_levels = levels != null && levels.Length == MaxLevel ? levels : null;
        EquippedEngine = startingEngine;
        Recalculate();
    }

    public EquipmentChangeResult Equip(EngineData engine)
    {
        if (engine == null || engine.IsDriveDisc) return EquipmentChangeResult.InvalidItem;
        return SetEngine(engine);
    }

    public EquipmentChangeResult EquipItem(EngineItem item)
    {
        if (item == null || item.Data == null) return EquipmentChangeResult.InvalidItem;
        if (item.Data.IsDriveDisc)
        {
            if (item.Position < 1 || item.Position > 6) return EquipmentChangeResult.InvalidItem;
            if (m_driveDiscs[item.Position - 1] == item) return EquipmentChangeResult.Unchanged;
            m_driveDiscs[item.Position - 1] = item;
            Recalculate(); Changed?.Invoke(Stats);
            return EquipmentChangeResult.Changed;
        }
        if (EquippedEngineItem == item) return EquipmentChangeResult.Unchanged;
        EquippedEngineItem = item;
        EquippedEngine = item.Data;
        Recalculate();
        Changed?.Invoke(Stats);
        return EquipmentChangeResult.Changed;
    }

    public bool TryUpgradeEngine(EngineItem item)
    {
        if (item == null || item.Data == null || item.Level >= item.LevelLimit) return false;
        int cost = item.GetUpgradeCost();
        if (cost <= 0 || UpgradeItemCount < cost) return false;
        UpgradeItemCount -= cost;
        item.IncreaseLevel();
        Recalculate();
        Changed?.Invoke(Stats);
        return true;
    }

    public EquipmentChangeResult Unequip() => SetEngine(null);

    public EquipmentChangeResult UnequipSlot(int position)
    {
        if (position == 0) return Unequip();
        if (position < 1 || position > 6) return EquipmentChangeResult.InvalidItem;
        if (m_driveDiscs[position - 1] == null) return EquipmentChangeResult.Unchanged;
        m_driveDiscs[position - 1] = null;
        Recalculate(); Changed?.Invoke(Stats);
        return EquipmentChangeResult.Changed;
    }

    public int GetUpgradeCost()
    {
        if (Level >= MaxLevel) return 0;

        // 例如 1 升 2 读取目标等级 2 的消耗，即数组下标 1。
        return GrowthAt(Level + 1).costToReach;
    }

    private PlayerStats.LevelGrowth GrowthAt(int level)
    {
        if (m_levels != null) return m_levels[level - 1];

        // 兼容未绑定 PlayerStats 的旧场景和直接构造的角色。
        int gained = level - 1;
        return new PlayerStats.LevelGrowth
        {
            attack = gained * 2, defense = gained, health = gained * 10, costToReach = (gained + 2) / 3
        };
    }

    public bool TryUpgrade()
    {
        if (Level >= MaxLevel) return false;

        int cost = GetUpgradeCost();
        if (cost <= 0 || UpgradeItemCount < cost) return false;

        UpgradeItemCount -= cost;
        Level++;
        Recalculate();

        // 数据修改完成后再通知订阅者
        Changed?.Invoke(Stats);
        return true;
    }

    /// <summary>
    /// 将存档数据还原回去
    /// </summary>
    public void RestoreProgress(int level, int items, EngineData engine)
    {
        if (level < 1 || level > MaxLevel) throw new ArgumentOutOfRangeException(nameof(level));
        if (items < 0) throw new ArgumentOutOfRangeException(nameof(items));

        // 写回存档的状态
        Level = level;
        UpgradeItemCount = items;
        EquippedEngine = engine;
        EquippedEngineItem = null;
        Array.Clear(m_driveDiscs, 0, m_driveDiscs.Length);

        Recalculate();
        Changed?.Invoke(Stats);
    }

    private EquipmentChangeResult SetEngine(EngineData engine)
    {
        if (EquippedEngine == engine && EquippedEngineItem == null) return EquipmentChangeResult.Unchanged;
        EquippedEngine = engine;
        EquippedEngineItem = null;
        Recalculate();
        Changed?.Invoke(Stats);
        return EquipmentChangeResult.Changed;
    }

    /// <summary>
    /// 重新计算属性
    /// </summary>
    private void Recalculate()
    {
        var growth = GrowthAt(Level);

        // 从初始属性计算等级成长，换装时不会重复叠加
        int attack = (int)Math.Min(int.MaxValue, (long)m_baseAttack + growth.attack);
        int defense = (int)Math.Min(int.MaxValue, (long)m_baseDefense + growth.defense);
        int health = (int)Math.Min(int.MaxValue, (long)m_maxHealth + growth.health);

        float critChance = m_critChance, critMultiplier = m_critMultiplier;
        foreach (EngineItem disc in m_driveDiscs)
        {
            if (disc == null) continue;
            attack += disc.AttackBonus; defense += disc.DefenseBonus; health += disc.HealthBonus;
            critChance += disc.CritChanceBonus; critMultiplier += disc.CritDamageBonus;
        }

        Stats = new CharacterStatsSnapshot(attack,
            EquippedEngineItem != null ? EquippedEngineItem.AttackBonus : EquippedEngine != null ? EquippedEngine.AttackBonus : 0,
            health, m_maxEnergy, critChance, critMultiplier,
            defense, EquippedEngineItem != null ? EquippedEngineItem.DefenseBonus : EquippedEngine != null ? EquippedEngine.DefenseBonus : 0);
    }
}
