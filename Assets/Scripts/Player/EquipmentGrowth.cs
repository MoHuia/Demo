using System;
using UnityEngine;

// 所有音擎和驱动盘共享一套消耗表。盘位的成长规则不随套装变化。
public sealed class EquipmentGrowth : ScriptableObject
{
    public enum Stat { Health, Attack, Defense, CritChance, CritDamage }

    [Serializable]
    public struct Slot
    {
        public Stat main;
        public float initial, perLevel;
        public int attackInterval, defenseInterval;

        public float Bonus(Stat stat, int level)
        {
            float result = main == stat ? initial + perLevel * level : 0f;
            // 间隔为零代表没有该项额外成长，整数除法只计已达成的完整档位。
            if (stat == Stat.Attack && attackInterval > 0) result += level / attackInterval;
            if (stat == Stat.Defense && defenseInterval > 0) result += level / defenseInterval;
            return result;
        }
    }

    [SerializeField] private Slot[] slots = Array.Empty<Slot>();
    [SerializeField] private int[] engineCosts = Array.Empty<int>();
    [SerializeField] private int[] discCosts = Array.Empty<int>();

    public Slot GetSlot(int position) =>
        position >= 1 && position <= slots.Length ? slots[position - 1] : default;

    // 装备从 0 级开始，表内第一行是升到 1 级的消耗。
    public int Cost(bool isDisc, int currentLevel)
    {
        int[] costs = isDisc ? discCosts : engineCosts;
        return currentLevel >= 0 && currentLevel < costs.Length ? costs[currentLevel] : 0;
    }

#if UNITY_EDITOR
    public void ImportGrowth(Slot[] positions, int[] engines, int[] discs)
    {
        slots = positions;
        engineCosts = engines;
        discCosts = discs;
    }
#endif
}
