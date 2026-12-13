using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 玩家行为入口
/// </summary>
[DefaultExecutionOrder(-200)]
[RequireComponent(typeof(CharacterController), typeof(PlayerInputManager), typeof(PlayerStateManager))]
public class Player : Entity<Player>
{
    // 在 Inspector 绑定共用的 PlayerStats 资源
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private EngineData equippedEngine;
    [SerializeField] private EngineData[] startingInventory = System.Array.Empty<EngineData>();
    [SerializeField] private DriveDiscData[] startingDriveDiscs = System.Array.Empty<DriveDiscData>();
    [SerializeField] private Transform cameraTransform; // 移动方向的镜头参照
    [SerializeField] private float rotationSpeed = 20f; // 平滑面朝输入方向时的插值倍率
    // 兼容未绑定 PlayerStats 的旧场景
    [SerializeField, HideInInspector] private float hitFlyUpSpeed = 5.4f;
    [SerializeField, HideInInspector] private float hitFlyTravelScale = 0.7f;

    [SerializeField, Min(0)] private int startingSpecialEnergy; // 进入场景时的特殊技能量

    private Vector3 m_hitFlyDirection; // 击飞的方向
    private Health m_health; // 玩家生命
    internal float lastCombatHitTime { get; private set; } = float.NegativeInfinity; // 最近一次有效战斗反馈的游戏时间，方便给战斗构图续时
    internal float lastPerfectDodgeTime { get; private set; } = float.NegativeInfinity; // 最近一次极限闪避的非缩放时间，镜头据此启动并推进反馈
    private readonly HashSet<Enemy> m_attackers = new HashSet<Enemy>(); // 记录当前正在攻击的敌人，方便闪避查询是否为极限闪避
    private bool m_specialCancelQueued; // 普攻或收招期间缓存的特殊技请求
    private BufferedInputRequest m_dashRequest; // 闪避请求使用 Time.time 的时间轴
    private Vector3 m_bufferedDashDirection; // 闪避那一下的镜头相对移动方向
    private float m_dashChainUntil = float.NegativeInfinity; // 存连闪窗口的截止时间
    private float m_dashCooldownUntil = float.NegativeInfinity; // 存闪避冷却的截止时间
    private Enemy m_hitStopAttacker; // 玩家攻击时停顿的敌人
    private Coroutine m_hitStopRoutine; // 停顿协程
    private Enemy m_chargeAttacker; // 使玩家移动的敌人

    public PlayerInputManager inputs { get; private set; } // 输入组件
    public PlayerStateManager states { get; private set; } // 玩家状态机
    public int specialEnergy { get; private set; } // 获取当前能量
    public int MaxSpecialEnergy => Mathf.Max(1, stats.maxSpecialEnergy); // 最大能量
    public int EnhancedSpecialCost => Mathf.Max(1, attackSettings.enhancedEnergyCost);
    public CharacterRuntimeData Character { get; private set; }
    public InventoryModel Inventory { get; } = new InventoryModel();
    public CharacterStatsSnapshot FinalStats => Character.Stats;
    public EngineData EquippedEngine => Character != null ? Character.EquippedEngine : equippedEngine;

    internal PlayerStats stats => playerStats != null ? playerStats : PlayerStats.Default; // 状态统一从这里取配置，未绑定资源时回退到默认值
    internal PlayerAttackSettings attackSettings =>
        stats.attackSettings != null ? stats.attackSettings : PlayerAttackSettings.Default;

    public PlayerAnimator animator { get; private set; } // 玩家动画组件
    public bool isAlive => m_health == null || m_health.currentHealth > 0; // 是否存活
    public Transform cameraTarget => cameraTransform; // 镜头方向，为后续移动计算世界方向
    public bool useRootMotion { get; private set; } // 是否接受动画提供的位移
    public bool useRootRotation { get; private set; }  // 是否接受根运动的偏航角，例如急转身
    public float DashCooldownRemaining => Mathf.Max(0f, m_dashCooldownUntil - Time.time); // 算出闪避冷却时间还剩多少

    internal Enemy dodgeCounterTarget { get; private set; } // 极限闪避反击目标
    internal Vector3 dashDirection { get; private set; } // 闪避的方向
    internal bool isCarriedByCharge => m_chargeAttacker != null; // 是否被冲撞携带
    internal string hitAnimation { get; private set; } = "Base Layer.Hit_L_F"; // 受击播放的完整 Animator 状态名
    internal PlayerHitReaction hitReaction { get; private set; } // 被攻击的类型：轻击 or 重击

    internal event System.Action<CombatCameraShakeSettings> cameraShakeRequested; // 给镜头的震动参数的事件

    /// <summary>
    /// 初始化
    /// </summary>
    protected override void Awake()
    {
        base.Awake();
        inputs = GetComponent<PlayerInputManager>();
        states = GetComponent<PlayerStateManager>();
        animator = GetComponent<PlayerAnimator>();
        m_health = GetComponent<Health>();
        specialEnergy = Mathf.Max(0, startingSpecialEnergy);
        var hitbox = GetComponent<PlayerAttackHitbox>();
        int initialHealth = m_health != null ? m_health.MaxHealth : 100;
        Character = playerStats != null
            ? playerStats.CreateCharacter(initialHealth, equippedEngine)
            : new CharacterRuntimeData(hitbox != null ? hitbox.ConfiguredBaseDamage : 10,
                initialHealth, MaxSpecialEnergy, stats.critChance, stats.critDamageMultiplier, equippedEngine, stats.baseDefense);

        // 持有记录属于玩家，关闭背包不会销毁这些数据
        for (int i = 0; i < startingInventory.Length; i++)
            if (startingInventory[i] != null)
                Inventory.TryAdd(new EngineItem("starter_" + (i + 1).ToString("000"), startingInventory[i], 0));

        foreach (EngineItem item in Inventory.Items)
            if (item.Data == equippedEngine) { Character.EquipItem(item); break; }

        for (int set = 0; set < startingDriveDiscs.Length; set++)
            if (startingDriveDiscs[set] != null)
                for (int position = 1; position <= 6; position++)
                    Inventory.TryAdd(new EngineItem($"disc_{set + 1}_{position}", startingDriveDiscs[set], 0, position));

        // 每次受伤都读取最新的最终防御，换装后不需要再同步一份数值
        if (m_health != null) m_health.BindDefense(() => Character.Stats.Defense);

        if (animator == null)
        {
            Debug.LogError("玩家缺少 PlayerAnimator", this);
            enabled = false;
            return;
        }

        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        if (cameraTransform == null)
        {
            Debug.LogError("Player needs a camera reference.", this);
            enabled = false;
        }
    }

    // 在 Start 初始化状态机，等组件执行 Awake 和 OnEnable 后再发出首次切换事件
    private void Start()
    {
        if (playerStats == null) Debug.LogWarning("Player 未指定 PlayerStats，使用兼容默认值", this);
        if (stats.attackSettings == null) Debug.LogWarning("PlayerStats 未指定招式配置，使用兼容默认值", this);
        foreach (string issue in attackSettings.GetConfigurationIssues())
            Debug.LogWarning($"招式配置 {attackSettings.name}: {issue}", attackSettings);
        states.Initialize(this);

        // 等 Health.Awake 初始化血量后，再接收生命上限变化
        Character.Changed += RefreshHealth;
        RefreshHealth(Character.Stats);
    }

    private void RefreshHealth(CharacterStatsSnapshot finalStats)
    {
        if (m_health != null)
            m_health.SetMaxHealth(finalStats.MaxHealth);
    }

    private void OnDestroy()
    {
        if (Character != null)
            Character.Changed -= RefreshHealth;
    }

    protected override void Update()
    {
        // 在命中检测和停顿判断前记下 E，恢复状态更新后再尝试取消普攻
        if (isAlive && Time.timeScale > 0f &&
            (states.current is NormalAttackPlayerState || states.current is NormalAttackEndPlayerState) &&
            inputs.GetSpecialAttackDown())
        {
            m_specialCancelQueued = true;
        }

        // 停顿期间 base.Update 会跳过状态更新，在这里先记下本帧的接招输入
        if (isInHitStop && Time.timeScale > 0f)
        {
            if (states.current is NormalAttackPlayerState attack && inputs.GetAttackDown())
            {
                attack.BufferNextAttack();
            }
            else if (states.current is SpecialAttackPlayerState specialAttack)
            {
                specialAttack.BufferAttackInput(inputs);
            }
        }

        // 顺延已有的闪避缓冲，让它在停顿结束后还有时间被使用
        if (isInHitStop) m_dashRequest.ExtendAcrossStop(Time.time, Time.deltaTime);
        if (isAlive && Time.timeScale > 0f && inputs.GetDashDown())
        {
            m_dashRequest.Buffer(Time.time, stats.dashBufferTime);
            // 保存玩家按下闪避时的方向，请求真正被用掉时沿这个方向走
            m_bufferedDashDirection = inputs.GetMovementCameraDirection(cameraTarget);
        }

        base.Update();
    }

    protected override void OnDisable()
    {
        m_chargeAttacker = null;
        ClearSpecialCancel();
        CancelHitStop();
        base.OnDisable();
    }

    protected override void HandleStates()
    {
        if (Time.timeScale <= 0f || !isAlive)
        {
            return;
        }

        // 常规移动状态在这里统一处理起手，其他动作各自决定什么时候能取消
        bool canStartAction =
            states.current is IdlePlayerState ||
            states.current is WalkStartPlayerState ||
            states.current is WalkPlayerState ||
            states.current is RunPlayerState ||
            states.current is RunEndPlayerState;

        if (canStartAction && TryStartDash())
        {
            return;
        }

        // 待机、移动等状态在这里起手，后续连段由普攻状态自己推进
        if (canStartAction && TryStartSpecialAttack())
        {
            return;
        }

        if (canStartAction && inputs.GetAttackDown())
        {
            states.Change<NormalAttackPlayerState>();
            return;
        }

        states.Step();
    }

    internal bool TryStartSpecialAttack()
    {
        if (!m_specialCancelQueued && !inputs.GetSpecialAttackDown())
        {
            return false;
        }

        ClearSpecialCancel();
        states.Change<SpecialAttackPlayerState>();
        return true;
    }

    /// <summary>
    /// 基础攻击力
    /// </summary>
    internal int GetBaseAttackDamage(int fallback)
    {
        return Character != null ? Character.Stats.Attack : fallback;
    }

    // 只清短时请求，连段和特殊技的阶段请求仍由原动作消费
    internal void ClearTransientInputRequests()
    {
        m_dashRequest.Clear();
        m_bufferedDashDirection = Vector3.zero;
        (states?.current as PlayerState)?.ClearTransientRequests();
    }

    internal void ClearSpecialCancel() => m_specialCancelQueued = false;

    internal void GainSpecialEnergyFromNormalHit()
    {
        specialEnergy = Mathf.Clamp(specialEnergy + stats.energyPerNormalHit, 0, MaxSpecialEnergy);
    }

    internal bool TrySpendSpecialEnergy(int cost)
    {
        if (specialEnergy < cost)
        {
            return false;
        }

        specialEnergy -= cost;
        return true;
    }

    public void FaceDirectionSmooth(Vector3 direction) => FaceDirection(direction, rotationSpeed);

    // 收招或恢复时检查玩家是否还在推方向，再进入走路或起步
    internal bool TryResumeWalk(bool useWalkStart = false)
    {
        var direction = inputs.GetMovementCameraDirection(cameraTarget);
        if (direction.sqrMagnitude <= 0.01f)
        {
            return false;
        }

        if (useWalkStart)
        {
            states.Change<WalkStartPlayerState>();
        }
        else
        {
            states.Change<WalkPlayerState>();
        }
        FaceDirectionSmooth(direction);
        return true;
    }

    // 状态进出时选择是否接收动画位移，以及是否同时接收动画的偏航旋转
    public void SetRootMotionEnabled(bool value, bool applyRotation = false)
    {
        useRootMotion = value;
        useRootRotation = value && applyRotation;

        if (!value)
        {
            StopMoving();
        }
    }

    // 由模型上的 PlayerRootMotion 在 OnAnimatorMove 中调用，位移最终交给基类的 CharacterController
    public void ApplyRootMotion(Vector3 deltaPosition, Quaternion deltaRotation)
    {
        if (!useRootMotion || GameSession.IsPaused)
        {
            return;
        }

        if (states.current is HitFlyPlayerState)
        {
            ApplyRootYaw(deltaRotation);
            if (!isInHitStop)
            {
                // 击飞时取动作素材水平移动的长度，沿远离攻击者的方向使用这段位移
                float travel = Vector3.ProjectOnPlane(deltaPosition, Vector3.up).magnitude;
                float travelScale = playerStats != null ? playerStats.hitFlyTravelScale : hitFlyTravelScale;
                AddRootMotion(m_hitFlyDirection * (travel * travelScale));
            }
            return;
        }
        if (isInHitStop)
        {
            return;
        }

        var normalAttack = states.current as NormalAttackPlayerState;
        var specialAttack = states.current as SpecialAttackPlayerState;
        var dodgeCounter = states.current as DodgeCounterPlayerState;
        var rush = states.current as DodgeRushPlayerState;
        // 带目标的攻击可以用目标距离约束前移
        Enemy target = normalAttack?.attackTarget ?? specialAttack?.attackTarget ??
                       dodgeCounter?.attackTarget ?? rush?.attackTarget;

        if (target != null && target.health.currentHealth > 0)
        {
            Vector3 offset = target.transform.position - transform.position;
            offset.y = 0f;

            // 两个控制器的半径再加预留间隙，得到希望保留的水平中心距离
            float stopDistance = controller.radius + target.controller.radius + stats.attackStopGap;
            float distance = offset.magnitude;
            float remainingDistance = Mathf.Max(0f, distance - stopDistance);
            Vector3 direction = offset.normalized;

            // 点积取出这一帧动画位移沿目标方向的分量
            float forwardTravel = Vector3.Dot(deltaPosition, direction);

            // 闪反初段允许近距离补一点前移，补的位移仍受剩余距离限制
            if (dodgeCounter != null && dodgeCounter.canAssistApproach &&
                distance <= 3.5f && forwardTravel >= 0f)
            {
                forwardTravel = Mathf.Max(forwardTravel, 4f * Time.deltaTime);
            }

            if (forwardTravel > 0f)
            {
                // 朝目标走时只允许走到预留间隙为止，避免贴近后继续冲
                deltaPosition = direction * Mathf.Min(forwardTravel, remainingDistance);
            }
        }

        AddRootMotion(deltaPosition);

        if (useRootRotation)
        {
            ApplyRootYaw(deltaRotation);
        }
    }

    private void ApplyRootYaw(Quaternion deltaRotation)
    {
        // 只取动画绕世界竖直轴的转向量，角色根节点不随动作倾斜或仰俯
        float yaw = deltaRotation.eulerAngles.y;
        transform.rotation *= Quaternion.Euler(0f, yaw, 0f);
    }

    // 用掉有效的闪避请求，方向决定移动或原地闪避，同类型连闪则重新进入当前状态
    public bool TryStartDash()
    {
        // 先检查请求是否过期，再清掉它，同一个请求只允许触发一次闪避
        if (!m_dashRequest.IsPending(Time.time))
        {
            return false;
        }

        if (DashCooldownRemaining > 0f)
        {
            return false;
        }

        m_dashRequest.Clear();

        dashDirection = m_bufferedDashDirection;
        if (dashDirection.sqrMagnitude > 0.01f)
        {
            if (states.current is DashRunPlayerState)
            {
                states.RestartCurrent();
            }
            else
            {
                states.Change<DashRunPlayerState>();
            }
        }
        else if (states.current is DashIdlePlayerState)
        {
            states.RestartCurrent();
        }
        else
        {
            states.Change<DashIdlePlayerState>();
        }

        if (inputs.GetAttackDown() && states.current is DodgePlayerState dodge)
        {
            dodge.BufferAttack();
        }

        float now = Time.time;
        if (now < m_dashChainUntil)
        {
            m_dashCooldownUntil = now + stats.dashCooldown;
            m_dashChainUntil = float.NegativeInfinity;
        }
        else
        {
            m_dashChainUntil = now + stats.dashChainWindow;
        }

        return true;
    }

    // 临时把攻击者交给闪反状态，切换时由新状态的 OnEnter 读取
    internal void StartDodgeCounter(Enemy attacker)
    {
        dodgeCounterTarget = attacker;
        states.Change<DodgeCounterPlayerState>();
        dodgeCounterTarget = null;
    }

    internal void RecordPerfectDodge()
    {
        lastPerfectDodgeTime = GameSession.FeedbackTime;
        RecordCombatHit();
    }

    internal void RegisterAttacker(Enemy attacker) => m_attackers.Add(attacker);

    internal void UnregisterAttacker(Enemy attacker) => m_attackers.Remove(attacker);

    internal bool HasPendingDodgeProbe(Bounds origin, float remainingTime)
    {
        foreach (var attacker in m_attackers)
        {
            if (attacker.states?.current is AttackEnemyState attack &&
                attack.HasPendingDodgeProbe(attacker, origin, remainingTime))
            {
                return true;
            }
        }
        return false;
    }

    public void ApplyDamage(int amount, Enemy attacker = null, bool launchOnHit = false)
    {
        TryApplyDamage(amount, attacker, launchOnHit ? PlayerHitReaction.Launch : PlayerHitReaction.Light, 0f);
    }

    // 敌方的受击结算入口，返回是否实际扣血，以便调用者决定命中反馈
    internal bool TryApplyDamage(int amount, Enemy attacker, PlayerHitReaction reaction, float hitStopSeconds,
        bool allowHitBasedDodge = true)
    {
        if (amount <= 0 || m_health == null || !isAlive)
        {
            return false;
        }

        // 无敌期间挡下伤害，允许用命中确认极限闪避时，这次接触也会通知闪避状态
        if (states.current is PlayerState state && state.isInvulnerable)
        {
            if (allowHitBasedDodge)
            {
                (state as DodgePlayerState)?.ConfirmPerfectDodge(this, attacker);
            }
            return false;
        }

        // 扣血后优先处理死亡，再根据停顿、击飞和普通受击的情况处理动作
        int previousHealth = m_health.currentHealth;
        m_health.TakeDamage(amount);

        if (m_health.currentHealth < previousHealth)
        {
            RecordCombatHit();

            m_dashRequest.Clear();
            ClearSpecialCancel();

            if (!isAlive)
            {
                CancelHitStop();
                states.Change<DeadPlayerState>();
                if (hitStopSeconds > 0f)
                {
                    m_hitStopRoutine = StartCoroutine(PlayHitStop(attacker, hitStopSeconds, DeadPlayerState.AnimationState));
                }
                return true;
            }

            if (isInHitStop)
            {
                return true;
            }
            if (states.current is HitFlyPlayerState)
            {
                if (hitStopSeconds > 0f)
                {
                    m_hitStopRoutine = StartCoroutine(PlayHitStop(attacker, hitStopSeconds));
                }
                return true;
            }

            // 普通特殊技的出招阶段可以顶住轻击，玩家仍会扣血和产生受击停顿
            if (reaction == PlayerHitReaction.Light &&
                states.current is SpecialAttackPlayerState special && special.resistsLightHit)
            {
                if (hitStopSeconds > 0f)
                {
                    m_hitStopRoutine = StartCoroutine(PlayHitStop(attacker, hitStopSeconds));
                }
                return true;
            }

            hitReaction = reaction;
            // 结合攻击来自身前或身后，以及轻击、重击、击飞类型挑选动画
            hitAnimation = SelectHitAnimation(attacker, reaction);
            if (reaction == PlayerHitReaction.Launch)
            {
                // 优先用远离敌人的方向，两人水平位置几乎重合时，用玩家身后作为退路
                Vector3 away = attacker != null ? transform.position - attacker.transform.position : Vector3.zero;
                away.y = 0f;

                m_hitFlyDirection = away.sqrMagnitude > 1f / 10_000 ? away.normalized : -transform.forward;
            }
            StartHitReaction(reaction);
            if (hitStopSeconds > 0f || reaction == PlayerHitReaction.Launch)
            {
                float duration = hitStopSeconds > 0f ? hitStopSeconds : stats.hitFlyStopTime;
                m_hitStopRoutine = StartCoroutine(PlayHitStop(attacker, duration, hitAnimation));
            }
            return true;
        }
        return false;
    }

    private string SelectHitAnimation(Enemy attacker, PlayerHitReaction reaction)
    {
        // 把玩家的前方向与指向攻击者的向量做点积，负值表示敌人在身后
        bool fromBack = attacker != null &&
            Vector3.Dot(Vector3.ProjectOnPlane(transform.forward, Vector3.up),
                attacker.transform.position - transform.position) < 0f;
        switch (reaction)
        {
            case PlayerHitReaction.Heavy:
                return fromBack ? "Base Layer.Hit_H_B" : "Base Layer.Hit_H_F";
            case PlayerHitReaction.Launch:
                return fromBack ? "Base Layer.HitFly_B" : "Base Layer.HitFly_F";
            default:
                return fromBack ? "Base Layer.Hit_L_B" : "Base Layer.Hit_L_F";
        }
    }

    private void StartHitReaction(PlayerHitReaction reaction)
    {
        if (reaction == PlayerHitReaction.Launch)
        {
            states.Change<HitFlyPlayerState>();
        }
        else if (states.current is HurtPlayerState)
        {
            states.RestartCurrent();
        }
        else
        {
            states.Change<HurtPlayerState>();
        }
    }

    internal void BeginHitFly() =>
        verticalVelocity = playerStats != null ? playerStats.hitFlyUpSpeed : hitFlyUpSpeed;

    internal void BeginChargeCarry(Enemy attacker) => m_chargeAttacker = attacker;

    internal void EndChargeCarry(Enemy attacker)
    {
        if (m_chargeAttacker == attacker)
        {
            m_chargeAttacker = null;
        }
    }

    // 冲撞携带玩家时返回控制器实际推走的距离，供敌人约束自己的推进
    internal float MoveWithCharge(Enemy attacker, Vector3 direction, float distance)
    {
        if (m_chargeAttacker != attacker || !isAlive || isInHitStop || !controller.enabled)
        {
            return 0f;
        }

        Vector3 before = transform.position;
        controller.Move(direction * distance);
        return Mathf.Clamp(Vector3.Dot(transform.position - before, direction), 0f, distance);
    }

    // 镜头用这个时间判断近期是否还在交战
    internal void RecordCombatHit() => lastCombatHitTime = Time.time;

    // 招式提供本次震动的幅度和方向，频率与时长读取共用配置
    internal void RequestAttackMotionShake(float radius, float angle = 90f)
    {
        var settings = attackSettings;
        RequestCameraShake(new CombatCameraShakeSettings
        {
            radius = radius,
            frequency = settings.actionShakeFrequency,
            duration = settings.actionShakeDuration,
            verticalAngle = angle
        });
    }

    // 震动幅度大于 0，就通知镜头组件播放震动
    internal void RequestCameraShake(CombatCameraShakeSettings settings)
    {
        if (settings.radius > 0f)
        {
            cameraShakeRequested?.Invoke(settings);
        }
    }

    // 敌人立即冻结，有受击动画时，玩家先进入新姿态再冻结模型
    private IEnumerator PlayHitStop(Enemy attacker, float duration, string reactionState = null)
    {
        // 用非缩放时钟记录真实起止时刻，敌我暂停动画后，这个时钟还在继续
        float startedAt = GameSession.FeedbackTime;
        float endTime = startedAt + duration;
        BeginHitStop(reactionState == null ? animator.animator : null);
        m_hitStopAttacker = attacker;
        if (attacker != null)
        {
            attacker.BeginHitStop(attacker.animator.modelAnimator);
        }

        if (reactionState != null)
        {
            int stateHash = Animator.StringToHash(reactionState);

            // 给动画混合留出最短时间，并确认目标受击姿态开始显现
            float poseReadyTime = startedAt +
                (reactionState == DeadPlayerState.AnimationState ? 0.05f : animator.reactionBlendDuration * 0.5f);
            do
            {
                yield return null;
            } while (GameSession.FeedbackTime < endTime &&
                     (GameSession.FeedbackTime < poseReadyTime || !animator.HasVisibleReaction(stateHash)));

            if (GameSession.FeedbackTime < endTime)
            {
                FreezeHitStopAnimator(animator.animator);
            }
        }

        // 等姿态的时间包含在总停顿内，这里只等待剩余时间
        while (GameSession.FeedbackTime < endTime) yield return null;

        FinishHitStop();
    }

    // 统一恢复玩家和攻击者，协程完成和主动取消都走这里
    private void FinishHitStop()
    {
        EndHitStop();
        if (m_hitStopAttacker != null)
        {
            m_hitStopAttacker.EndHitStop();
        }

        m_hitStopAttacker = null;
        m_hitStopRoutine = null;
    }

    private void CancelHitStop()
    {
        if (m_hitStopRoutine != null)
        {
            StopCoroutine(m_hitStopRoutine);
            FinishHitStop();
        }
    }
}
