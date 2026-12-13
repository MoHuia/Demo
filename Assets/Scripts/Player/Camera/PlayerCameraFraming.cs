using Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 为 Cinemachine 设置基础构图，再叠加普攻、闪避攻击与极限闪避的反馈。
[DefaultExecutionOrder(-100)]
[DisallowMultipleComponent]
public class PlayerCameraFraming : MonoBehaviour
{
    // 读取玩家状态、最近一次交战及极限闪避时间。
    [SerializeField] private Player m_player;

    [Header("镜头构图")]
    // 被调整构图、跟随距离与 FOV 的 Cinemachine 虚拟相机。
    [SerializeField] private CinemachineVirtualCamera virtualCamera;

    // 放松待机时的基础距离和角色画面纵向位置。
    [SerializeField] private Vector2 idleFraming = new Vector2(4f, 0.47f);
    // 起步、走路和跑步使用的基础距离和画面构图。
    [SerializeField] private Vector2 movingFraming = new Vector2(5.4f, 0.55f);
    // 近期有交战时使用的距离和画面构图，拉远以留出视野。
    [SerializeField] private Vector2 combatFraming = new Vector2(8.2f, 0.67f);
    // 从最近一次战斗记录起，保持战斗构图的游戏秒数。
    [SerializeField, Min(0f)] private float combatFramingHoldTime = 15f;
    // 调整到移动构图时使用的平滑时间。
    [SerializeField, Min(0.01f)] private float movingFramingSmoothTime = 0.85f;
    // 调整到战斗构图时使用的平滑时间。
    [SerializeField, Min(0.01f)] private float combatFramingSmoothTime = 1.35f;
    // 放松或把镜头拉近时使用的较慢平滑时间。
    [SerializeField, Min(0.01f)] private float idleFramingSmoothTime = 3.2f;

    [Header("攻击推近")]
    // 闪反或突击时镜头最多向玩家推近多少。
    [SerializeField, Min(0f)] private float attackPushDistance = 0.5f;
    // 镜头推近阶段的时间。
    [SerializeField, Min(0.01f)] private float attackPushTime = 0.08f;
    // 推近完成后回到基础距离的时间。
    [SerializeField, Min(0.01f)] private float attackReturnTime = 0.2f;

    [Header("极限闪避成功")]
    // 极限闪避反馈全开时叠加给视野角的度数。
    [SerializeField] private float perfectDodgeFovOffset = 5f;
    // 极限闪避暗角达到全权重时的强度。
    [SerializeField, Range(0f, 1f)] private float perfectDodgeVignetteIntensity = 0.32f;

    // Cinemachine 的第三人称跟随组件，用于设置距离和肩部偏移。
    private Cinemachine3rdPersonFollow m_cameraBody;
    // 负责把角色放在画面指定位置的构图组件，用于写屏幕纵向位置。
    private CinemachineComposer m_composer;
    // 是否已经切到移动构图习惯，待机达到放松条件才清掉。
    private bool m_useMovingFraming;
    // 平滑后的基础构图。x 为跟随距离，y 为屏幕纵向位置。
    private Vector2 m_currentFraming;
    // SmoothDamp 的速度缓存，需要跨帧保留才能连续平滑。
    private Vector2 m_framingVelocity;
    // 虚拟相机原始视野角，攻击和闪避偏移以它为基准。
    private float m_baseFieldOfView;
    // 虚拟相机原始肩部偏移，动作附加的高度在这个值上累加。
    private Vector3 m_baseShoulderOffset;
    // 第五段普攻的参考基准 FOV，用目标角度减它得到需要叠加的差值。
    private const float k_SourceNeutralFov = 60f;
    // 一个攻击配置帧对应的秒数，用于定位构图切换点。
    private const float k_AttackFrame = 1f / 60f;
    // 离开有专属构图的普攻动作时，镜头偏移回零的插值时长。
    private const float k_AttackFramingReturnTime = 0.2f;

    // 极限闪避镜头偏移从当前权重升到全开的时间。
    private const float k_PerfectDodgeCameraIn = 0.5f;
    // 达到峰值后，构图偏移回到基础值的时间。
    private const float k_PerfectDodgeCameraOut = 0.7f;
    // 极限闪避全权重时叠加给肩部偏移的竖直位移。
    private const float k_PerfectDodgeCameraY = -0.3f;
    // 暗角从不可见到完全显示的时间。
    private const float k_PerfectDodgeVignetteIn = 0.08f;
    // 暗角满强度后回到不可见的时间。
    private const float k_PerfectDodgeVignetteOut = 0.52f;
    // 镜头恢复段的归一化进度曲线，控制偏移如何回到 0。
    private static readonly AnimationCurve k_PerfectDodgeReturn = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 0f),
        new Keyframe(0.410f, 0.185f, 1.195f, 1.195f),
        new Keyframe(1f, 1f, 0f, 0f));
    // 上次处理的极限闪避时间戳。与玩家值不同时为新效果重设起点。
    private float m_seenPerfectDodgeTime = float.NegativeInfinity;
    // 当前极限闪避构图偏移的权重，用于高度和 FOV。
    private float m_perfectDodgeBlend;
    // 新一次效果开始时保存的权重，连续触发时从这个接上。
    private float m_perfectDodgeStartBlend;
    // 运行时创建的全局暗角 Volume，逐帧修改其权重。
    private Volume m_perfectDodgeVolume;
    // Volume 使用的运行时配置，包含暗角组件，销毁时一并释放。
    private VolumeProfile m_perfectDodgeProfile;

    // 当前普攻构图偏移。x 是肩部高度偏移，y 是距离倍率增量，z 是 FOV 增量。
    private Vector3 m_currentAttackFraming;
    // 本轮构图插值开始时的偏移。
    private Vector3 m_attackFramingStart;
    // 本轮要插值到的构图偏移。
    private Vector3 m_attackFramingTarget;
    // 这一轮构图插值已经经过多少游戏秒。
    private float m_attackFramingElapsed;
    // 这一轮构图插值的总时长。
    private float m_attackFramingDuration;
    private bool m_hadSpecialFraming;
    // 上一帧的玩家状态，用来检测是否刚进入闪反或突击。
    private EntityState<Player> m_previousAttackState;
    // 最近一次闪避攻击推近开始时的 Time.time。
    private float m_attackPushStartedAt = float.NegativeInfinity;
    // 开始新一轮推近时镜头当前已有的距离偏移，供平滑接续。
    private float m_attackPushStartOffset;
    // 当前推近量，在写入镜头时从基础距离中减掉。
    private float m_attackDistanceOffset;

    private void Awake()
    {
        if (m_player == null || virtualCamera == null)
        {
            Debug.LogError("镜头构图需要指定玩家和虚拟相机", this);
            enabled = false;
            return;
        }

        m_cameraBody = virtualCamera.GetCinemachineComponent<Cinemachine3rdPersonFollow>();
        m_composer = virtualCamera.GetCinemachineComponent<CinemachineComposer>();
        m_baseFieldOfView = virtualCamera.m_Lens.FieldOfView;
        if (m_cameraBody != null)
        {
            m_baseShoulderOffset = m_cameraBody.ShoulderOffset;
        }

        m_currentFraming = idleFraming;
        ApplyFraming();
    }

    private void LateUpdate()
    {
        var state = m_player.states.current;

        if (state is WalkStartPlayerState || state is WalkPlayerState || state is RunPlayerState)
        {
            m_useMovingFraming = true;
        }
        else if (state is IdlePlayerState idle && idle.useRelaxedFraming)
        {
            m_useMovingFraming = false;
        }
        // 基础构图的两个值分别是跟随距离和画面的竖直构图位置。
        Vector2 targetFraming = m_useMovingFraming ? movingFraming : idleFraming;
        float smoothTime = m_useMovingFraming ? movingFramingSmoothTime : idleFramingSmoothTime;

        // 近期有战斗互动时优先用战斗构图，保留更远的视野。
        if (Time.time - m_player.lastCombatHitTime < combatFramingHoldTime)
        {
            targetFraming = combatFraming;
            smoothTime = combatFramingSmoothTime;
        }
        else if (targetFraming.x < m_currentFraming.x)
        {
            smoothTime = idleFramingSmoothTime;
        }

        if (Time.deltaTime > 0f)
        {
            m_currentFraming = Vector2.SmoothDamp(
                m_currentFraming, targetFraming, ref m_framingVelocity, smoothTime);
            UpdateAttackFraming(state);
            UpdateDodgeAttackPush(state);
        }

        UpdatePerfectDodgeCamera();
        ApplyFraming();
    }

    private void OnDisable()
    {
        m_seenPerfectDodgeTime = float.NegativeInfinity;
        m_perfectDodgeBlend = m_perfectDodgeStartBlend = 0f;
        if (m_perfectDodgeVolume != null)
        {
            m_perfectDodgeVolume.weight = 0f;
        }

        if (m_baseFieldOfView > 0f && virtualCamera != null)
        {
            m_currentAttackFraming = m_attackFramingStart = m_attackFramingTarget = Vector3.zero;
            m_attackFramingElapsed = m_attackFramingDuration = 0f;
            m_hadSpecialFraming = false;
            m_attackPushStartedAt = float.NegativeInfinity;
            m_attackDistanceOffset = 0f;
            m_previousAttackState = null;
            ApplyFraming();
        }
    }

    private void OnDestroy()
    {
        if (m_perfectDodgeProfile != null)
        {
            foreach (var component in m_perfectDodgeProfile.components)
            {
                Destroy(component);
            }
            Destroy(m_perfectDodgeProfile);
        }
    }

    // 根据动作阶段调整镜头。原始 FOV 以 60° 为基准，差值叠加到 Demo 的镜头设置。
    private void UpdateAttackFraming(EntityState<Player> state)
    {
        Vector3 target = Vector3.zero;
        float duration = m_hadSpecialFraming ? 1.5f : k_AttackFramingReturnTime;
        var attack = state as NormalAttackPlayerState;
        var special = state as SpecialAttackPlayerState;
        m_hadSpecialFraming = special != null;

        if (special != null && !special.isRecovering)
        {
            bool attackPose = special.usesAttackCamera;
            target = new Vector3(attackPose ? -0.10f : special.isEnhanced ? -0.30f : -0.20f,
                0f, attackPose ? 0f : 54f - k_SourceNeutralFov);
            duration = attackPose ? 0.25f : special.isEnhanced ? 0.40f : 0.30f;
        }
        else if (attack != null && attack.attackIndex == 3)
        {
            bool secondPose = m_player.animator.CanMoveAfterAnimationTime(attack.animationState, 18 * k_AttackFrame);
            target.x = secondPose ? -0.20f : 0.15f;
            duration = secondPose ? 0.75f : 0.25f;
        }
        else if (attack != null && attack.attackIndex == 4)
        {
            bool secondPose = m_player.animator.CanMoveAfterAnimationTime(attack.animationState, 33 * k_AttackFrame);
            target = secondPose
                ? new Vector3(-0.20f, 0f, 0f)
                : new Vector3(0.15f, 0.30f, 55f - k_SourceNeutralFov);
            duration = secondPose ? 0.15f : 0.25f;
        }

        if (target != m_attackFramingTarget)
        {
            // 目标改变时从当前镜头参数重新插值，避免突跳。
            m_attackFramingStart = m_currentAttackFraming;
            m_attackFramingTarget = target;
            m_attackFramingElapsed = 0f;
            m_attackFramingDuration = duration;
        }

        if (m_attackFramingElapsed < m_attackFramingDuration)
        {
            m_attackFramingElapsed += Time.deltaTime;
            float blend = Mathf.SmoothStep(0f, 1f, m_attackFramingElapsed / m_attackFramingDuration);
            m_currentAttackFraming = Vector3.Lerp(m_attackFramingStart, m_attackFramingTarget, blend);
        }
    }

    // 进入闪反或闪避突击时短暂推近镜头，再平滑回到基础距离。
    private void UpdateDodgeAttackPush(EntityState<Player> state)
    {
        bool isDodgeAttack = state is DodgeCounterPlayerState || state is DodgeRushPlayerState;

        if (isDodgeAttack && state != m_previousAttackState)
        {
            m_attackPushStartedAt = Time.time;
            m_attackPushStartOffset = m_attackDistanceOffset;
        }

        m_previousAttackState = state;

        float elapsed = Time.time - m_attackPushStartedAt;
        m_attackDistanceOffset = elapsed < attackPushTime
            ? Mathf.SmoothStep(m_attackPushStartOffset, attackPushDistance, elapsed / attackPushTime)
            : Mathf.SmoothStep(attackPushDistance, 0f, (elapsed - attackPushTime) / attackReturnTime);
    }

    private void UpdatePerfectDodgeCamera()
    {
        if (m_seenPerfectDodgeTime != m_player.lastPerfectDodgeTime)
        {
            m_seenPerfectDodgeTime = m_player.lastPerfectDodgeTime;
            m_perfectDodgeStartBlend = m_perfectDodgeBlend;
        }

        // 极限闪避反馈按真实时间推进，暗角和镜头构图各有一套出入节奏。
        float elapsed = GameSession.FeedbackTime - m_seenPerfectDodgeTime;
        m_perfectDodgeBlend = elapsed < k_PerfectDodgeCameraIn
            ? Mathf.SmoothStep(m_perfectDodgeStartBlend, 1f, elapsed / k_PerfectDodgeCameraIn)
            : 1f - k_PerfectDodgeReturn.Evaluate(Mathf.Clamp01((elapsed - k_PerfectDodgeCameraIn) / k_PerfectDodgeCameraOut));

        float vignetteBlend = elapsed < k_PerfectDodgeVignetteIn
            ? Mathf.SmoothStep(0f, 1f, elapsed / k_PerfectDodgeVignetteIn)
            : Mathf.SmoothStep(1f, 0f, (elapsed - k_PerfectDodgeVignetteIn) / k_PerfectDodgeVignetteOut);
        // 第一次用到暗角时创建运行时 Volume，后续只更新权重。
        if (m_perfectDodgeVolume == null && vignetteBlend > 0f && perfectDodgeVignetteIntensity > 0f)
        {
            var effect = new GameObject("Perfect Dodge Vignette") { hideFlags = HideFlags.HideAndDontSave };
            effect.transform.SetParent(transform, false);
            m_perfectDodgeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            m_perfectDodgeProfile.hideFlags = HideFlags.HideAndDontSave;
            m_perfectDodgeProfile.Add<Vignette>().intensity.Override(perfectDodgeVignetteIntensity);
            m_perfectDodgeVolume = effect.AddComponent<Volume>();
            m_perfectDodgeVolume.isGlobal = true;
            m_perfectDodgeVolume.priority = 100f;
            m_perfectDodgeVolume.sharedProfile = m_perfectDodgeProfile;
        }

        if (m_perfectDodgeVolume != null)
        {
            m_perfectDodgeVolume.weight = vignetteBlend;
        }
    }

    // 将基础构图和各类偏移合成，写到 Cinemachine 的跟随、镜头和构图组件。
    private void ApplyFraming()
    {
        if (m_cameraBody != null)
        {
            m_cameraBody.ShoulderOffset = m_baseShoulderOffset +
                Vector3.up * (m_currentAttackFraming.x + k_PerfectDodgeCameraY * m_perfectDodgeBlend);
            m_cameraBody.CameraDistance = Mathf.Max(0f,
                m_currentFraming.x * (1f + m_currentAttackFraming.y) - m_attackDistanceOffset);
        }

        var lens = virtualCamera.m_Lens;
        lens.FieldOfView = m_baseFieldOfView + m_currentAttackFraming.z + perfectDodgeFovOffset * m_perfectDodgeBlend;
        virtualCamera.m_Lens = lens;

        if (m_composer != null)
        {
            m_composer.m_ScreenY = m_currentFraming.y;
        }
    }
}
