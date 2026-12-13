// 从待机或收招重新起步。推动方向时持续转向，起步动画播完后接走路循环。
public class WalkStartPlayerState : PlayerState
{
    // 起步动画名，用于确认动作是否播完并切到走路。
    internal const string AnimationState = "Base Layer.WalkStart";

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
        var direction = player.inputs.GetMovementCameraDirection(
            player.cameraTarget
        );

        // 起步途中松开方向就进入刹停。
        if (direction.sqrMagnitude <= 0.01f)
        {
            player.states.Change<RunEndPlayerState>();
            return;
        }

        player.FaceDirectionSmooth(direction);

        if (player.animator.IsAnimationFinished(AnimationState))
        {
            player.states.Change<WalkPlayerState>();
        }
    }
}
