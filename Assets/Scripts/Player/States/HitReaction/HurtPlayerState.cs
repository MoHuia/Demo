// 处理轻击和重击的受击硬直，决定什么时候能闪避或恢复移动。
public class HurtPlayerState : PlayerState
{
    protected override void OnEnter(Player player)
    {
        player.SetRootMotionEnabled(false);
    }

    protected override void OnExit(Player player) { }

    protected override void OnStep(Player player)
    {
        // 敌人仍在冲撞携带时，保留受击状态，等脱离后再判断恢复。
        if (player.isCarriedByCharge)
        {
            return;
        }

        // 轻击可以更早用闪避取消硬直，重击需要等到更晚的动画时点。
        int dodgeFrame = player.hitReaction == PlayerHitReaction.Heavy ? 30 : 15;
        if (player.animator.CanMoveAfterAnimationTime(player.hitAnimation, dodgeFrame / 60f) &&
            player.TryStartDash())
        {
            return;
        }

        if (!player.animator.IsAnimationFinished(player.hitAnimation))
        {
            return;
        }

        if (!player.TryResumeWalk())
        {
            player.states.Change<IdlePlayerState>();
        }
    }
}
