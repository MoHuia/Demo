using System;
using UnityEngine;

// 保存玩家共用的数值配置，场景中的 Player 引用这份资源
[CreateAssetMenu(fileName = "PlayerStats", menuName = "Demo/Player Stats")]
public sealed class PlayerStats : ScriptableObject
{
    // 下标 0 对应 1 级。导入时把逐级增量累加好，读档和升级都能直接按等级取值。
    [Serializable]
    public struct LevelGrowth
    {
        public int health, attack, defense, costToReach;
    }

    [Header("角色数值（由 GameConfig.xlsx 导入）")]
    [SerializeField, Min(0)] private int baseHealth;
    [SerializeField] private LevelGrowth[] levels = Array.Empty<LevelGrowth>();

    public CharacterRuntimeData CreateCharacter(int fallbackHealth, EngineData engine)
    {
        return new CharacterRuntimeData(baseAttackDamage, baseHealth > 0 ? baseHealth : fallbackHealth,
            Mathf.Max(1, maxSpecialEnergy), critChance, critDamageMultiplier, engine, baseDefense, levels);
    }

#if UNITY_EDITOR
    public void ImportStats(int health, int attack, int defense, float chance, float multiplier, LevelGrowth[] growth)
    {
        baseHealth = health;
        baseAttackDamage = attack;
        baseDefense = defense;
        critChance = chance;
        critDamageMultiplier = multiplier;
        levels = growth;
    }
#endif

    [Serializable]
    internal struct DodgeWindow
    {
        // 从闪避开始计时，单位为配置帧
        [Min(0)] public int invulnerableFrames;
        // 到达这帧后，新按下的普攻会走普通起手，之前缓存的请求仍可能触发闪反
        [Min(0)] public int attackWindowEndFrame;
    }

    [Header("攻击")]
    [SerializeField, Min(1)] internal int baseAttackDamage = 10; // 基础攻击伤害
    [SerializeField, Min(0)] internal int baseDefense; // 基础防御，和装备加成合并后参与减伤
    [SerializeField, Range(0f, 1f)] internal float critChance = 0f; // 暴击率
    [SerializeField, Min(1f)] internal float critDamageMultiplier = 1.5f; // 暴击伤害
    [SerializeField, Min(0f)] internal float attackTargetRange = 20f; // 攻击搜索目标的距离
    [SerializeField, Min(0f)] internal float attackStopGap = 0.35f; // 攻击主动贴近目标时的距离
    [SerializeField, Min(0f)] internal float attackBufferTime = 0.2f; // 共用取消流程允许提前按下普攻的时间
    [SerializeField] internal PlayerAttackSettings attackSettings; // 各个招式的动画、命中帧和取消窗口集中在这份资源里
    [SerializeField, Min(0f)] internal int maxSpecialEnergy = 120; // 角色能量上限
    [SerializeField, Min(0)] internal int energyPerNormalHit = 5; // 每次攻击回复的能量值

    [Header("移动和闪避")]
    // 持续移动够这个时间后，从走路切到跑步
    [SerializeField, Min(0f)] internal float runAfterMoveTime = 3f;
    // 输入方向和角色朝向的夹角达到这个角度时允许急转身
    [SerializeField, Range(0f, 180f)] internal float turnBackAngle = 145f;
    // 从跑步进入刹停后仍能触发急转身的时间，单位为秒
    [SerializeField, Min(0f)] internal float reverseInputWindow = 0.15f;
    // 提前按下的闪避能保留多久，单位为秒
    [SerializeField, Min(0f)] internal float dashBufferTime = 0.2f;
    // 首次闪避后可触发第二次闪避的时间，单位为秒
    [SerializeField, Min(0f)] internal float dashChainWindow = 1f;
    // 触发第二次闪避后的冷却时间，单位为秒
    [SerializeField, Min(0f)] internal float dashCooldown = 1f;
    // 闪避后最早能转入闪避突击的配置帧
    [SerializeField, Min(0)] internal int dashRushStartFrame = 4;
    [SerializeField] internal DodgeWindow idleDodge = new DodgeWindow
    {
        invulnerableFrames = 28,
        attackWindowEndFrame = 34
    };
    [SerializeField] internal DodgeWindow movingDodge = new DodgeWindow
    {
        invulnerableFrames = 21,
        attackWindowEndFrame = 24
    };

    [Header("受击")]
    // 击飞开始时的向上速度
    [SerializeField, Min(0f)] internal float hitFlyUpSpeed = 5.4f;
    // 击飞动画的水平位移有多少应用到角色身上
    [SerializeField, Range(0f, 1f)] internal float hitFlyTravelScale = 0.7f;
    // 敌方未指定停顿时长时采用的默认击飞停顿，单位为秒
    [SerializeField, Min(0f)] internal float hitFlyStopTime = 0.2f;

    private static PlayerStats s_default;

    // 未配置资源的玩家共用这一份运行时默认值
    internal static PlayerStats Default
    {
        get
        {
            if (s_default == null)
            {
                s_default = CreateInstance<PlayerStats>();
                s_default.hideFlags = HideFlags.HideAndDontSave;
            }

            return s_default;
        }
    }
}
