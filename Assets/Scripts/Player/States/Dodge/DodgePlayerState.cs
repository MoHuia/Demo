using UnityEngine;

// 移动和原地闪避共用的流程，管理无敌时长、极限闪避确认与后续动作的选择
public abstract class DodgePlayerState : PlayerState
{
    // 起手时缓存玩家配置，原地和移动闪避各自读取对应的窗口
    protected PlayerStats stats { get; private set; }
    // 本次闪避有没有收到攻击请求，后面可能消耗为闪反、突击或普攻
    private bool m_attackBuffered;
    // 确认极限闪避后保存触发它的敌人，用于锁定闪反目标
    private Enemy m_perfectDodgeTarget;
    // 本次闪避已确认过极限闪避，避免多个判定重复触发
    private bool m_confirmed;
    // 闪避起点的玩家控制器包围盒，敌人用它测试原地会不会被打到
    private Bounds m_startBounds;

    // 子类提供的免伤配置帧数
    protected abstract int invulnerableFrames { get; }
    // 子类提供的攻击分支窗口截止帧
    protected abstract int recoveryFrame { get; }

    protected virtual bool CanReturnToIdle(Player player) => true;

    // 用进入状态的累计时间与配置帧换算出来的秒数比较，子类决定各自的窗口长度
    public override bool isInvulnerable =>
        stats != null && timeSinceEntered < invulnerableFrames * PlayerAttackSettings.SecondsPerFrame;

    protected override void OnEnter(Player player)
    {
        stats = player.stats;
        m_attackBuffered = false;
        m_perfectDodgeTarget = null;
        m_confirmed = false;
        // 记录闪避开始前的碰撞包围盒，给敌人检查攻击是否本来能打到这个位置
        m_startBounds = player.controller.bounds;
        player.SetRootMotionEnabled(true);
    }

    internal bool TryGetDodgeOrigin(out Bounds bounds)
    {
        bounds = m_startBounds;
        return isInvulnerable && !m_confirmed;
    }

    internal void BufferAttack() => m_attackBuffered = true;

    // 一次闪避最多确认一次，记下攻击者，开启敌人的局部慢动作与镜头提示
    internal void ConfirmPerfectDodge(Player player, Enemy attacker)
    {
        if (!isInvulnerable || m_confirmed || attacker == null || attacker.health.currentHealth <= 0)
        {
            return;
        }

        m_confirmed = true;
        m_perfectDodgeTarget = attacker;
        attacker.StartPerfectDodgeSlow();
        player.RecordPerfectDodge();
        Debug.Log("极限闪避", player);
    }

    protected override void OnExit(Player player)
    {
        m_perfectDodgeTarget = null;
        player.SetRootMotionEnabled(false);
    }

    protected override void OnStep(Player player)
    {
        // 区分进入当前帧前就缓冲的攻击和这帧才按下的攻击，给后续闪反判断使用
        bool attackWasBuffered = m_attackBuffered;
        if (player.inputs.GetAttackDown())
        {
            BufferAttack();
        }

        if (!isInvulnerable && player.TryStartDash())
        {
            return;
        }

        bool inRecoveryWindow = timeSinceEntered < recoveryFrame * PlayerAttackSettings.SecondsPerFrame;

        // 优先使用有效攻击请求和已确认的目标进入闪反
        if (m_attackBuffered && (inRecoveryWindow || attackWasBuffered) &&
            m_perfectDodgeTarget != null && m_perfectDodgeTarget.health.currentHealth > 0)
        {
            player.StartDodgeCounter(m_perfectDodgeTarget);
            return;
        }

        if (inRecoveryWindow)
        {
            // 可发动突击后，若无敌期内仍可能确认极限闪避，就先保留攻击请求等探测结果
            float dodgeProbeTime = invulnerableFrames * PlayerAttackSettings.SecondsPerFrame - timeSinceEntered;
            if (m_attackBuffered && timeSinceEntered >= stats.dashRushStartFrame * PlayerAttackSettings.SecondsPerFrame &&
                (!isInvulnerable || !player.HasPendingDodgeProbe(m_startBounds, dodgeProbeTime)))
            {
                player.states.Change<DodgeRushPlayerState>();
            }
            return;
        }

        // 恢复窗口结束后，剩余攻击请求接回普通攻击
        if (m_attackBuffered)
        {
            player.states.Change<NormalAttackPlayerState>();
            return;
        }

        Vector3 direction = player.inputs.GetMovementCameraDirection(player.cameraTarget);
        if (direction.sqrMagnitude > 0.01f)
        {
            ResumeMovement(player);
            player.FaceDirectionSmooth(direction);
        }
        else if (CanReturnToIdle(player))
        {
            player.states.Change<IdlePlayerState>();
        }
    }

    protected abstract void ResumeMovement(Player player);
}
