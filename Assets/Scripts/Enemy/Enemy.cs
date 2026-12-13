using UnityEngine;

/// <summary>
/// 敌人行为入口，协调追击、攻击根运动、受伤和极限闪避带来的局部慢动作
/// </summary>
[RequireComponent(typeof(Health), typeof(EnemyStateManager), typeof(EnemyAnimator))]
public class Enemy : Entity<Enemy>
{
    public Health health { get; private set; }
    public EnemyStateManager states { get; private set; }
    public EnemyAnimator animator { get; private set; }

    [SerializeField] private Player attackTarget;
    [SerializeField, Min(0.1f)] private float chaseRange = 18f; // 追击距离
    [SerializeField, Min(0.1f)] private float attackRange = 3.6f; // 判断开始攻击距离
    [SerializeField, Min(0.1f)] private float chaseSpeed = 4.8f; // 追击时未乘局部减速的基础速度
    [SerializeField, Min(0f)] private float attackRecovery = 0.32f; // 每一招状态间隔时长
    [SerializeField, Min(1f)] private float turnSpeed = 480f; // 朝目标旋转的基础速度
    [SerializeField] private Transform attackMotionRoot; // 从它的局部位置变化提取敌人攻击的水平位移
    [SerializeField] private Transform attackBodyRoot; // 实际显示攻击姿势的骨骼根
    [SerializeField] private BoxCollider[] solidArms; // 这些手臂 Collider 对玩家控制器关闭实体碰撞

    // 上次从位移骨骼读到的局部偏移，用来算本帧的增量。
    private Vector3 m_previousAttackOffset;
    // 用攻击播放版本识别动画切段，避免把不同动画之间的骨骼跳变当成位移。
    private int m_previousAttackPoseVersion = -1;
    // 是否已经缓存过身体骨骼的原始位置和修正位置。
    private bool m_hasAttackBodyPose;
    // 上帧 Animator 提供的原始身体位置。动画未更新该骨骼时可以复用。
    private Vector3 m_previousAttackBodyPose;
    // 上帧扣除位移后的姿势，用来识别本帧读到的是动画新值还是上次写回的值。
    private Vector3 m_correctedAttackBodyPose;
    // 极限闪避作用于这个敌人的局部减速持续时长，单位为真实秒。
    private const float k_PerfectDodgeDuration = 0.6f;

    // 局部减速曲线，横轴是效果进度，纵轴是当前速度倍率。
    private static readonly AnimationCurve k_PerfectDodgeSlow = new AnimationCurve(
        new Keyframe(0f, 1f, 0f, 0f),
        new Keyframe(0.315f, 0.668f, -2.647f, -2.647f),
        new Keyframe(0.371f, 0.446f, -3.761f, -3.761f),
        new Keyframe(0.770f, 0.515f, 2.332f, 2.332f),
        new Keyframe(1f, 1f, 0.020f, 0.020f));
    // 局部减速开始的非缩放时间，负无穷表示未减速。
    private float m_slowStartedAt = float.NegativeInfinity;
    // 慢动作前保存的模型动画速度，效果结束时恢复。
    private float m_speedBeforeSlow = 1f;
    // 当前局部速度倍率，同时影响 Animator 播速和移动、重力步长。
    private float m_slowMultiplier = 1f;
    // 命中停顿占用动画速度时先记录恢复请求，停顿结束后再还原最初速度。
    private bool m_endSlowAfterHitStop;

    // 敌人的移动步长受局部慢动作影响，其他角色仍可按正常步长更新。
    protected override float movementDeltaTime => Time.deltaTime * m_slowMultiplier;

    // 把 Inspector 配置的攻击目标提供给敌人状态读取。
    public Player target => attackTarget;
    // 给待机和追击状态读取的攻击恢复时长。
    internal float recovery => attackRecovery;

    protected override void Awake()
    {
        base.Awake();
        health = GetComponent<Health>();
        states = GetComponent<EnemyStateManager>();
        animator = GetComponent<EnemyAnimator>();
    }

    private void OnEnable() => target?.RegisterAttacker(this);

    private void Start()
    {
        if (target != null && solidArms != null)
        {
            foreach (var arm in solidArms)
            {
                if (arm != null)
                {
                    // 让配置的手臂碰撞体不阻挡玩家控制器，攻击接触由判定脚本处理。
                    Physics.IgnoreCollision(arm, target.controller);
                }
            }
        }

        states.Initialize(this);
    }

    protected override void Update()
    {
        if (Time.timeScale <= 0f) return;

        if (!isInHitStop && !float.IsNegativeInfinity(m_slowStartedAt))
        {
            // 以真实时间推进极限闪避慢动作，用曲线同步调整动画速度和移动步长。
            float progress = (GameSession.FeedbackTime - m_slowStartedAt) / k_PerfectDodgeDuration;
            if (m_endSlowAfterHitStop || progress >= 1f)
            {
                EndPerfectDodgeSlow();
            }
            else
            {
                m_slowMultiplier = k_PerfectDodgeSlow.Evaluate(progress);
                animator.modelAnimator.speed = m_speedBeforeSlow * m_slowMultiplier;
            }
        }
        base.Update();

        if (!isInHitStop)
        {
            animator.PlayQueuedHitShake();
        }
    }

    protected override void LateUpdate()
    {
        if (Time.timeScale <= 0f) return;

        var attack = states.current as AttackEnemyState;

        if (attackMotionRoot != null && attackBodyRoot != null)
        {
            Vector3 offset = attackMotionRoot.localPosition;
            offset.y = 0f;

            bool useAttackMotion = attack != null && animator.hasAttackPose;
            if (!isInHitStop && useAttackMotion && m_previousAttackPoseVersion == animator.attackPoseVersion)
            {
                // 比较同一攻击动画连续两帧的水平骨骼偏移，将差值转到世界空间交给控制器。
                Vector3 localDelta = offset - m_previousAttackOffset;
                Vector3 worldDelta = attackMotionRoot.parent.TransformVector(localDelta);

                AddRootMotion(attack.isCharging ? worldDelta :
                    LimitAttackAdvance(worldDelta, attack.chargeTarget));
            }

            // 把已提取为控制器位移的偏移从模型姿态里扣掉，避免同一份位移重复显示。
            Vector3 bodyPose = attackBodyRoot.localPosition;
            if (m_hasAttackBodyPose && bodyPose == m_correctedAttackBodyPose)
            {
                bodyPose = m_previousAttackBodyPose;
            }
            m_previousAttackBodyPose = bodyPose;
            m_correctedAttackBodyPose = bodyPose - offset;
            attackBodyRoot.localPosition = m_correctedAttackBodyPose;
            m_hasAttackBodyPose = true;
            m_previousAttackOffset = offset;
            m_previousAttackPoseVersion = useAttackMotion ? animator.attackPoseVersion : -1;
        }

        if (isInHitStop)
        {
            return;
        }

        base.LateUpdate();

        // 控制器先完成本帧移动，再用更新后的位置判断攻击是否接触。
        attack?.CheckContact(this);
    }

    protected override void OnDisable()
    {
        target?.UnregisterAttacker(this);
        if (states != null && states.current is AttackEnemyState attack)
        {
            attack.ReleaseChargeTarget(this);
        }
        base.OnDisable();
        EndPerfectDodgeSlow();
    }

    protected override void HandleStates()
    {
        states.Step();
    }

    // 只跟踪存活且进入追击距离的目标，输出沿地面的方向。
    internal bool TryGetChaseDirection(out Vector3 direction)
    {
        direction = Vector3.zero;
        if (target == null || !target.isAlive)
        {
            return false;
        }

        direction = target.transform.position - transform.position;
        direction.y = 0f;
        return direction.sqrMagnitude <= chaseRange * chaseRange;
    }

    internal void TurnToward(Vector3 direction, float speedScale = 1f)
    {
        if (direction.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction), turnSpeed * speedScale * movementDeltaTime);
        }
    }

    internal bool IsInAttackRange(Vector3 direction)
    {
        float threshold = attackRange + 0.01f;
        return direction.sqrMagnitude <= threshold * threshold;
    }

    // 进入攻击同时要求距离足够近、面向目标。
    internal bool CanStartAttack(Vector3 direction) =>
        IsInAttackRange(direction) &&
        Vector3.Angle(transform.forward, direction) <= 20f;

    // 按移动步长追击，但最多走到攻击范围边缘。
    internal void AdvanceToward(Vector3 direction)
    {
        float step = Mathf.Min(chaseSpeed * movementDeltaTime, Mathf.Max(0f, direction.magnitude - attackRange));
        AddRootMotion(direction.normalized * step);
    }

    // 起手时在目标接近正前方的情况下小幅补近，帮助动作衔接。
    internal void CloseAttackGap(Vector3 direction)
    {
        if (Vector3.Angle(transform.forward, direction) <= 25f)
        {
            float step = Mathf.Min(2.8f * movementDeltaTime, Mathf.Max(0f, direction.magnitude - 2.8f));
            AddRootMotion(direction.normalized * step);
        }
    }

    // 只把角色向前撞到的近乎竖直的环境碰撞面交给冲撞逻辑，过滤其他角色。
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (states.current is AttackEnemyState attack &&
            hit.collider.GetComponentInParent<Player>() == null &&
            hit.collider.GetComponentInParent<Enemy>() == null &&
            Mathf.Abs(hit.normal.y) < 0.5f && Vector3.Dot(transform.forward, hit.normal) < -0.3f &&
            Vector3.Dot(transform.forward, hit.moveDirection) > 0.15f)
        {
            attack.NotifyWallContact(this);
        }
    }

    // 只限制朝自身前方的分量。一般前进保留人与敌人的间距，携带时以玩家实际被推走的距离为上限。
    private Vector3 LimitAttackAdvance(Vector3 delta, Player chargeTarget)
    {
        if (target == null || !target.isAlive)
        {
            return delta;
        }

        Vector3 forward = transform.forward;
        float advance = Vector3.Dot(delta, forward);
        float remaining = chargeTarget == target && advance > 0f
            ? target.MoveWithCharge(this, forward, advance)
            : Mathf.Max(0f, Vector3.Dot(target.transform.position - transform.position, forward) - 1.4f);
        return delta - forward * Mathf.Max(0f, advance - remaining);
    }

    public bool ApplyDamage(int amount) => ApplyDamage(amount, false);

    internal bool ApplyDamage(int amount, bool isHeavyHit, bool isCritical = false)
    {
        int previousHealth = health.currentHealth;
        health.TakeDamage(amount,isCritical);

        if (health.currentHealth == previousHealth)
        {
            return false;
        }

        if (health.currentHealth == 0)
        {
            states.Change<DeadEnemyState>();
            return true;
        }

        // 受伤时先排队叠加受击震动。攻击中保留当前动作，其他情况进入或按需重播受击状态。
        animator.QueueHitShake();

        if (states.current is AttackEnemyState && !isHeavyHit)
        {
            return true;
        }

        if (states.current is HurtEnemyState)
        {
            if (!animator.hasHitShakeLayer)
            {
                states.RestartCurrent();
            }
        }
        else
        {
            states.Change<HurtEnemyState>();
        }

        return true;
    }

    internal void StartPerfectDodgeSlow()
    {
        if (isInHitStop)
        {
            return;
        }
        if (float.IsNegativeInfinity(m_slowStartedAt))
        {
            m_speedBeforeSlow = animator.modelAnimator.speed;
        }
        m_slowStartedAt = GameSession.FeedbackTime;
    }

    internal void EndPerfectDodgeSlow()
    {
        if (float.IsNegativeInfinity(m_slowStartedAt))
        {
            return;
        }
        if (isInHitStop)
        {
            // 停顿持有冻结前的动画速度，等它恢复后再还原慢动作之前的速度。
            m_endSlowAfterHitStop = true;
            return;
        }
        animator.modelAnimator.speed = m_speedBeforeSlow;
        m_slowStartedAt = float.NegativeInfinity;
        m_slowMultiplier = 1f;
        m_endSlowAfterHitStop = false;
    }
}
