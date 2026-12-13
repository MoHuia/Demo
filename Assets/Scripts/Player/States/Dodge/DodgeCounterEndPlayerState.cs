// 闪反和闪避突击共用的收招流程，各自提供自己的动画名。
public class DodgeCounterEndPlayerState : PlayerState
{
    // 闪反收招在 Animator 基础层的完整状态名。
    internal const string AnimationState = "Base Layer.DodgeCounterEnd";
    // 收招真正等待的动画名，闪避突击子类会换成自己的动画。
    protected virtual string recoveryAnimation => AnimationState;

    protected override void OnEnter(Player player)
    {
        player.SetRootMotionEnabled(true);
    }

    protected override void OnExit(Player player)
    {
        player.SetRootMotionEnabled(false);
    }

    protected override void OnStep(Player player)
    {
        // 按闪避、普攻、移动的顺序尝试取消收招。没有输入就等动画播完回到待机。
        if (player.TryStartDash())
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

        if (player.animator.IsAnimationFinished(recoveryAnimation))
        {
            player.states.Change<IdlePlayerState>();
        }
    }
}
