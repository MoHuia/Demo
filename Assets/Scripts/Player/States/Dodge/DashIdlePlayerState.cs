// 按闪避时没有移动方向就走原地闪避，动作结束前再推方向时，从起步接回移动
public class DashIdlePlayerState : DodgePlayerState
{
    // 供 PlayerAnimator 和结束检查共用的原地闪避动画名
    internal const string AnimationState = "Base Layer.DashIdle";

    protected override int invulnerableFrames => stats.idleDodge.invulnerableFrames;
    protected override int recoveryFrame => stats.idleDodge.attackWindowEndFrame;

    protected override bool CanReturnToIdle(Player player) =>
        player.animator.IsAnimationFinished(AnimationState);

    protected override void ResumeMovement(Player player) => player.states.Change<WalkStartPlayerState>();
}
