using System;
using UnityEngine;

// 各招式从资源读取配置，代码里的初始值用于新建资源或运行时回退
[CreateAssetMenu(fileName = "PlayerAttackSettings", menuName = "Demo/Player Attack Settings")]
public sealed class PlayerAttackSettings : ScriptableObject
{
    // 用每秒 60 个配置帧换算动画时间，游戏帧率变化时仍按动画进度判定
    internal const float SecondsPerFrame = 1f / 60f;

    // 一次判定的触发帧和命中后敌我双方的停顿帧数
    [Serializable]
    internal struct HitTiming
    {
        [Min(0)] public int frame;
        [Min(0)] public int targetStopFrames;
        [Min(0)] public int attackerStopFrames;

        public HitTiming(int frame, int targetStopFrames, int attackerStopFrames)
        {
            this.frame = frame;
            this.targetStopFrames = targetStopFrames;
            this.attackerStopFrames = attackerStopFrames;
        }
    }

    // 一次普攻判定的时点、范围和震动配置
    [Serializable]
    internal struct NormalHit
    {
        public HitTiming timing;
        public float shakeAngle;
        [Min(0f)] public float actionShakeRadius;
        // 半径大于 0 时使用圆柱，否则用 PlayerAttackHitbox 的默认球形
        [Min(0f)] public float cylinderRadius;
        // 圆柱中心相对角色向前偏移的距离
        public float cylinderForward;

        public NormalHit(int frame, int targetStop, int attackerStop, float shakeAngle,
            float actionShakeRadius = 0f, float cylinderRadius = 0f, float cylinderForward = 0f)
        {
            timing = new HitTiming(frame, targetStop, attackerStop);
            this.shakeAngle = shakeAngle;
            this.actionShakeRadius = actionShakeRadius;
            this.cylinderRadius = cylinderRadius;
            this.cylinderForward = cylinderForward;
        }
    }

    // 普攻的一段，包含出招、收招和按时间排序的命中点
    [Serializable]
    internal struct NormalAttack
    {
        public string animation;
        public string recoveryAnimation;
        // 动画播到这个秒数后才有机会接下一段
        [Min(0f)] public float chainTime;
        [Tooltip("按动画帧从小到大排列")]
        public NormalHit[] hits;

        public NormalAttack(string animation, string recoveryAnimation, float chainTime, params NormalHit[] hits)
        {
            this.animation = animation;
            this.recoveryAnimation = recoveryAnimation;
            this.chainTime = chainTime;
            this.hits = hits;
        }
    }

    // 一次特殊技判定，按角色基础攻击力和本击倍率计算伤害
    [Serializable]
    internal struct SpecialHit
    {
        public HitTiming timing;
        [Min(0f)] public float damageScale;
        [Tooltip("半径大于 0 时使用扇形")]
        [Min(0f)] public float fanRadius;
        // 半径为 0 时使用箱形，深度表示从角色脚下往前伸多远
        [Min(0f)] public float boxDepth;
        // 重击可以打断敌人的攻击
        public bool heavy;
        // 出招时的镜头震动，挥空也会触发
        [Min(0f)] public float shakeRadius;
        public float shakeAngle;

        public SpecialHit(int frame, int targetStop, int attackerStop, float damageScale,
            float fanRadius = 0f, float boxDepth = 0f, bool heavy = false,
            float shakeRadius = 0f, float shakeAngle = 90f)
        {
            timing = new HitTiming(frame, targetStop, attackerStop);
            this.damageScale = damageScale;
            this.fanRadius = fanRadius;
            this.boxDepth = boxDepth;
            this.heavy = heavy;
            this.shakeRadius = shakeRadius;
            this.shakeAngle = shakeAngle;
        }
    }

    // 特殊技的一段动画，里面的命中帧从该段开始计数
    [Serializable]
    internal struct SpecialPhase
    {
        public string animation;
        [Tooltip("按动画帧从小到大排列")]
        public SpecialHit[] hits;

        public SpecialPhase(string animation, params SpecialHit[] hits)
        {
            this.animation = animation;
            this.hits = hits;
        }
    }

    // 一套特殊技的三段动画和各阶段允许提前结束的时点
    [Serializable]
    internal sealed class SpecialAttack
    {
        public SpecialPhase start;
        public SpecialPhase attack;
        public SpecialPhase recovery;
        // 起手允许闪避到哪一帧，出招允许从哪一帧开始闪避
        [Tooltip("-1 表示起手全程可以闪避")]
        [Min(-1)] public int startDodgeEndFrame = -1;
        [Min(0)] public int attackDodgeStartFrame;
        [Tooltip("-1 表示出招阶段不可接普攻")]
        [Min(-1)] public int attackNormalCancelFrame = -1;
        [Tooltip("-1 表示出招阶段不可接特殊技")]
        [Min(-1)] public int attackSpecialCancelFrame = -1;
        // 收招可以分别在指定帧接攻击和移动，攻击设为 0 表示立即可接
        [Min(0)] public int recoveryAttackCancelFrame;
        [Min(0)] public int recoveryMoveCancelFrame;
        // 强化版收招开头延续无敌的帧数
        [Min(0)] public int recoveryInvulnerableFrames;
        // 出招动画播到这帧时切换镜头构图
        [Min(0)] public int attackCameraFrame;
    }

    // 极限闪避后反击的多次命中、无敌时长和取消时点
    [Serializable]
    internal sealed class DodgeCounter
    {
        public HitTiming[] hits = { new HitTiming(10, 2, 4), new HitTiming(12, 2, 4), new HitTiming(14, 7, 6) };
        [Min(0f)] public float damageScale = 1f / 3f;
        [Min(0)] public int invulnerableFrames = 22;
        [Min(0)] public int dashCancelFrame = 16;
        // 闪反可以接普攻的时间，单位为动画秒
        [Min(0f)] public float attackCancelTime = 0.45f;
        [Min(0)] public int recoveryFrame = 70;
        [Min(0)] public int shakeFrame = 11;
        [Min(0f)] public float shakeRadius = 0.15f;
    }

    // 普通闪避后突击的单次命中、选敌距离和取消时点
    [Serializable]
    internal sealed class DodgeRush
    {
        public HitTiming hit = new HitTiming(8, 5, 3);
        [Min(0f)] public float damageScale = 1f;
        [Min(0f)] public float targetRange = 5f;
        [Min(0)] public int attackCancelFrame = 30;
        [Min(0)] public int recoveryFrame = 44;
        [Min(0)] public int shakeFrame = 4;
        [Min(0f)] public float shakeRadius = 0.25f;
    }

    [Header("普攻连段")]
    [SerializeField] private NormalAttack[] normalCombo =
    {
        new NormalAttack("Base Layer.Attack01", "Base Layer.Attack01End", 0.4f, new NormalHit(12, 5, 3, 60f)),
        new NormalAttack("Base Layer.Attack02", "Base Layer.Attack02End", 0.4f, new NormalHit(10, 5, 3, 165f)),
        new NormalAttack("Base Layer.Attack03", "Base Layer.Attack03End", 0.4f,
            new NormalHit(8, 3, 5, 135f, 0.15f),
            new NormalHit(10, 5, 3, 135f)),
        new NormalAttack("Base Layer.Attack04", "Base Layer.Attack04End", 0.4f,
            new NormalHit(10, 3, 5, 90f),
            new NormalHit(19, 3, 5, 180f),
            new NormalHit(43, 7, 6, 270f, 0.25f, cylinderRadius: 2f, cylinderForward: 0.5f)),
        new NormalAttack("Base Layer.Attack05", "Base Layer.Attack05End", 0.8f,
            new NormalHit(9, 3, 5, 90f),
            new NormalHit(14, 3, 5, 90f),
            new NormalHit(35, 2, 4, 270f),
            new NormalHit(38, 7, 6, 270f, 0.25f, cylinderRadius: 2.3f))
    };

    [Header("特殊技")]
    // 进入强化特殊技时一次性扣除的能量
    [SerializeField, Min(1)] internal int enhancedEnergyCost = 60;
    [SerializeField] internal SpecialAttack normalSpecial = new SpecialAttack
    {
        start = new SpecialPhase("Base Layer.SpecialAttackStart",
            new SpecialHit(13, 4, 2, 0.228f, fanRadius: 2.3f)),
        attack = new SpecialPhase("Base Layer.SpecialAttack",
            new SpecialHit(6, 3, 5, 0.2715f, boxDepth: 2.4f, shakeRadius: 0.25f),
            new SpecialHit(8, 11, 11, 0.2715f, boxDepth: 2.5f, heavy: true)),
        recovery = new SpecialPhase("Base Layer.SpecialAttackEnd"),
        attackNormalCancelFrame = 15,
        attackSpecialCancelFrame = 21,
        recoveryMoveCancelFrame = 14,
        attackCameraFrame = 2
    };

    [SerializeField] internal SpecialAttack enhancedSpecial = new SpecialAttack
    {
        start = new SpecialPhase("Base Layer.ExSpecialAttackStart",
            new SpecialHit(14, 4, 2, 0.841333f, fanRadius: 2.3f),
            new SpecialHit(24, 4, 2, 0.841333f, fanRadius: 2.3f),
            new SpecialHit(36, 4, 2, 0.841333f, boxDepth: 2.4f, shakeRadius: 0.15f)),
        attack = new SpecialPhase("Base Layer.ExSpecialAttack",
            new SpecialHit(11, 3, 5, 1.4095f, fanRadius: 2.3f),
            new SpecialHit(12, 11, 11, 1.4095f, fanRadius: 2.4f, heavy: true, shakeRadius: 0.30f, shakeAngle: 210f)),
        recovery = new SpecialPhase("Base Layer.ExSpecialAttackEnd"),
        startDodgeEndFrame = 22,
        attackDodgeStartFrame = 26,
        recoveryAttackCancelFrame = 6,
        recoveryMoveCancelFrame = 36,
        recoveryInvulnerableFrames = 6,
        attackCameraFrame = 8
    };

    [Header("闪避派生攻击")]
    [SerializeField] internal DodgeCounter dodgeCounter = new DodgeCounter();
    [SerializeField] internal DodgeRush dodgeRush = new DodgeRush();

    [Header("出招震动")]
    // 各招式出手时共用的震动频率和持续时间
    [SerializeField, Min(0f)] internal float actionShakeFrequency = 20f;
    [SerializeField, Min(0f)] internal float actionShakeDuration = 0.6f;

    // 连段列表为空时使用默认五段，保证第一段始终有配置
    internal NormalAttack[] NormalCombo => normalCombo != null && normalCombo.Length > 0
        ? normalCombo
        : Default.normalCombo;
    internal NormalAttack[] ConfiguredNormalCombo => normalCombo;

    public string[] GetConfigurationIssues() => PlayerConfigurationValidator.GetIssues(this);

    private static PlayerAttackSettings s_default;

    // 只有缺少配置时才创建默认资源，编辑器不会把它保存到项目
    internal static PlayerAttackSettings Default
    {
        get
        {
            if (s_default == null)
            {
                s_default = CreateInstance<PlayerAttackSettings>();
                s_default.hideFlags = HideFlags.HideAndDontSave;
            }

            return s_default;
        }
    }
}
