using UnityEngine;
using UnityEngine.InputSystem;

// Unity Input System 的读取入口，供状态和镜头查询移动、视角、闪避与攻击输入。
public class PlayerInputManager : MonoBehaviour
{
    // Inspector 中指定的输入配置资产，保存 Player Action Map 和绑定。
    [SerializeField] private InputActionAsset inputActions;

    // Awake 时实例化的运行时副本，随此组件启停并在销毁时释放。
    private InputActionAsset runtimeActions;
    private InputAction moveAction; // 移动
    private InputAction lookAction; // 视角
    private InputAction dashAction; // 闪避
    private InputAction attackAction; // 攻击
    private InputAction specialAttackAction; // 特殊攻击
    private InputAction toggleCharacterPanelAction; // 角色面板

    private int m_resumeFrame = -1;

    public bool GameplayInputBlocked { get; private set; }
    public bool GameplayInputEnabled => isActiveAndEnabled && !GameplayInputBlocked && Time.frameCount > m_resumeFrame;

    // 此时读取到的原始二维移动值，尚未换算到相机方向。
    public Vector2 MoveInput => GameplayInputEnabled && moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;

    public Vector3 GetMovementDirection()
    {
        Vector2 input = MoveInput;

        // 把二维输入铺到世界的 XZ 平面，归一化后保留方向。
        return new Vector3(input.x, 0f, input.y).normalized;
    }

    public Vector3 GetMovementCameraDirection(Transform cameraTransform)
    {
        var direction = GetMovementDirection();

        // 只套用镜头的水平偏航角，仰视或俯视时按前进也沿地面走。
        var rotation = Quaternion.AngleAxis(cameraTransform.eulerAngles.y, Vector3.up);
        return rotation * direction;
    }

    // 此时读取到的原始视角输入，具体如何缩放交给镜头脚本。
    public Vector2 LookInput => GameplayInputEnabled && lookAction != null ? lookAction.ReadValue<Vector2>() : Vector2.zero;

    public bool IsLookingWithMouse()
    {
        return lookAction != null &&
               lookAction.activeControl != null &&
               lookAction.activeControl.device is Mouse;
    }

    /// <summary> 是否按下闪避键 </summary>
    public bool GetDashDown()
    {
        return GameplayInputEnabled && dashAction != null && dashAction.WasPressedThisFrame();
    }

    /// <summary> 是否按下攻击键 </summary>
    public bool GetAttackDown()
    {
        // 这里只查本帧是否触发过攻击，跨帧保留交给连招缓冲。
        return GameplayInputEnabled && attackAction != null && attackAction.WasPerformedThisFrame();
    }

    /// <summary> 是否按下特殊攻击键 </summary>
    public bool GetSpecialAttackDown()
    {
        return GameplayInputEnabled && specialAttackAction != null && specialAttackAction.WasPerformedThisFrame();
    }

    /// <summary> 是否按下角色面板按键 </summary>
    public bool GetCharacterPanelDown()
    {
        // 只在刚按下的那一帧返回 true，长按时只切换一次。
        return toggleCharacterPanelAction != null && toggleCharacterPanelAction.WasPressedThisFrame();
    }

    // 查询按键是否持续按住，击飞恢复等状态可以选择接受长按
    internal bool IsAttackHeld => GameplayInputEnabled && attackAction != null && attackAction.IsPressed();
    internal bool IsDashHeld => GameplayInputEnabled && dashAction != null && dashAction.IsPressed();
    internal bool IsSpecialHeld => GameplayInputEnabled && specialAttackAction != null && specialAttackAction.IsPressed();

    public void SetGameplayInputBlocked(bool blocked)
    {
        if (GameplayInputBlocked == blocked) return;
        GameplayInputBlocked = blocked;

        // 关闭菜单的这一帧仍不接收战斗输入，避免关闭按钮顺便触发攻击
        if (!blocked) m_resumeFrame = Time.frameCount;
        if (runtimeActions != null) SetGameplayActionsEnabled(!blocked && isActiveAndEnabled);
    }

    private void SetGameplayActionsEnabled(bool enabled)
    {
        SetActionEnabled(moveAction, enabled);
        SetActionEnabled(lookAction, enabled);
        SetActionEnabled(dashAction, enabled);
        SetActionEnabled(attackAction, enabled);
        SetActionEnabled(specialAttackAction, enabled);
    }

    private static void SetActionEnabled(InputAction action, bool enabled)
    {
        if (action == null) return;
        if (enabled) action.Enable();
        else action.Disable();
    }

    private void Awake()
    {
        if (inputActions == null)
        {
            Debug.LogError("PlayerInputManager needs an Input Actions asset.", this);
            enabled = false;
            return;
        }

        // 创建本组件使用的 Action Asset 副本，随组件启停而启停。
        runtimeActions = Instantiate(inputActions);
        moveAction = runtimeActions.FindAction("Player/Move", true);
        lookAction = runtimeActions.FindAction("Player/Look", true);
        dashAction = runtimeActions.FindAction("Player/Dash", true);
        attackAction = runtimeActions.FindAction("Player/Attack", true);
        specialAttackAction = runtimeActions.FindAction("Player/SpecialAttack", true);
        toggleCharacterPanelAction = runtimeActions.FindAction("Player/ToggleCharacterPanel", true);
    }

    private void OnEnable()
    {
        runtimeActions?.Enable();
        if (runtimeActions != null && GameplayInputBlocked) SetGameplayActionsEnabled(false);
    }
    private void OnDisable() => runtimeActions?.Disable();
    private void OnDestroy()
    {
        if (runtimeActions != null) Destroy(runtimeActions);
    }
}
