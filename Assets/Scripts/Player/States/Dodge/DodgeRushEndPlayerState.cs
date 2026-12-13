// 闪避突击的收招。复用闪反收招的切换逻辑，指定突击自己的动画。
public class DodgeRushEndPlayerState : DodgeCounterEndPlayerState
{
    // 闪避突击收招自己的 Animator 状态名。
    internal new const string AnimationState = "Base Layer.Attack_Rush_End";
    // 交给共享收招流程检查的实际动画。
    protected override string recoveryAnimation => AnimationState;
}
