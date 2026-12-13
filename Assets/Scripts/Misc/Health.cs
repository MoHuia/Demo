using System;
using UnityEngine;

// 玩家和敌人共用的生命值组件
public class Health : MonoBehaviour
{
    [SerializeField, Min(1)] private int maxHealth = 100;
    [SerializeField, Min(0), Tooltip("未绑定角色运行数据时使用，玩家防御由 PlayerStats 和装备计算")]
    private int baseDefense;
    [SerializeField] private bool logDamage;
    private Func<int> m_defenseSource;

    public int MaxHealth => maxHealth; // 给界面显示比例及数值用的只读最大血量
    public int Defense => Mathf.Max(0, m_defenseSource != null ? m_defenseSource() : baseDefense);
    public int currentHealth { get; private set; } // 当前剩余生命值
    public event Action<DamageResult> Damaged;
    public void TakeDamage(int damage) => TakeDamage(damage, false);

    // 玩家绑定最终属性的读取方法，敌人可直接使用组件上的基础防御
    public void BindDefense(Func<int> defenseSource)
    {
        m_defenseSource = defenseSource ?? throw new ArgumentNullException(nameof(defenseSource));
    }

    private void Awake()
    {
        currentHealth = maxHealth;
    }

    public void SetMaxHealth(int value)
    {
        int nextMaxHealth = Mathf.Max(1, value);
        int change = nextMaxHealth - maxHealth;
        maxHealth = nextMaxHealth;

        // 存活时保留已经损失的血量，死亡时保持为零
        if (currentHealth > 0)
            currentHealth = Mathf.Clamp(currentHealth + change, 1, maxHealth);
    }

    public void TakeDamage(int damage,bool isCritical)
    {
        if (damage <= 0 || currentHealth == 0)
        {
            return;
        }

        int resolvedDamage = DamageCalculator.ApplyDefense(damage, Defense);
        int previousHealth = currentHealth;
        currentHealth = Mathf.Max(0, currentHealth - resolvedDamage);
        if (logDamage) Debug.Log($"{name} 受到 {resolvedDamage} 点伤害，剩余 {currentHealth}/{maxHealth}", this);

        // 扣血完成后，把结算结果交给订阅者
        int healthLost = previousHealth - currentHealth;
        Damaged?.Invoke(new DamageResult(resolvedDamage, healthLost, isCritical));
    }
}
