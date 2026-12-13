// 跑步中的急转身。动画同时负责根位移和偏航，达到取消时点后再接普攻或跑步。
public class TurnBackPlayerState : PlayerState
{
    // 用来查询取消时机的急转身动画名。
    internal const string AnimationState = "Base Layer.TurnBack";

    // 急转身播放到这一动画秒数后，可以接普攻或切回移动。
    protected const float k_MoveCancelTime = 0.6f;

    protected override void OnEnter(Player player)
    {
        ResetAttackBuffer();

        // 第二个参数允许应用根旋转，由转身动作带动玩家朝向。
        player.SetRootMotionEnabled(true, true);
    }

    protected override void OnExit(Player player)
    {
        player.SetRootMotionEnabled(false);
    }

    protected override void OnStep(Player player)
    {
        if (player.TryStartDash())
        {
            return;
        }

        bool canCancel = player.animator.CanMoveAfterAnimationTime(AnimationState, k_MoveCancelTime);
        if (TryCancelIntoAttack(player, canCancel) || !canCancel)
        {
            return;
        }

        var direction = player.inputs.GetMovementCameraDirection(player.cameraTarget);

        if(direction.sqrMagnitude > 0.01f)
        {
            player.states.Change<RunPlayerState>();
            return;
        }

        player.states.Change<RunEndPlayerState>();
    }
}
