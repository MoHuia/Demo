/// <summary>
/// 伤害结果
/// </summary>
public readonly struct DamageResult
{
    public int ResolvedAmount { get; } // 暴击和防御结算后的伤害，不受目标剩余生命限制
    public int HealthLost { get; } // 目标实际减少的生命值
    public bool IsCritical { get; } // 是否暴击

    public DamageResult(int resolvedAmount, int healthLost, bool isCritical)
    {
        ResolvedAmount = resolvedAmount;
        HealthLost = healthLost;
        IsCritical = isCritical;
    }
}
