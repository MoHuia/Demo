using System;
using System.Collections.Generic;
using UnityEngine;

// 把玩家的代码状态映射到 Animator 动画，并给状态提供动画进度查询。
[RequireComponent(typeof(Player))]
public class PlayerAnimator : MonoBehaviour
{
    // 模型上真正播放动作的 Unity Animator，可在 Inspector 指定，也可从子物体查找。
    public Animator animator;

    // 缓存所属玩家，用来读实际速度和受击动画名。
    protected Player m_player;
    // 缓存玩家状态机，用来订阅切换事件并读取当前与上一状态。
    protected PlayerStateManager m_states;
    // 可选的动作音效组件，播放动作时切换音轨，实际命中时播放撞击声。
    private CombatAttackAudio m_attackAudio;

    // 固定动画路径由各状态类定义。普攻、收招和受击使用运行时选出的动画路径。
    protected readonly Dictionary<Type, string> m_animations = new Dictionary<Type, string>
    {
        { typeof(IdlePlayerState), IdlePlayerState.AnimationState },
        { typeof(WalkStartPlayerState), WalkStartPlayerState.AnimationState },
        { typeof(WalkPlayerState), WalkPlayerState.AnimationState },
        { typeof(RunPlayerState), RunPlayerState.AnimationState },
        { typeof(RunEndPlayerState), RunEndPlayerState.AnimationState },
        { typeof(DashIdlePlayerState), DashIdlePlayerState.AnimationState },
        { typeof(DashRunPlayerState), DashRunPlayerState.AnimationState },
        { typeof(TurnBackPlayerState), TurnBackPlayerState.AnimationState },
        { typeof(DodgeCounterPlayerState), DodgeCounterPlayerState.AnimationState },
        { typeof(DodgeCounterEndPlayerState), DodgeCounterEndPlayerState.AnimationState },
        { typeof(DodgeRushPlayerState), DodgeRushPlayerState.AnimationState },
        { typeof(DodgeRushEndPlayerState), DodgeRushEndPlayerState.AnimationState },
        { typeof(DeadPlayerState), DeadPlayerState.AnimationState }
    };

    // 接续受击时使用更短的动画混合时间，受击停顿也用它估算新姿态何时显现。
    internal float reactionBlendDuration => m_states.last is HurtPlayerState ? 0.05f : 0.08f;

    protected virtual void Awake()
    {
        InitializePlayer();
        m_attackAudio = GetComponent<CombatAttackAudio>();

        if (animator == null || m_states == null)
        {
            Debug.LogError("玩家动画组件缺少 Animator 或状态管理器", this);
            enabled = false;
            return;
        }
    }

    private void Start()
    {
        var names = new HashSet<string>(m_animations.Values);
        var settings = m_player.attackSettings;
        foreach (var attack in settings.NormalCombo)
        {
            names.Add(attack.animation);
            names.Add(attack.recoveryAnimation);
        }
        foreach (var special in new[] { settings.normalSpecial, settings.enhancedSpecial })
        {
            if (special == null) continue;
            names.Add(special.start.animation);
            names.Add(special.attack.animation);
            names.Add(special.recovery.animation);
        }
        foreach (string state in names)
            if (string.IsNullOrWhiteSpace(state) || !animator.HasState(0, Animator.StringToHash(state)))
                Debug.LogError($"玩家 Animator 缺少动画 {state}", this);
    }

    protected virtual void OnEnable()
    {
        InitializeAnimatorEvents();

        HandleStateChanged();
    }

    protected virtual void OnDisable()
    {
        if (m_states != null)
        {
            m_states.events.onChange.RemoveListener(HandleStateChanged);
        }
    }

    protected virtual void InitializePlayer()
    {
        m_player = GetComponent<Player>();

        m_states = GetComponent<PlayerStateManager>();

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }
    }

    protected virtual void InitializeAnimatorEvents()
    {
        m_states.events.onChange.AddListener(HandleStateChanged);
    }

    protected virtual void HandleStateChanged()
    {
        if (m_states.current == null)
        {
            return;
        }


        // 受击动画已经由 Player 根据伤害类型和来向选好。
        if (m_states.current is HurtPlayerState || m_states.current is HitFlyPlayerState)
        {
            Play(m_player.hitAnimation, reactionBlendDuration);
            return;
        }

        if (m_states.current is NormalAttackPlayerState attack)
        {
            Play(attack.animationState);
            return;
        }

        if (m_states.current is NormalAttackEndPlayerState recovery)
        {
            Play(recovery.animationState);
            return;
        }

        if (m_states.current is SpecialAttackPlayerState special)
        {
            Play(special.animationState);
            return;
        }

        var type = m_states.current.GetType();
        if (!m_animations.TryGetValue(type, out var stateName))
        {
            Debug.LogError($"没有配置状态 {type.Name} 对应的动画", this);
            return;
        }

        if (m_states.current is WalkStartPlayerState &&
            (m_states.last is DashIdlePlayerState || m_states.last is HitFlyPlayerState))
        {
            Play(stateName, 0.2f);
            return;
        }

        bool isDash = m_states.current is DashIdlePlayerState ||
                      m_states.current is DashRunPlayerState;
        Play(stateName, isDash ? 0.05f : 0.1f);
    }

    // 用秒数设置过渡时长和播放起点，同步通知音效组件切换音轨。
    public void Play(string fullStateName, float transitionTime = 0.1f, float startTime = 0f)
    {
        int hash = Animator.StringToHash(fullStateName);
        if (!animator.HasState(0, hash))
        {
            Debug.LogError($"Animator 中找不到状态 {fullStateName}", this);
            return;
        }

        animator.CrossFadeInFixedTime(hash, transitionTime, 0, startTime);
        m_attackAudio?.Begin(animator, fullStateName, hash, startTime);
    }

    internal void PlayAttackImpact(int hitIndex) => m_attackAudio?.PlayImpact(hitIndex);

    // 受击停顿用它判断姿态是否已显现。过渡中要求目标动画至少混合到一半。
    internal bool HasVisibleReaction(int stateHash)
    {
        if (animator.IsInTransition(0))
        {
            return animator.GetNextAnimatorStateInfo(0).fullPathHash == stateHash &&
                   animator.GetAnimatorTransitionInfo(0).normalizedTime >= 0.5f;
        }

        return animator.GetCurrentAnimatorStateInfo(0).fullPathHash == stateHash;
    }

    // 确认指定的非循环动画已经播完，同时避开状态过渡。
    public bool IsAnimationFinished(string fullStateName, int layer = 0)
    {
        if (animator == null)
        {
            return false;
        }

        if (animator.IsInTransition(layer))
        {
            return false;
        }

        var state = animator.GetCurrentAnimatorStateInfo(layer);

        return state.IsName(fullStateName) && !state.loop && state.normalizedTime >= 1f;
    }

    public bool CanMoveAfterAnimationTime(string fullStateName, float minimumTime, int layer = 0)
    {
        // 等过渡完成且当前动画匹配后，再用它的进度判断命中或接招。
        if (animator == null || animator.IsInTransition(layer))
        {
            return false;
        }

        var state = animator.GetCurrentAnimatorStateInfo(layer);

        if (!state.IsName(fullStateName))
        {
            return false;
        }

        // 把 Animator 的归一化进度换成动画秒数，方便与配置时点比较。
        float animationTime = state.normalizedTime * state.length;

        return !float.IsInfinity(animationTime) && animationTime >= minimumTime;
    }
}
