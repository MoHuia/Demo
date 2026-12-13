// 玩家死亡后的终止状态。进入时关闭根运动，由 PlayerAnimator 播放死亡动画。
public class DeadPlayerState : PlayerState
{
    // 死亡动画的完整路径，PlayerAnimator 和死亡停顿都要引用。
    internal const string AnimationState = "Base Layer.Death";

    protected override void OnEnter(Player player)
    {
        player.SetRootMotionEnabled(false);
    }

    protected override void OnStep(Player player) { }

    protected override void OnExit(Player player) { }
}
