using System;

/// <summary>
/// 只保存已经计算好的结果，UI 和伤害读取同一份快照
/// </summary>
public readonly struct CharacterStatsSnapshot
{
    public int Attack { get; }
    public int Defense { get; }
    public int MaxHealth { get; }
    public int MaxEnergy { get; }
    public float CritChance { get; }
    public float CritDamageMultiplier { get; }

    public CharacterStatsSnapshot(int baseAttack, int equipmentBonus, int maxHealth,
        int maxEnergy, float critChance, float critDamageMultiplier,
        int baseDefense = 0, int equipmentDefenseBonus = 0)
    {
        Attack = Math.Max(1, baseAttack + equipmentBonus);
        Defense = (int)Math.Min(int.MaxValue,
            (long)Math.Max(0, baseDefense) + Math.Max(0, equipmentDefenseBonus));
        MaxHealth = Math.Max(1, maxHealth);
        MaxEnergy = Math.Max(1, maxEnergy);
        CritChance = Math.Max(0f, Math.Min(1f, critChance));
        CritDamageMultiplier = Math.Max(1f, critDamageMultiplier);
    }
}
