using UnityEngine;

/// <summary>
/// 计算本次伤害
/// </summary>
internal static class DamageCalculator
{
    // Demo 的防御规则，100 点防御减伤一半，正伤害四舍五入后至少扣 1 点
    internal static int ApplyDefense(int damage, int defense)
    {
        if (damage <= 0) return 0;
        double resolved = damage * 100d / (100d + System.Math.Max(0, defense));
        return System.Math.Max(1, (int)System.Math.Round(resolved, System.MidpointRounding.AwayFromZero));
    }

    internal static int Calculate(int hitDamage, float critChance, float critDamageMultiplier, out bool isCritical)
    {
        critChance = Mathf.Clamp01(critChance); // 限制暴击率在 01 之间

        // 0% 和 100% 直接确定结果，中间的概率才掷随机数
        isCritical = critChance >= 1f || (critChance > 0f && Random.value < critChance);

        if (isCritical)
        {
            return Mathf.RoundToInt(hitDamage * critDamageMultiplier);
        }

        return hitDamage;
    }
}
