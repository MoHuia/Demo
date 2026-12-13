// 走路循环，持续移动满设定时长后切到跑步，松开方向则进入刹停
public class WalkPlayerState : PlayerState
{
    internal const string AnimationState = "Base Layer.Walk";

    // 把上一个起步状态的耗时记下来，纳入总移动时间
    private float m_walkStartTime;

    protected override void OnEnter(Player player)
    {
        // 如果是从起步过来的，把起步阶段花掉的时间计入持续移动时间
        m_walkStartTime = player.states.last is WalkStartPlayerState start
            ? start.timeSinceEntered
            : 0f;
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

        if (direction.sqrMagnitude <= 0.01f)
        {
            player.states.Change<RunEndPlayerState>();
            return;
        }

        player.FaceDirectionSmooth(direction);

        if (m_walkStartTime + timeSinceEntered >= player.stats.runAfterMoveTime)
        {
            player.states.Change<RunPlayerState>();
        }
    }
}
