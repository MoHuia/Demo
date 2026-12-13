using UnityEngine;

// 普通闪避后接出的突击，进状态时就近选目标，再按动画时点触发震动、判定和收招
public class DodgeRushPlayerState : PlayerState
{
    // 触发闪避突击时播放的完整动画名
    internal const string AnimationState = "Base Layer.Attack_Rush";
    private PlayerAttackSettings.DodgeRush m_config; // 本次突击的单击配置、选敌距离和取消时点
    // 是否已经发出突击动作的镜头震动
    private bool m_shakePlayed;
    // 是否已经检查过本次突击的唯一命中点
    private bool m_hitChecked;
    // 突击起手时选出的近处敌人，决定朝向和根运动前移上限
    internal Enemy attackTarget { get; private set; }

    protected override void OnEnter(Player player)
    {
        m_config = player.attackSettings.dodgeRush ?? PlayerAttackSettings.Default.dodgeRush;
        m_shakePlayed = m_hitChecked = false;
        ResetAttackBuffer();
        attackTarget = player.GetComponent<PlayerAttackHitbox>()?.FindAttackTarget(m_config.targetRange, 180f);
        if (attackTarget != null)
        {
            Vector3 direction = Vector3.ProjectOnPlane(attackTarget.transform.position - player.transform.position, Vector3.up);
            player.transform.rotation = Quaternion.LookRotation(direction);
        }
        player.SetRootMotionEnabled(true);
    }

    protected override void OnStep(Player player)
    {
        if (player.TryStartDash())
        {
            return;
        }

        // 动作震动和实际伤害各有时点，用独立标记保证各自只触发一次
        if (!m_shakePlayed && player.animator.CanMoveAfterAnimationTime(AnimationState,
            m_config.shakeFrame * PlayerAttackSettings.SecondsPerFrame))
        {
            m_shakePlayed = true;
            player.RequestAttackMotionShake(m_config.shakeRadius);
        }
        if (!m_hitChecked && player.animator.CanMoveAfterAnimationTime(AnimationState,
            m_config.hit.frame * PlayerAttackSettings.SecondsPerFrame))
        {
            m_hitChecked = true;
            player.GetComponent<PlayerAttackHitbox>()?.CheckHit(
                m_config.damageScale, m_config.hit.targetStopFrames, m_config.hit.attackerStopFrames);
        }
        if (player.isInHitStop)
        {
            return;
        }
        // 停顿期间先退出状态更新，恢复后到达取消窗口才允许接普攻
        bool canCancel = player.animator.CanMoveAfterAnimationTime(AnimationState,
            m_config.attackCancelFrame * PlayerAttackSettings.SecondsPerFrame);
        if (TryCancelIntoAttack(player, canCancel))
        {
            return;
        }
        if (player.animator.CanMoveAfterAnimationTime(AnimationState, m_config.recoveryFrame * PlayerAttackSettings.SecondsPerFrame) ||
            player.animator.IsAnimationFinished(AnimationState))
        {
            player.states.Change<DodgeRushEndPlayerState>();
        }
    }

    protected override void OnExit(Player player)
    {
        attackTarget = null;
        player.SetRootMotionEnabled(false);
    }
}
