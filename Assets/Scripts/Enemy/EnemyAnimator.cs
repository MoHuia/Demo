using UnityEngine;

// 在敌人的代码状态和模型 Animator 之间传递切换结果、播放时间和受击反馈。
public class EnemyAnimator : MonoBehaviour
{
    // 基础层待机状态的完整路径哈希。
    private static readonly int k_IdleHash = Animator.StringToHash("Base Layer.Idle");
    // 基础层受击状态哈希，播放和检查受击结束都用它。
    private static readonly int k_HitHash = Animator.StringToHash("Base Layer.Hit");
    // 基础层死亡动画的状态哈希。
    private static readonly int k_DeathHash = Animator.StringToHash("Base Layer.Death");
    // 追击动画完整名，也用来寻找对应的动作音轨。
    private const string k_ChaseState = "Base Layer.Chase";
    // 追击动画完整名对应的状态哈希。
    private static readonly int k_ChaseHash = Animator.StringToHash(k_ChaseState);
    // 专门叠加敌人受击抖动的 Animator 层名。
    private const string k_HitShakeLayer = "HitShake Layer";
    // 受击叠加层中实际播放抖动的状态哈希。
    private static readonly int k_HitShakeHash = Animator.StringToHash("HitShake Layer.Hit_Shake");
    // 叠加层的空状态，死亡时切过去清掉抖动。
    private static readonly int k_EmptyHitShakeHash = Animator.StringToHash("HitShake Layer.Empty");
    // 当前招式的 Animator 状态哈希。读时间时会用它校验读到的是这段动画。
    private int m_attackHash;
    // 叠加层的索引。Animator 找不到该层时返回 -1。
    private int m_hitShakeLayer;
    // 是否排了一个待播的受击抖动，敌人会在停顿结束后消费。
    private bool m_hitShakeQueued;
    // 模型子物体上的 Unity Animator。
    private Animator m_animator;
    // 所属敌人状态机，用于订阅切换和选择动画。
    private EnemyStateManager m_states;
    // 可选的动作音轨和命中音效播放器。
    private CombatAttackAudio m_attackAudio;
    // 给敌人脚本和命中停顿直接控制模型动画速度的入口。
    internal Animator modelAnimator => m_animator;
    // 是否找到受击抖动层。缺该层时由受击状态承担反馈。
    internal bool hasHitShakeLayer => m_hitShakeLayer >= 0;
    // 每次成功播放或切段时递增，让 Enemy 识别位移采样点需要重置。
    internal int attackPoseVersion { get; private set; }

    // 攻击已经进入目标姿态且没有过渡时，Enemy 才提取这段动作的骨骼位移。
    internal bool hasAttackPose => m_attackHash != 0 && !m_animator.IsInTransition(0) &&
                                   m_animator.GetCurrentAnimatorStateInfo(0).fullPathHash == m_attackHash;

    private void Awake()
    {
        m_animator = GetComponentInChildren<Animator>();
        m_states = GetComponent<EnemyStateManager>();
        m_attackAudio = GetComponent<CombatAttackAudio>();
        m_hitShakeLayer = m_animator.GetLayerIndex(k_HitShakeLayer);
    }

    private void OnEnable()
    {
        m_states.events.onChange.AddListener(HandleStateChanged);
        HandleStateChanged();
    }

    private void OnDisable()
    {
        m_states.events.onChange.RemoveListener(HandleStateChanged);
        m_hitShakeQueued = false;
    }

    // 普通状态在这里切动画；攻击状态的 OnEnter 会自己按招式配置选好动画并播放。
    private void HandleStateChanged()
    {
        if (!(m_states.current is AttackEnemyState))
        {
            m_attackAudio?.Clear();
        }

        if (m_states.current is DeadEnemyState)
        {
            m_hitShakeQueued = false;
            // 死亡时清理受击叠加层，避免残留震动覆盖死亡姿势。
            if (hasHitShakeLayer)
            {
                m_animator.Play(k_EmptyHitShakeHash, m_hitShakeLayer, 0f);
            }
            m_animator.CrossFadeInFixedTime(k_DeathHash, 0.12f, 0, 0f);
            return;
        }

        if (m_states.current is HurtEnemyState)
        {
            m_animator.Play(k_HitHash, 0, 0f);
        }
        else if (m_states.current is IdleEnemyState)
        {
            m_animator.CrossFadeInFixedTime(k_IdleHash, 0.20f, 0, 0f);
        }
        else if (m_states.current is ChaseEnemyState && m_animator.HasState(0, k_ChaseHash))
        {
            m_animator.CrossFadeInFixedTime(k_ChaseHash, 0.18f, 0, 0f);
            m_attackAudio?.Begin(m_animator, k_ChaseState, k_ChaseHash, 0f);
        }
    }

    public bool IsHitFinished() => IsStateFinished(k_HitHash);

    internal void QueueHitShake() => m_hitShakeQueued = hasHitShakeLayer;

    // 在叠加层播放受击反应，可以与底层的继续攻击同时进行。
    internal void PlayQueuedHitShake()
    {
        if (!m_hitShakeQueued)
        {
            return;
        }

        m_hitShakeQueued = false;

        if (!m_animator.GetCurrentAnimatorStateInfo(m_hitShakeLayer).IsName("HitShake Layer.Hit_Shake"))
        {
            m_animator.Play(k_HitShakeHash, m_hitShakeLayer, 0f);
        }
    }

    public bool IsAttackFinished() => m_attackHash != 0 && IsStateFinished(m_attackHash);

    internal bool PlayAttack(string stateName, float startTime = 0f, float blendTime = 0.14f)
    {
        string fullStateName = "Base Layer." + stateName;
        int hash = Animator.StringToHash(fullStateName);
        if (!m_animator.HasState(0, hash))
        {
            Debug.LogError($"怪物 Animator 找不到攻击状态 {stateName}", this);
            return false;
        }

        m_attackHash = hash;
        // 每次播放或切入攻击分支都递增，通知根运动提取逻辑重新建立采样起点。
        attackPoseVersion++;

        m_animator.CrossFadeInFixedTime(hash, blendTime, 0, startTime);
        m_attackAudio?.Begin(m_animator, fullStateName, hash, startTime);
        return true;
    }

    internal void PlayAttackImpact(AudioClip clip) => m_attackAudio?.PlayImpact(clip);

    internal bool TryGetAttackTime(out float seconds)
    {
        return TryGetAttackTime(out seconds, out _);
    }

    // 同时返回归一化进度和动画秒数。当前动画还没切进去时，也可以读取过渡目标的进度。
    internal bool TryGetAttackTime(out float seconds, out float progress)
    {
        var state = m_animator.GetCurrentAnimatorStateInfo(0);
        if (state.fullPathHash != m_attackHash && m_animator.IsInTransition(0))
        {
            state = m_animator.GetNextAnimatorStateInfo(0);
        }

        progress = state.normalizedTime;
        seconds = progress * state.length;
        return m_attackHash != 0 && state.fullPathHash == m_attackHash;
    }

    private bool IsStateFinished(int stateHash)
    {
        var state = m_animator.GetCurrentAnimatorStateInfo(0);
        return state.fullPathHash == stateHash && state.normalizedTime >= 1f;
    }
}
