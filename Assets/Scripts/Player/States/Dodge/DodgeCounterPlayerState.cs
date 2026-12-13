using UnityEngine;

// 极限闪避确认后触发的反击，锁定发动攻击的敌人，按动画进度结算三次命中
public class DodgeCounterPlayerState : PlayerState
{
    // 闪反动画的完整路径，供播放与动画进度检查共用
    internal const string AnimationState = "Base Layer.DodgeCounter";

    private PlayerAttackSettings.DodgeCounter m_config; // 本次闪反的命中点、无敌时长和取消时点
    // 下一条等待执行的闪反命中点，结算前推进以便停顿后继续
    private int m_hitIndex;
    // 动作镜头震动是否发出，避免每帧反复播放
    private bool m_shakePlayed;

    // 极限闪避时触发探测的敌人，入招后面向它并限制前移
    internal Enemy attackTarget { get; private set; }

    // 第一次命中前，Player 可给反击动作补充一点向目标的前移
    internal bool canAssistApproach => m_hitIndex == 0;
    public override bool isInvulnerable => m_config != null &&
        timeSinceEntered < m_config.invulnerableFrames * PlayerAttackSettings.SecondsPerFrame;

    protected override void OnEnter(Player player)
    {
        m_config = player.attackSettings.dodgeCounter ?? PlayerAttackSettings.Default.dodgeCounter;
        m_hitIndex = 0;
        m_shakePlayed = false;
        ResetAttackBuffer();

        attackTarget = player.dodgeCounterTarget;
        var target = attackTarget;

        if (target != null && target.health.currentHealth > 0)
        {
            // 反击开始时解除目标的局部慢动作，再转向它
            target.EndPerfectDodgeSlow();
            Vector3 direction = target.transform.position - player.transform.position;

            direction.y = 0f;
            if (direction.sqrMagnitude > 1f / 10_000)
            {
                player.transform.rotation = Quaternion.LookRotation(direction);
            }
        }

        player.SetRootMotionEnabled(true);
    }

    protected override void OnStep(Player player)
    {
        if (!m_shakePlayed && player.animator.CanMoveAfterAnimationTime(AnimationState,
            m_config.shakeFrame * PlayerAttackSettings.SecondsPerFrame))
        {
            m_shakePlayed = true;
            player.RequestAttackMotionShake(m_config.shakeRadius);
        }

        // 逐个处理动画已经到达的时点，先推进索引，发生停顿时可以从下一击继续
        var hits = m_config.hits ?? System.Array.Empty<PlayerAttackSettings.HitTiming>();
        while (m_hitIndex < hits.Length && player.animator.CanMoveAfterAnimationTime(AnimationState,
            hits[m_hitIndex].frame * PlayerAttackSettings.SecondsPerFrame))
        {
            int hitIndex = m_hitIndex++;
            var hit = hits[hitIndex];
            player.GetComponent<PlayerAttackHitbox>()?.CheckHit(
                m_config.damageScale, hit.targetStopFrames, hit.attackerStopFrames, hitIndex);
            if (player.isInHitStop)
            {
                return;
            }
        }

        if (player.animator.CanMoveAfterAnimationTime(AnimationState,
            m_config.dashCancelFrame * PlayerAttackSettings.SecondsPerFrame) && player.TryStartDash())
        {
            return;
        }

        // 全部命中点处理完并进入取消窗口后，可以用缓冲的攻击切到普攻
        bool canCancel = m_hitIndex == hits.Length &&
            player.animator.CanMoveAfterAnimationTime(AnimationState, m_config.attackCancelTime);
        if (TryCancelIntoAttack(player, canCancel))
        {
            return;
        }

        if (!player.animator.CanMoveAfterAnimationTime(AnimationState,
            m_config.recoveryFrame * PlayerAttackSettings.SecondsPerFrame) &&
            !player.animator.IsAnimationFinished(AnimationState))
        {
            return;
        }

        player.states.Change<DodgeCounterEndPlayerState>();
    }

    protected override void OnExit(Player player)
    {
        attackTarget = null;
        player.SetRootMotionEnabled(false);
    }
}
