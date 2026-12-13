using UnityEngine;
using UnityEngine.InputSystem;

// 控制相机跟随点的位置与朝向，玩家也用它的水平朝向计算移动方向。
[DefaultExecutionOrder(-100)]
public class PlayerCameraTarget : MonoBehaviour
{
    // 被相机跟随的玩家根节点，提供位置及输入组件。
    [SerializeField] private Transform player;
    // 跟随点相对模型中心额外上移的高度。
    [SerializeField] private float heightOffset = 0.3f;
    // 参与计算模型上下边界的 Renderer 列表。
    [SerializeField] private Renderer[] modelRenderers;
    // 可选的镜头瞄准点，逐帧对齐模型中心。
    [SerializeField] private Transform aimTarget;
    // 水平跟随的平滑时间，为 0 时直接跟随。
    [SerializeField, Min(0f)] private float followSmoothTime = 0.1f;

    [Header("视角")]
    // 每单位鼠标移动量换算出的视角角度。
    [SerializeField] private float mouseSensitivity = 0.12f;
    // 摇杆满偏时每秒转动多少度。
    [SerializeField] private float gamepadLookSpeed = 120f;
    // 初始俯仰角，会先限制在最小和最大角度内。
    [SerializeField] private float initialPitch = 25f;
    // 限制镜头仰俯范围的最小角度。
    [SerializeField] private float minPitch = -40f;
    // 限制镜头仰俯范围的最大角度。
    [SerializeField] private float maxPitch = 60f;

    // 实际偏航和俯仰跟向目标角度的平滑时间。
    [SerializeField, Min(0.01f)] private float lookSmoothTime = 0.07f;
    // 没有主动视角输入时，是否允许玩家移动带动镜头转向。
    [SerializeField] private bool canOrbitWithVelocity = true;
    // 横向速度对自动偏航速率的影响倍率。
    [SerializeField, Min(0f)] private float orbitVelocityMultiplier = 5f;

    // 估算出的模型中心相对玩家根节点的高度。
    private float m_modelCenterHeight;
    // 镜头跟随点平滑后的 XZ 位置。
    private Vector2 m_followPosition;
    // XZ 平滑算法需要保留的速度缓存。
    private Vector2 m_followVelocity;

    // 玩家输入组件，提供当前视角输入及设备类型。
    private PlayerInputManager inputs;
    // 玩家脚本，读取当前移动状态、落地状态和真实水平速度。
    private Player m_player;

    // 平滑后的实际偏航角，最终绕世界竖直轴使用。
    private float yaw;
    // 平滑后的实际俯仰角，用于上下看。
    private float pitch;

    // 由视角输入或自动转向累计出来的目标偏航角。
    private float targetYaw;
    // 由视角输入累计并受上下限约束的目标俯仰角。
    private float targetPitch;

    // 偏航 SmoothDamp 跨帧保留的速度。
    private float yawVelocity;
    // 俯仰 SmoothDamp 跨帧保留的速度。
    private float pitchVelocity;

    private void Awake()
    {
        if (player != null)
        {
            inputs = player.GetComponent<PlayerInputManager>();
            m_player = player.GetComponent<Player>();
        }

        if (player == null || inputs == null || m_player == null)
        {
            Debug.LogError("相机目标点需要指定带输入组件的玩家", this);
            enabled = false;
            return;
        }

        yaw = transform.eulerAngles.y;
        pitch = Mathf.Clamp(initialPitch, minPitch, maxPitch);

        targetYaw = yaw;
        targetPitch = pitch;
    }

    private void Start()
    {
        if (modelRenderers == null || modelRenderers.Length == 0)
        {
            return;
        }

        // 用模型各 Renderer 的上下边界估算中心高度。
        float bottom = float.PositiveInfinity;
        float top = float.NegativeInfinity;
        foreach (var part in modelRenderers)
        {
            if (part == null)
            {
                continue;
            }

            Bounds bounds = part.bounds;
            bottom = Mathf.Min(bottom, bounds.min.y);
            top = Mathf.Max(top, bounds.max.y);
        }

        if (bottom <= top)
        {
            m_modelCenterHeight = (bottom + top) * 0.5f - player.position.y;
        }
    }

    private void OnEnable()
    {
        if (player != null)
        {
            m_followPosition = new Vector2(player.position.x, player.position.z);
            m_followVelocity = Vector2.zero;
        }

        if (inputs == null || !inputs.GameplayInputBlocked) SetCursorLocked(true);
    }

    private void Update()
    {
        if (!inputs.GameplayInputEnabled || Time.timeScale <= 0f) return;

        // Esc 解锁鼠标，解锁后点击左键重新锁定。
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            SetCursorLocked(false);
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                SetCursorLocked(true);
            }
            return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0f)
        {
            return;
        }

        Vector2 lookInput = inputs.LookInput;

        // 鼠标输入是本次位移，按灵敏度缩放；摇杆表示转动速率，要乘本帧时间。
        float scale = inputs.IsLookingWithMouse() ? mouseSensitivity : gamepadLookSpeed * dt;
        targetYaw += lookInput.x * scale;
        // 减去纵向输入实现上下看，再用最小和最大俯仰角限制视角。
        targetPitch = Mathf.Clamp(targetPitch - lookInput.y * scale, minPitch, maxPitch);

        if (lookInput.sqrMagnitude <= 0.01f)
        {
            HandleVelocityOrbit(dt);
        }

        yaw = Mathf.SmoothDamp(yaw, targetYaw, ref yawVelocity, lookSmoothTime, Mathf.Infinity, dt);
        pitch = Mathf.SmoothDamp(pitch, targetPitch, ref pitchVelocity, lookSmoothTime, Mathf.Infinity, dt);

        // 把角度收回一个周期内，同时调整目标角度，保持平滑用的角度差不变。
        float wrappedYaw = Mathf.Repeat(yaw, 360f);
        targetYaw += wrappedYaw - yaw;
        yaw = wrappedYaw;
    }

    private void LateUpdate()
    {
        Vector3 playerPosition = player.position;
        Vector2 targetPosition = new Vector2(playerPosition.x, playerPosition.z);
        if (followSmoothTime <= 0f)
        {
            m_followPosition = targetPosition;
            m_followVelocity = Vector2.zero;
        }
        else if (Time.deltaTime > 0f)
        {
            m_followPosition = Vector2.SmoothDamp(
                m_followPosition, targetPosition, ref m_followVelocity, followSmoothTime);
        }

        // 水平位置平滑跟随，高度随玩家实际位置更新。瞄准点如已配置，则使用模型中心。
        Vector3 modelCenter = new Vector3(
            m_followPosition.x, playerPosition.y + m_modelCenterHeight, m_followPosition.y);
        transform.position = modelCenter + Vector3.up * heightOffset;
        if (aimTarget != null)
        {
            aimTarget.position = modelCenter;
        }

        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    private void OnDisable()
    {
        SetCursorLocked(false);
    }

    private void HandleVelocityOrbit(float dt)
    {
        if (!canOrbitWithVelocity || !m_player.controller.isGrounded)
        {
            return;
        }

        var state = m_player.states.current;
        if (!(state is WalkStartPlayerState || state is WalkPlayerState || state is RunPlayerState))
        {
            return;
        }

        // 没有主动转镜头时，用角色在镜头右侧方向的实际速度小幅带动镜头。
        float sidewaysSpeed = Vector3.Dot(m_player.lateralVelocity, transform.right);
        targetYaw += sidewaysSpeed * orbitVelocityMultiplier * dt;
    }

    private void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
