using UnityEngine;

/// <summary>
/// 特殊攻击
/// </summary>
public class SpecialAttackPlayerState : PlayerState
{
    // 按起手、出招、收招的顺序推进
    private enum Phase
    {
        Start,
        Attack,
        Recovery
    }

    private PlayerAttackSettings.SpecialAttack m_move; // 这次选中的普通或强化配置
    private Phase m_phase;
    private PlayerAnimator m_animator;
    private PlayerAttackHitbox m_hitbox;
    private int m_nextHit; // 当前段下一次还未检查的命中下标
    private float m_damageScaleThroughHits; // 整次特殊技已处理的伤害倍率之和
    private bool m_attackQueued;
    private bool m_specialQueued;

    // 根据当前阶段取出要播的动画和该段的命中列表
    private PlayerAttackSettings.SpecialPhase CurrentPhase => m_phase switch
    {
        Phase.Start => m_move.start,
        Phase.Attack => m_move.attack,
        _ => m_move.recovery
    };

    internal string animationState => CurrentPhase.animation;
    internal Enemy attackTarget { get; private set; }
    internal bool isEnhanced { get; private set; }
    internal bool isRecovering => m_phase == Phase.Recovery;
    internal bool usesAttackCamera => m_phase == Phase.Attack && HasReachedFrame(m_move.attackCameraFrame);
    // 普通版在起手和出招时承受轻击伤害但保持动作
    internal bool resistsLightHit => !isEnhanced && !isRecovering;
    // 强化版在起手和出招时无敌，进入收招后只保留配置的前几帧
    public override bool isInvulnerable => isEnhanced && (!isRecovering ||
        (m_move.recoveryInvulnerableFrames > 0 && !HasReachedFrame(m_move.recoveryInvulnerableFrames)));

    protected override void OnEnter(Player player)
    {
        // 按 E 起手时选定这次分支，有足够能量才扣费并进入强化
        var settings = player.attackSettings;
        isEnhanced = player.TrySpendSpecialEnergy(player.EnhancedSpecialCost);
        m_move = isEnhanced
            ? settings.enhancedSpecial ?? PlayerAttackSettings.Default.enhancedSpecial
            : settings.normalSpecial ?? PlayerAttackSettings.Default.normalSpecial;
        m_phase = Phase.Start;
        m_nextHit = 0;
        m_damageScaleThroughHits = 0f;
        m_attackQueued = false;
        m_specialQueued = false;
        m_animator = player.animator;
        m_hitbox = player.GetComponent<PlayerAttackHitbox>();
        attackTarget = m_hitbox?.FindAttackTarget(player.stats.attackTargetRange, 180f);
        if (attackTarget != null)
        {
            Vector3 direction = attackTarget.transform.position - player.transform.position;
            direction.y = 0f;
            player.transform.rotation = Quaternion.LookRotation(direction);
        }

        player.SetRootMotionEnabled(true);
    }

    // 命中停顿时也暂存按键，等动作进入接招窗口后再使用
    internal void BufferAttackInput(PlayerInputManager inputs)
    {
        // 按过一次就保留到接招窗口，松键也不会清掉请求
        m_attackQueued |= inputs.GetAttackDown();
        m_specialQueued |= inputs.GetSpecialAttackDown();
    }

    protected override void OnStep(Player player)
    {
        // 先记录本帧输入并检查到期命中，再决定能否取消动作
        BufferAttackInput(player.inputs);
        CheckHits(player);

        if (player.isInHitStop || (CanCancelIntoDash() && player.TryStartDash()))
        {
            return;
        }

        // 收招共用接攻击的窗口，出招时普攻和再次按 E 各看自己的配置
        bool canChainInRecovery = isRecovering &&
            (m_move.recoveryAttackCancelFrame == 0 || HasReachedFrame(m_move.recoveryAttackCancelFrame));
        if (m_specialQueued && (canChainInRecovery || CanChainDuringAttack(m_move.attackSpecialCancelFrame)))
        {
            player.states.RestartCurrent();
            return;
        }

        if (m_attackQueued && (canChainInRecovery || CanChainDuringAttack(m_move.attackNormalCancelFrame)))
        {
            player.states.Change<NormalAttackPlayerState>();
            return;
        }

        if (isRecovering && HasReachedFrame(m_move.recoveryMoveCancelFrame) && player.TryResumeWalk())
        {
            return;
        }

        if (!m_animator.IsAnimationFinished(animationState))
        {
            return;
        }

        if (isRecovering)
        {
            player.states.Change<IdlePlayerState>();
            return;
        }

        // 仍在同一个玩家状态里，推进阶段后要主动播放新动画
        m_phase = m_phase == Phase.Start ? Phase.Attack : Phase.Recovery;
        m_nextHit = 0;
        if (isRecovering)
        {
            attackTarget = null;
        }
        m_animator.Play(animationState, 0f);
    }

    private bool HasReachedFrame(int frame) =>
        m_animator.CanMoveAfterAnimationTime(animationState, frame * PlayerAttackSettings.SecondsPerFrame);

    private bool CanChainDuringAttack(int frame) =>
        frame >= 0 && m_phase == Phase.Attack && HasReachedFrame(frame);

    private bool CanCancelIntoDash()
    {
        return m_phase switch
        {
            Phase.Start => m_move.startDodgeEndFrame < 0 || !HasReachedFrame(m_move.startDodgeEndFrame),
            Phase.Attack => m_move.attackDodgeStartFrame == 0 || HasReachedFrame(m_move.attackDodgeStartFrame),
            _ => true
        };
    }

    private void CheckHits(Player player)
    {
        var hits = CurrentPhase.hits ?? System.Array.Empty<PlayerAttackSettings.SpecialHit>();
        // 先推进下标再处理本击，命中停顿结束后从下一击继续
        while (m_nextHit < hits.Length && HasReachedFrame(hits[m_nextHit].timing.frame))
        {
            int index = m_nextHit++;
            var hit = hits[index];
            float previousDamageScale = m_damageScaleThroughHits;
            m_damageScaleThroughHits += hit.damageScale;

            if (hit.shakeRadius > 0f)
            {
                player.RequestAttackMotionShake(hit.shakeRadius, hit.shakeAngle);
            }

            if (hit.fanRadius > 0f)
            {
                m_hitbox?.CheckSpecialFanHit(index, previousDamageScale, m_damageScaleThroughHits,
                    hit.timing.targetStopFrames, hit.timing.attackerStopFrames, hit.fanRadius, hit.heavy);
            }
            else
            {
                m_hitbox?.CheckSpecialBoxHit(index, previousDamageScale, m_damageScaleThroughHits,
                    hit.timing.targetStopFrames, hit.timing.attackerStopFrames, hit.boxDepth, hit.heavy);
            }

            if (player.isInHitStop)
            {
                return;
            }
        }
    }

    protected override void OnExit(Player player)
    {
        attackTarget = null;
        player.SetRootMotionEnabled(false);
    }
}
