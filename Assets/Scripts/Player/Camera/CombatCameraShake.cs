using System;
using System.Collections.Generic;
using Cinemachine;
using UnityEngine;

/// <summary>
/// 震动包含幅度、频率、时长、方向和所用时钟
/// </summary>
[Serializable]
internal struct CombatCameraShakeSettings
{
    [Min(0f)] public float radius; // 最大位移
    [Min(0f)] public float frequency; // 频率（Hz）
    [Min(0f)] public float duration; // 持续时间（秒）
    public float verticalAngle; // 相机平面内的方向角，0° 水平，90° 竖直
    public bool ignoreTimeScale; // 忽略慢动作，菜单暂停时仍冻结
    public bool softDecayStart; // 减缓起始阶段的衰减
}

/// <summary>
/// 接收玩家震动请求，在 Cinemachine 计算完镜头后追加位置偏移
/// </summary>
[DisallowMultipleComponent]
public class CombatCameraShake : CinemachineExtension
{
    [SerializeField] private Player player;

    // 横轴为归一化时间，纵轴为剩余振幅比例
    private static readonly AnimationCurve k_Decay = new AnimationCurve(
        new Keyframe(0f, 1f, 0f, -3.075f),
        new Keyframe(1f, 0f, 0f, 0f));

    private static readonly AnimationCurve k_SoftStartDecay = new AnimationCurve(
        new Keyframe(0f, 1f, 0f, 0f),
        new Keyframe(1f, 0f, 0f, 0f));

    /// <summary>
    /// 单次震动的参数和起始时间
    /// </summary>
    private struct Shake
    {
        public CombatCameraShakeSettings settings;
        public float startedAt;
    }

    // 动作和命中反馈可能重叠，分别记录各自的起始时间
    private readonly List<Shake> m_shakes = new List<Shake>();

    protected override void OnEnable()
    {
        base.OnEnable();
        if (player != null)
        {
            player.cameraShakeRequested += Play;
        }
    }

    private void OnDisable()
    {
        if (player != null)
        {
            player.cameraShakeRequested -= Play;
        }
        m_shakes.Clear();
    }

    private void Play(CombatCameraShakeSettings settings)
    {
        if (isActiveAndEnabled && settings.radius > 0f && settings.duration > 0f)
        {
            m_shakes.Add(new Shake { settings = settings, startedAt = GetTime(settings) });
        }
    }

    /// <summary>
    /// 在 Finalize 阶段追加位置修正，保留 Cinemachine 的跟随和瞄准结果
    /// </summary>
    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam,
        CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Finalize || !Application.isPlaying || !isActiveAndEnabled)
        {
            return;
        }

        Vector3 weightedOffset = Vector3.zero;
        float totalWeight = 0f;
        for (int i = m_shakes.Count - 1; i >= 0; i--)
        {
            var shake = m_shakes[i];
            var settings = shake.settings;
            float elapsed = GetTime(settings) - shake.startedAt;
            if (elapsed >= settings.duration)
            {
                m_shakes.RemoveAt(i);
                continue;
            }

            var decay = settings.softDecayStart ? k_SoftStartDecay : k_Decay;
            float strength = settings.radius * decay.Evaluate(elapsed / settings.duration);
            float angle = settings.verticalAngle * Mathf.Deg2Rad;

            float wave = Mathf.Sin(elapsed * settings.frequency * 2f * Mathf.PI);
            // 只在相机的 XY 平面内偏移，保持景深方向的距离
            Vector3 offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * (strength * wave);

            // 前四分之一个周期逐渐提高权重，避免新的震动突然改变合成方向
            float attack = Mathf.SmoothStep(0f, 1f, elapsed * settings.frequency * 4f);
            // 按当前振幅的平方加权，突出较强的反馈
            float weight = strength * strength * attack;
            weightedOffset += offset * weight;
            totalWeight += weight;
        }

        if (totalWeight > 0f)
        {
            // 将加权平均位移转到世界坐标
            state.PositionCorrection += state.CorrectedOrientation * (weightedOffset / totalWeight);
        }
    }

    private static float GetTime(CombatCameraShakeSettings settings) =>
        settings.ignoreTimeScale ? GameSession.FeedbackTime : Time.time;
}
