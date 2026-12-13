// 普攻段结束后的收招，沿用上一段的收招动画，并允许新输入打断收招
public class NormalAttackEndPlayerState : PlayerState
{
    internal string animationState { get; private set; }

    protected override void OnEnter(Player player)
    {
        // 上一段普攻已经选好收招动画，进入收招时直接取过来
        animationState = player.states.last is NormalAttackPlayerState attack
            ? attack.recoveryAnimation
            : player.attackSettings.NormalCombo[0].recoveryAnimation;

        player.SetRootMotionEnabled(true);
    }

    protected override void OnExit(Player player)
    {
        player.ClearSpecialCancel();
        player.SetRootMotionEnabled(false);
    }

    protected override void OnStep(Player player)
    {
        // 收招中依次尝试闪避、特殊技、普攻和移动
        if (player.TryStartDash() || player.TryStartSpecialAttack())
        {
            return;
        }

        if (player.inputs.GetAttackDown())
        {
            player.states.Change<NormalAttackPlayerState>();
            return;
        }

        if (player.TryResumeWalk())
        {
            return;
        }

        if (player.animator.IsAnimationFinished(animationState))
        {
            player.states.Change<IdlePlayerState>();
        }
    }
}
