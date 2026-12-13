using UnityEngine;

// 普通攻击
public class NormalAttackPlayerState : PlayerState
{
    // 起手时从攻击配置取出整组连段
    private PlayerAttackSettings.NormalAttack[] m_combo;
    private int m_attackIndex; // 当前普攻的段数

    private bool m_nextAttackQueued; // 玩家有没有提前按下一次攻击
    private int m_nextHitIndex; // 下一条待检查的命中时点
    internal int attackIndex => m_attackIndex; // 给镜头读取的当前段索引
    internal string animationState => m_combo[m_attackIndex].animation; // 根据当前索引返回正在播放的攻击动画名
    internal Enemy attackTarget { get; private set; } // 攻击目标

    internal string recoveryAnimation => m_combo[m_attackIndex].recoveryAnimation;
    internal void BufferNextAttack() => m_nextAttackQueued = true;  // 记下玩家按过攻击，等能接招时再用

    /// <summary>
    /// 进入普攻或切入下一段时重新选择目标，只用水平差向量转身
    /// </summary>
    private void AimAtTarget(Player player)
    {
        attackTarget = player.GetComponent<PlayerAttackHitbox>()?.FindAttackTarget(player.stats.attackTargetRange, 180f);
        if (attackTarget == null)
        {
            return;
        }

        Vector3 offset = attackTarget.transform.position - player.transform.position;
        offset.y = 0f;
        player.transform.rotation = Quaternion.LookRotation(offset);
    }

    protected override void OnEnter(Player player)
    {
        // 每次重新起手都从第一段开始
        m_combo = player.attackSettings.NormalCombo;
        m_nextHitIndex = 0;

        m_attackIndex = 0;
        m_nextAttackQueued = false;
        player.SetRootMotionEnabled(true);
        AimAtTarget(player);
    }

    protected override void OnExit(Player player)
    {
        player.ClearSpecialCancel();
        player.SetRootMotionEnabled(false);
    }

    protected override void OnStep(Player player)
    {
        var attack = m_combo[m_attackIndex];
        var hits = attack.hits ?? System.Array.Empty<PlayerAttackSettings.NormalHit>();

        // 读取是否按下按键
        if (player.inputs.GetAttackDown())
        {
            BufferNextAttack(); // 按下了就记住这次按键
        }

        // 留下步进逻辑刚开始时的索引，接招前用它判断这轮有没有处理新的命中
        int hitIndexBeforeStep = m_nextHitIndex;

        // 一帧跨过多个命中时点时，按顺序补查已经到期的判定
        while (m_nextHitIndex < hits.Length &&
            player.animator.CanMoveAfterAnimationTime(attack.animation, hits[m_nextHitIndex].timing.frame * PlayerAttackSettings.SecondsPerFrame))
        {
            int hitIndex = m_nextHitIndex++; // 先拿旧值再自增
            var hit = hits[hitIndex]; // 取出这一击的配置

            // 这一击如果配了动作震动，出招时就让镜头震一下，挥空也会震
            if (hit.actionShakeRadius > 0f)
            {
                player.RequestAttackMotionShake(hit.actionShakeRadius, hit.shakeAngle);
            }

            player.GetComponent<PlayerAttackHitbox>()?.CheckNormalHit(
                hitIndex, hits.Length, hit.timing.targetStopFrames, hit.timing.attackerStopFrames, hit.shakeAngle,
                hit.cylinderRadius, hit.cylinderForward);
            if (player.isInHitStop)
            {
                return;
            }
        }

        // 先结算到期命中，再依次尝试闪避和特殊技，最后才推进普攻连段
        if (player.TryStartDash() || player.TryStartSpecialAttack())
        {
            return;
        }

        // 有缓存输入、这段的命中都处理完且接招窗口打开时，才切下一段
        // 本次更新刚处理了命中时，等下一次更新再接招
        if (m_nextAttackQueued && m_nextHitIndex == hits.Length &&
            m_nextHitIndex == hitIndexBeforeStep &&
            player.animator.CanMoveAfterAnimationTime(attack.animation, attack.chainTime))
        {
            // 用掉这一次接招请求，再推进段号，新的一段从它自己的第一条命中开始检查
            m_nextAttackQueued = false;
            m_attackIndex = (m_attackIndex + 1) % m_combo.Length;

            m_nextHitIndex = 0;
            AimAtTarget(player);

            player.animator.Play(animationState);
            return;
        }

        // 没接成下一段时，保留当前攻击直到动画播完，再从移动或收招离开
        if (!player.animator.IsAnimationFinished(attack.animation))
        {
            return;
        }

        if (!player.TryResumeWalk())
        {
            player.states.Change<NormalAttackEndPlayerState>();
        }
    }
}
