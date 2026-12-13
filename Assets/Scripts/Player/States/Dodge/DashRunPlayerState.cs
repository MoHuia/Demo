using UnityEngine;

// 有方向输入时走移动闪避，恢复后可直接接跑步
public class DashRunPlayerState : DodgePlayerState
{
    internal const string AnimationState = "Base Layer.DashRun";

    protected override int invulnerableFrames => stats.movingDodge.invulnerableFrames;
    protected override int recoveryFrame => stats.movingDodge.attackWindowEndFrame;

    protected override void OnEnter(Player player)
    {
        // 先初始化共享的闪避逻辑，再沿按下闪避时缓存的方向转身
        base.OnEnter(player);
        if (player.dashDirection.sqrMagnitude > 0.01f)
        {
            player.transform.rotation = Quaternion.LookRotation(player.dashDirection);
        }
    }

    protected override void ResumeMovement(Player player) => player.states.Change<RunPlayerState>();
}
