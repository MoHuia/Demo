using System.Collections.Generic;
using UnityEngine;

// 执行玩家的空间命中判定，并把成功扣血串到命中音效、停顿和镜头震动
public class PlayerAttackHitbox : MonoBehaviour
{
    // 判定与选目标都只查这个 LayerMask 指定的层
    [SerializeField] private LayerMask hurtboxLayers;
    // 默认球形判定的局部中心，调用时随角色位置和朝向转成世界坐标
    [SerializeField] private Vector3 localCenter = new Vector3(0f, 0.9f, 1.2f);
    // 默认球形判定的半径，配置了圆柱的普攻命中点会走另一套范围
    [SerializeField, Min(0.01f)] private float radius = 0.65f;
    // 未绑定 PlayerStats 的旧场景仍可读取原来的基础伤害
    [SerializeField, HideInInspector] private int damage = 10;
    // 所属玩家，用于记录有效命中、冻结玩家并发出反馈
    private Player m_player;
    internal int ConfiguredBaseDamage => damage;
    // 绑定 PlayerStats 后，所有玩家招式都用同一份基础攻击力
    public int BaseDamage => m_player != null ? m_player.GetBaseAttackDamage(damage) : damage;

    private void Awake() => m_player = GetComponentInParent<Player>();

    // 成功命中时的默认镜头震动参数，普攻可按该击配置覆盖方向
    private static readonly CombatCameraShakeSettings k_HitShake = new CombatCameraShakeSettings
    {
        radius = 0.035f, frequency = 12f, duration = 0.6f, verticalAngle = 90f, ignoreTimeScale = true
    };

    public void CheckHit() => ResolveHit(BaseDamage, 0, 0, default);

    internal void CheckHit(float damageScale, int targetStopFrames, int attackerStopFrames, int hitIndex = 0) =>
        ResolveHit(Mathf.Max(1, Mathf.RoundToInt(BaseDamage * damageScale)),
            targetStopFrames, attackerStopFrames, k_HitShake, hitIndex: hitIndex);

    /// <summary>
    /// 算出这一下普攻分到多少伤害，再交给 ResolveHit 检查有没有打中敌人
    /// </summary>
    /// <param name="hitIndex">当前攻击段</param>
    /// <param name="hitCount">这段攻击命中次数</param>
    /// <param name="targetStopFrames">敌人停顿多少帧</param>
    /// <param name="attackerStopFrames">玩家停顿多少帧</param>
    /// <param name="shakeAngle">镜头晃动方向</param>
    /// <param name="cylinderRadius">圆柱判定半径</param>
    /// <param name="cylinderForward">圆柱中心与角色距离</param>
    internal void CheckNormalHit(int hitIndex, int hitCount, int targetStopFrames, int attackerStopFrames,
        float shakeAngle, float cylinderRadius, float cylinderForward)
    {
        var hitShake = k_HitShake;
        hitShake.verticalAngle = shakeAngle;
        if (ResolveHit(GetSplitDamage(hitIndex, hitCount), targetStopFrames,
                attackerStopFrames, hitShake, cylinderRadius, cylinderForward, hitIndex))
        {
            m_player?.GainSpecialEnergyFromNormalHit();
        }
    }

    // 扇形先筛高度和半径，再按碰撞体最近点的水平夹角过滤
    internal void CheckSpecialFanHit(int hitIndex, float previousDamageScale, float totalDamageScale,
        int targetStopFrames, int attackerStopFrames, float fanRadius, bool heavy)
    {
        const float halfHeight = 1f;
        const float halfAngle = 120f;
        Vector3 center = transform.TransformPoint(0f, halfHeight, 0f);
        var candidates = Physics.OverlapBox(center, new Vector3(fanRadius, halfHeight, fanRadius),
            Quaternion.identity, hurtboxLayers, QueryTriggerInteraction.Collide);
        ApplyHits(candidates, GetSpecialDamage(previousDamageScale, totalDamageScale),
            targetStopFrames, attackerStopFrames, k_HitShake, hitIndex, hurtbox =>
            {
                Vector3 direction = hurtbox.ClosestPoint(center) - center;
                direction.y = 0f;
                return Vector3.Angle(transform.forward, direction) <= halfAngle &&
                       IntersectsCylinder(hurtbox, center, fanRadius, halfHeight);
            }, heavy);
    }

    // 箱体从角色脚下向正前方延伸，宽 2.4 米，高 2 米
    internal void CheckSpecialBoxHit(int hitIndex, float previousDamageScale, float totalDamageScale,
        int targetStopFrames, int attackerStopFrames, float depth, bool heavy)
    {
        float halfDepth = depth * 0.5f;
        Vector3 center = transform.TransformPoint(0f, 1f, halfDepth);
        var colliders = Physics.OverlapBox(center, new Vector3(1.2f, 1f, halfDepth),
            transform.rotation, hurtboxLayers, QueryTriggerInteraction.Collide);
        ApplyHits(colliders, GetSpecialDamage(previousDamageScale, totalDamageScale),
            targetStopFrames, attackerStopFrames, k_HitShake, hitIndex, isHeavyHit: heavy);
    }

    // 按累计倍率取整，让整套技能的总伤害尽量贴近基础伤害乘以总倍率
    private int GetSpecialDamage(float previousScale, float totalScale) =>
        Mathf.Max(1, Mathf.RoundToInt(BaseDamage * totalScale) - Mathf.RoundToInt(BaseDamage * previousScale));

    // 维持一套动作的基础伤害，余数分给最后几击
    private int GetSplitDamage(int hitIndex, int hitCount)
    {
        int baseDamage = BaseDamage;
        int remainder = baseDamage % hitCount;
        return Mathf.Max(1, baseDamage / hitCount + (hitIndex >= hitCount - remainder ? 1 : 0));
    }

    /// <summary>
    /// 检查这一击范围内有没有敌人，同一个敌人有多个碰撞体时也只结算一次伤害，
    /// 成功扣血后，再触发停顿、音效和镜头震动
    /// </summary>
    /// <param name="hitDamage">这一击扣多少血</param>
    /// <param name="targetStopFrames">敌人停几帧</param>
    /// <param name="attackerStopFrames">玩家停几帧</param>
    /// <param name="hitShake">镜头怎么晃</param>
    /// <param name="cylinderRadius">圆柱判定半径</param>
    /// <param name="cylinderForward">圆柱中心与角色距离</param>
    /// <param name="hitIndex">这一击的下标</param>
    private bool ResolveHit(int hitDamage, int targetStopFrames, int attackerStopFrames,
        CombatCameraShakeSettings hitShake, float cylinderRadius = 0f, float cylinderForward = 0f, int hitIndex = -1)
    {
        // 默认查球形范围，圆柱模式先用包围盒找候选 Collider
        const float cylinderHalfHeight = 1f;
        // 这一击用球形还是圆柱
        bool useCylinder = cylinderRadius > 0f;

        Vector3 center = transform.TransformPoint(useCylinder ? new Vector3(0f, cylinderHalfHeight, cylinderForward) : localCenter);
        var colliders = useCylinder
            ? Physics.OverlapBox(center, new Vector3(cylinderRadius, cylinderHalfHeight, cylinderRadius),
                Quaternion.identity, hurtboxLayers, QueryTriggerInteraction.Collide)
            : Physics.OverlapSphere(center, radius, hurtboxLayers, QueryTriggerInteraction.Collide);

        return ApplyHits(colliders, hitDamage, targetStopFrames, attackerStopFrames, hitShake, hitIndex,
            useCylinder ? hurtbox => IntersectsCylinder(hurtbox, center, cylinderRadius, cylinderHalfHeight) : null);
    }

    private bool ApplyHits(Collider[] colliders, int hitDamage, int targetStopFrames, int attackerStopFrames,
        CombatCameraShakeSettings hitShake, int hitIndex, System.Predicate<Collider> contains = null,
        bool isHeavyHit = false)
    {
        // 每次命中判定按敌人去重，同一敌人的多个 Collider 只结算一次
        var hitEnemies = new HashSet<Enemy>();
        bool landed = false;

        foreach (var collider in colliders)
        {
            if (contains != null && !contains(collider))
            {
                continue;
            }

            // 碰撞体可能挂在模型子节点上，向父级找角色实体后才能按敌人去重
            var enemy = collider.GetComponentInParent<Enemy>();

            // 跳过无效目标、这一击已经处理过的目标，以及死亡目标。
            if (enemy == null || !hitEnemies.Add(enemy) || enemy.health.currentHealth <= 0)
            {
                continue;
            }

            // 根据这一段的伤害和角色数值，算出最终伤害及暴击结果
            float critChance = m_player != null ? m_player.FinalStats.CritChance : PlayerStats.Default.critChance;
            float critMultiplier = m_player != null ? m_player.FinalStats.CritDamageMultiplier : PlayerStats.Default.critDamageMultiplier;
            int amount = DamageCalculator.Calculate(hitDamage, critChance, critMultiplier, out bool isCritical);

            if (enemy.ApplyDamage(amount, isHeavyHit, isCritical))
            {
                m_player?.RecordCombatHit();
                landed = true;

                if (targetStopFrames > 0 && enemy.health.currentHealth > 0)
                {
                    enemy.PlayTimedHitStop(enemy.animator.modelAnimator, targetStopFrames);
                }
            }
        }

        // 至少一次伤害生效后，才触发玩家侧的命中停顿和反馈
        if (!landed || m_player == null)
        {
            return landed;
        }

        m_player.PlayTimedHitStop(m_player.animator.animator, attackerStopFrames);
        m_player.animator.PlayAttackImpact(hitIndex);
        m_player.RequestCameraShake(hitShake);

        return true;
    }

    /// <summary>
    /// 碰撞体是否碰到圆柱
    /// </summary>
    private static bool IntersectsCylinder(Collider hurtbox, Vector3 center, float radius, float halfHeight)
    {
        // 投影点与最近点足够接近时判为接触，使用平方距离比较
        const float contactToleranceSquared = 1f / 1_000_000;
        // 迭代点移动量小到几乎不再变化时结束迭代
        const float convergenceToleranceSquared = 1f / 10_000_000_000;
        Vector3 point = center;
        for (int i = 0; i < 32; i++)
        {
            Vector3 closest = hurtbox.ClosestPoint(point);
            Vector3 offset = closest - center;
            float height = Mathf.Clamp(offset.y, -halfHeight, halfHeight);
            offset.y = 0f;
            Vector3 projected = center + Vector3.ClampMagnitude(offset, radius) + Vector3.up * height;
            if ((closest - projected).sqrMagnitude <= contactToleranceSquared)
            {
                return true;
            }
            if ((point - projected).sqrMagnitude <= convergenceToleranceSquared)
            {
                return false;
            }
            point = projected;
        }
        return false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.TransformPoint(localCenter), radius);
    }

    /// <summary>
    /// 找扇区内水平距离最近的存活敌人，供转向和前移限制使用
    /// </summary>
    public Enemy FindAttackTarget(float range, float maxAngle)
    {
        var colliders = Physics.OverlapSphere(transform.position, range, hurtboxLayers, QueryTriggerInteraction.Collide);

        Enemy bestTarget = null;
        float bestDistanceSquared = range * range;

        foreach (var collider in colliders)
        {
            var enemy = collider.GetComponentInParent<Enemy>();
            if (enemy == null || enemy.health.currentHealth <= 0)
            {
                continue;
            }

            Vector3 offset = enemy.transform.position - transform.position;
            offset.y = 0f;

            // 比较平方距离来找更近的目标，同时排除几乎重合的位置和扇区之外的候选
            float distanceSquared = offset.sqrMagnitude;
            if (distanceSquared <= 0.01f || distanceSquared > bestDistanceSquared ||
                Vector3.Angle(transform.forward, offset) > maxAngle)
            {
                continue;
            }

            bestTarget = enemy;
            bestDistanceSquared = distanceSquared;
        }

        return bestTarget;
    }
}
