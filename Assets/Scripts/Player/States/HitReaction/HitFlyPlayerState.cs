// 击飞受伤的状态。玩家的水平击退与竖直起飞分别由根运动和竖直速度控制。
public class HitFlyPlayerState : PlayerState
{
    // 击飞动画至少要到达这个时点，角色落地并脱离携带后才能响应恢复输入。
    private const float k_RecoveryTime = 70f / 60f;

    protected override void OnEnter(Player player)
    {
        ResetAttackBuffer();

        player.SetRootMotionEnabled(true);
        // 赋予初始的向上速度，之后由 Entity 的重力拉回地面。
        player.BeginHitFly();
    }

    protected override void OnStep(Player player)
    {
        // 恢复既要求落地、脱离冲撞携带，也要求受击动画到达可取消的时点。
        bool grounded = player.controller.isGrounded && !player.isCarriedByCharge;
        bool canRecover = grounded &&
            player.animator.CanMoveAfterAnimationTime(player.hitAnimation, k_RecoveryTime);

        if (canRecover && player.TryStartDash())
        {
            return;
        }

        // 这一状态允许长按攻击，在恢复条件满足后接到普攻。
        if (TryCancelIntoAttack(player, canRecover, allowHeldAttack: true))
        {
            return;
        }

        if (canRecover && player.TryResumeWalk(useWalkStart: true))
        {
            return;
        }

        if (grounded && player.animator.IsAnimationFinished(player.hitAnimation))
        {
            player.states.Change<IdlePlayerState>();
        }
    }

    protected override void OnExit(Player player)
    {
        player.SetRootMotionEnabled(false);
    }
}
