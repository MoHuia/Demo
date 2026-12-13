using UnityEngine;

// 松开方向后的刹停动作，短时间内反向输入有机会转为急转身，其他方向则重新起步
public class RunEndPlayerState : PlayerState
{
    // 刹停动画名，用来判断何时播完并回到待机
    internal const string AnimationState = "Base Layer.RunEnd";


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

        if (direction.sqrMagnitude > 0.01f)
        {
            // 要求从跑步进入且仍在反向输入窗口内，才根据角度触发急转身
            if (player.states.last is RunPlayerState && timeSinceEntered <= player.stats.reverseInputWindow &&
                Vector3.Angle(player.transform.forward, direction) >= player.stats.turnBackAngle)
            {
                player.states.Change<TurnBackPlayerState>();
                return;
            }

            player.states.Change<WalkStartPlayerState>();

            player.FaceDirectionSmooth(direction);
            return;
        }

        if (player.animator.IsAnimationFinished(AnimationState))
        {
            player.states.Change<IdlePlayerState>();
        }
    }
}
