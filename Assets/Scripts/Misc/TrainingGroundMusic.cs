using UnityEngine;

// 训练场背景音乐，依次安排开场音轨和循环音轨。
[RequireComponent(typeof(AudioSource))]
public sealed class TrainingGroundMusic : MonoBehaviour
{
    // 开场播完后接入的循环音轨播放源。
    [SerializeField] private AudioSource loopSource;
    // 组件所在物体上的开场音轨播放源。
    private AudioSource m_introSource;

    private void Awake() => m_introSource = GetComponent<AudioSource>();

    private void OnEnable()
    {
        // 用音频 DSP 时钟提前排程。开场样本数除以采样率就是接入循环前要等的时间。
        double start = AudioSettings.dspTime + 0.2;
        AudioClip intro = m_introSource.clip;
        m_introSource.PlayScheduled(start);
        loopSource.PlayScheduled(start + (double)intro.samples / intro.frequency);
    }

    private void OnDisable()
    {
        m_introSource.Stop();
        loopSource.Stop();
    }
}
