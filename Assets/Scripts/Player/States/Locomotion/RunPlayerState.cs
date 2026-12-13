using UnityEngine;

// 持续跑动，动画提供根位移，本状态根据移动方向决定平滑转向、急转身或刹停
public class RunPlayerState : PlayerState
{
    internal const string AnimationState = "Base Layer.Run";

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
        var direction = player.inputs.GetMovementCameraDirection(player.cameraTarget);

        if (direction.sqrMagnitude <= 0.01f)
        {
            player.states.Change<RunEndPlayerState>();
            return;
        }

        float angle = Vector3.Angle(player.transform.forward, direction);

        // 反向角度达到阈值时交给专门的转身动画
        if (angle >= player.stats.turnBackAngle)
        {
            player.states.Change<TurnBackPlayerState>();
            return;
        }

        player.FaceDirectionSmooth(direction);
    }
}
