using System;
using UnityEngine;

// 把动作音效绑到动画进度，命中音效由实际伤害结算单独触发。
[RequireComponent(typeof(AudioSource))]
public sealed class CombatAttackAudio : MonoBehaviour
{
    [Serializable]
    private struct Cue
    {
        // 音效在动画时间线上的配置帧，按 60 帧每秒换算。
        [Min(0)] public int frame;
        // 该时点的默认音频。
        public AudioClip clip;
        // 可与默认音频一起随机挑选的备选版本，用于减少重复感。
        public AudioClip[] variants;
    }

    [Serializable]
    // 每条轨道对应一个 Animator 状态，分别配置动作时点和命中音效。
    private sealed class Track
    {
        // 这组音轨匹配的 Animator 完整状态名。
        public string state;
        // 按动画时点排列的动作音效。
        public Cue[] cues;
        // 由实际命中触发的音效，数组索引对应本段的命中索引。
        public AudioClip[] impacts;
    }

    // 把音效的配置帧换成动画秒数时采用的帧率。
    private const float FramesPerSecond = 60f;
    // Inspector 配好的各个动作的音轨。
    [SerializeField] private Track[] tracks = Array.Empty<Track>();
    // 实际调用 PlayOneShot 发声的 AudioSource。
    private AudioSource m_source;
    // 正在同步的模型 Animator，晚更新时从它读动作进度。
    private Animator m_animator;
    // 当前音轨期望匹配的 Animator 状态哈希。
    private int m_stateHash;
    // 当前动作使用的音轨，没配置时保持空。
    private Track m_track;
    // 当前循环内下一条等待播放的动作音效索引。
    private int m_nextCue;
    // 音效索引对应的动画循环编号，跨循环时重置索引。
    private int m_cueLoop;
    // 过渡中还需追踪的移动闪避动画哈希，0 表示没有待检查的闪避尾音。
    private int m_dodgeExitHash;
    // 从移动闪避保留到过渡期间的最后一条音效。
    private Cue m_dodgeExitCue;
    private bool m_menuPaused;

    private void Awake() => m_source = GetComponent<AudioSource>();

    internal void Begin(Animator animator, string state, int stateHash, float startTime)
    {
        m_dodgeExitHash = 0;

        // 移闪过渡到跑步或待机时，可以保留尚未触发的最后一个动作音效。
        if (m_track?.state == "Base Layer.DashRun" &&
            (state == "Base Layer.Run" || state == "Base Layer.Idle") &&
            m_nextCue == m_track.cues.Length - 1)
        {
            m_dodgeExitHash = m_stateHash;
            m_dodgeExitCue = m_track.cues[m_nextCue];
        }

        m_animator = animator;
        m_stateHash = stateHash;
        m_nextCue = 0;
        m_cueLoop = 0;
        m_track = Array.Find(tracks, track => track.state == state);
        if (m_track == null)
        {
            return;
        }

        Cue[] cues = m_track.cues;
        // 动画从中途起播时跳过已经越过的音效。
        while (m_nextCue < cues.Length && cues[m_nextCue].frame / FramesPerSecond < startTime)
        {
            m_nextCue++;
        }
    }

    internal void Clear()
    {
        m_track = null;
        m_dodgeExitHash = 0;
    }

    internal void PlayImpact(int hitIndex)
    {
        AudioClip[] impacts = m_track?.impacts;
        if (impacts != null && hitIndex >= 0 && hitIndex < impacts.Length)
        {
            PlayImpact(impacts[hitIndex]);
        }
    }

    internal void PlayImpact(AudioClip clip)
    {
        if (isActiveAndEnabled && clip != null)
        {
            m_source.PlayOneShot(clip);
        }
    }

    private void LateUpdate()
    {
        bool paused = GameSession.IsPaused;
        if (paused != m_menuPaused)
        {
            m_menuPaused = paused;
            if (paused) m_source.Pause();
            else m_source.UnPause();
        }
        if (paused) return;

        if (m_dodgeExitHash != 0)
        {
            AnimatorStateInfo outgoing = m_animator.GetCurrentAnimatorStateInfo(0);
            float outgoingTime = outgoing.normalizedTime * outgoing.length;
            if (outgoing.fullPathHash != m_dodgeExitHash)
            {
                m_dodgeExitHash = 0;
            }
            else if (!float.IsInfinity(outgoingTime) && m_dodgeExitCue.frame / FramesPerSecond <= outgoingTime)
            {
                PlayCue(m_dodgeExitCue);
                m_dodgeExitHash = 0;
            }
        }

        Cue[] cues = m_track?.cues;
        if (cues == null || cues.Length == 0)
        {
            return;
        }

        // 过渡时优先读目标动作，状态哈希匹配后才推进该音轨。
        AnimatorStateInfo state = m_animator.IsInTransition(0)
            ? m_animator.GetNextAnimatorStateInfo(0)
            : m_animator.GetCurrentAnimatorStateInfo(0);

        if (state.fullPathHash != m_stateHash || float.IsInfinity(state.length))
        {
            return;
        }

        // 进入下一轮循环时，紧接上一轮就补齐上一轮尾部，再把索引重置到新的一轮。
        int currentLoop = state.loop ? Mathf.FloorToInt(state.normalizedTime) : 0;
        if (m_cueLoop < currentLoop)
        {
            if (m_cueLoop == currentLoop - 1)
            {
                PlayCuesThrough(cues, state.length);
            }

            m_cueLoop = currentLoop;
            m_nextCue = 0;
        }

        PlayCuesThrough(cues, (state.normalizedTime - currentLoop) * state.length);
    }

    // 一帧可能跨过多个时点，用索引把到时的音效各播一次。
    private void PlayCuesThrough(Cue[] cues, float time)
    {
        while (m_nextCue < cues.Length && cues[m_nextCue].frame / FramesPerSecond <= time)
        {
            PlayCue(cues[m_nextCue++]);
        }
    }

    private void PlayCue(Cue cue)
    {
        int variant = cue.variants is { Length: > 0 }
            ? UnityEngine.Random.Range(0, cue.variants.Length + 1)
            : 0;
        m_source.PlayOneShot(variant == 0 ? cue.clip : cue.variants[variant - 1]);
    }

    private void OnDisable()
    {
        Clear();
        m_menuPaused = false;
        if (m_source != null) m_source.Stop();
    }
}
