using System;
using UnityEngine;

// 玩家和敌人的共同入口，负责推进状态、处理重力和根运动，以及控制角色自己的命中停顿。
[RequireComponent(typeof(CharacterController))]
public abstract class Entity<T> : MonoBehaviour where T : Entity<T>
{
    // 向下加速度，单位是 Unity 世界单位每秒平方。离地后用它更新竖直速度。
    [SerializeField] private float gravity = -20f;
    // 落地时保留的向下速度，帮助 CharacterController 在地面移动时保持贴地。
    [SerializeField, Min(0f)] private float groundStickSpeed = 2f;

    // 实际负责角色碰撞和位移的组件，Awake 时缓存。
    public CharacterController controller { get; private set; }

    // 碰撞处理后实际产生的水平速度，供动画等组件读取。
    public Vector3 lateralVelocity { get; protected set; }

    // 本帧积攒的动画位移，统一留到 LateUpdate 交给 CharacterController。
    protected Vector3 m_rootMotionDelta;

    // 角色这一刻的竖直速度。击飞时设为正值，重力再逐帧把它拉回负值。
    protected float verticalVelocity;

    // 角色当前是否处在命中停顿。状态推进和实际位移都检查它。
    internal bool isInHitStop { get; private set; }
    // 敌人局部减速时可重写这项时间步长，让位移和重力跟着放慢。
    protected virtual float movementDeltaTime => Time.deltaTime;

    // 这次停顿实际冻结的 Animator。某些受击停顿会等新姿势出现后才填入。
    private Animator m_pausedAnimator;
    // 冻住前保存的动画速度，恢复时要还原它，以保留已有的播放倍率。
    private float m_animatorSpeedBeforeHitStop;
    // 定时停顿设置截止时间。由协程负责的停顿保持无穷大，直到协程主动恢复。
    private float m_timedHitStopUntil = float.PositiveInfinity;

    protected virtual void Awake() => controller = GetComponent<CharacterController>();

    protected virtual void Update()
    {
        // 每帧用会话反馈时间判断停顿是否到期
        // 到期就恢复原来的动画速度并清除停顿标记，当前帧可以继续走到 HandleStates。
        if (GameSession.IsPaused) return;
        if (isInHitStop && GameSession.FeedbackTime >= m_timedHitStopUntil)
        {
            EndHitStop();
        }
        // 停顿仍生效时，这次基类更新在这里返回，跳过状态与重力。
        // LateUpdate 也用同一个停顿标记跳过角色位移。
        if (isInHitStop)
        {
            return;
        }

        // 状态更新过程中可能触发新的命中停顿，应用重力前再检查一次。
        HandleStates();
        if (!isInHitStop && !GameSession.IsPaused)
        {
            ApplyGravity();
        }
    }

    protected virtual void LateUpdate()
    {
        if (!isInHitStop && !GameSession.IsPaused)
        {
            HandleController();
        }
    }

    protected virtual void OnDisable()
    {
        EndHitStop();
        StopMoving();
    }

    protected abstract void HandleStates();

    /// <summary>
    /// 只累加动画的水平位移，竖直方向由重力和击飞速度管理
    /// </summary>
    protected virtual void AddRootMotion(Vector3 deltaPosition)
    {
        deltaPosition.y = 0f;
        m_rootMotionDelta += deltaPosition;
    }

    /// <summary>
    /// 将角色这一帧想走的距离交给 CharacterController
    /// </summary>
    protected virtual void HandleController()
    {
        // 把待处理位移取出来并清空缓存，保证每份根位移最多交给控制器一次
        Vector3 displacement = m_rootMotionDelta;

        m_rootMotionDelta = Vector3.zero;

        if (!controller.enabled)
        {
            lateralVelocity = Vector3.zero;
            return;
        }

        // 把单位为每秒的竖直速度换成这一帧的竖直位移，再与动画水平位移合并
        displacement += Vector3.up * verticalVelocity * movementDeltaTime;

        // Move 可能被碰撞挡住，用移动前后的位置差计算实际速度。
        Vector3 lastPosition = transform.position;
        controller.Move(displacement);

        Vector3 actualDelta = transform.position - lastPosition;
        actualDelta.y = 0f;

        lateralVelocity = Time.deltaTime > 0f ? actualDelta / Time.deltaTime : Vector3.zero;
    }

    /// <summary>
    /// 停止移动
    /// </summary>
    public void StopMoving()
    {
        m_rootMotionDelta = Vector3.zero;
        lateralVelocity = Vector3.zero;
    }

    /// <summary>
    /// 保证角色转向过渡缓慢
    /// </summary>
    public void FaceDirection(Vector3 direction, float rotationSpeed)
    {
        if (direction.sqrMagnitude <= 0.01f) return;

        Quaternion target = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.Slerp(transform.rotation, target, rotationSpeed * Time.deltaTime);
    }

    // 贴地时保持一点向下速度，离地后随时间累加重力。
    protected virtual void ApplyGravity()
    {
        if (controller.isGrounded && verticalVelocity <= 0f)
        {
            verticalVelocity = -groundStickSpeed;
            return;
        }

        // 加速度乘时间得到这一帧竖直速度的变化量。
        verticalVelocity += gravity * movementDeltaTime;
    }

    internal void BeginHitStop(Animator animator)
    {
        if (isInHitStop)
        {
            return;
        }

        // 清掉尚未应用的根位移，避免恢复时把停顿前的位移补上。
        isInHitStop = true;
        StopMoving();
        FreezeHitStopAnimator(animator);
    }

    internal void FreezeHitStopAnimator(Animator animator)
    {
        if (!isInHitStop || m_pausedAnimator != null || animator == null)
        {
            return;
        }

        m_pausedAnimator = animator;
        // 保存进入停顿前的速度，恢复时还能接上原来的播放节奏。
        m_animatorSpeedBeforeHitStop = animator.speed;
        animator.speed = 0f;
    }

    internal void PlayTimedHitStop(Animator animator, int frames)
    {
        if (frames <= 0 || isInHitStop || !isActiveAndEnabled)
        {
            return;
        }

        BeginHitStop(animator);
        // 这里的帧是配置单位，按 60 帧/秒换算。例如停 3 帧，时长是 0.05 秒。
        // 反馈时钟在菜单期间冻结，局部停顿期间继续推进
        m_timedHitStopUntil = GameSession.FeedbackTime + frames / 60f;
    }

    internal void EndHitStop()
    {
        if (m_pausedAnimator != null)
        {
            m_pausedAnimator.speed = m_animatorSpeedBeforeHitStop;
        }

        m_pausedAnimator = null;
        isInHitStop = false;
        m_timedHitStopUntil = float.PositiveInfinity;
    }
}
