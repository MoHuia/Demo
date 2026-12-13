// 站立待机。接收移动起步，并在长期无操作时播放待机演出和放松镜头。
public class IdlePlayerState : PlayerState
{
    internal const string AnimationState = "Base Layer.Idle";

    // 持续待机到这一时长后，可以播放待机演出并切回放松镜头。
    private const float k_RelaxedIdleDelay = 15f;
    // 待机演出在 Animator 中的完整状态名。
    private const string k_AfkAnimation = "Base Layer.IdleAFK";

    // 下一次开始播放演出的状态累计时间，播完一次后按间隔更新。
    private float m_nextAfkTime;
    // 是否在主动等待待机演出播放完，结束后会恢复普通待机。
    private bool m_afkPlaying;

    // 把长期待机条件暴露给镜头跟随组件。
    internal bool useRelaxedFraming => timeSinceEntered >= k_RelaxedIdleDelay;

    protected override void OnEnter(Player player)
    {
        m_nextAfkTime = k_RelaxedIdleDelay;
        m_afkPlaying = false;
        player.SetRootMotionEnabled(false);
    }

    protected override void OnExit(Player player) { }

    protected override void OnStep(Player player)
    {
        var direction = player.inputs.GetMovementCameraDirection(player.cameraTarget);

        if (direction.sqrMagnitude > 0.01f)
        {
            player.states.Change<WalkStartPlayerState>();

            player.FaceDirectionSmooth(direction);
            return;
        }

        // 待机演出播完后回到普通待机动画，继续使用当前代码状态。
        if (m_afkPlaying)
        {
            if (player.animator.IsAnimationFinished(k_AfkAnimation))
            {
                m_afkPlaying = false;
                player.animator.Play(AnimationState);
            }

            return;
        }

        if (timeSinceEntered >= m_nextAfkTime)
        {
            m_nextAfkTime = timeSinceEntered + k_RelaxedIdleDelay;
            m_afkPlaying = true;
            player.animator.Play(k_AfkAnimation);
        }
    }
}
