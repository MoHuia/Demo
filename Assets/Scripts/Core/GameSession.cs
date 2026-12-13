using System;
using UnityEngine;

// 训练场共用的操作上下文，只管理暂停、光标、玩法输入和反馈时间
[DefaultExecutionOrder(-400)]
[DisallowMultipleComponent]
public sealed class GameSession : MonoBehaviour
{
    [SerializeField] private Player player;
    [SerializeField] private PlayerInputManager gameplayInput;

    private readonly PauseOwnership m_pauses = new PauseOwnership();
    private readonly FeedbackClock m_feedbackClock = new FeedbackClock();
    private float m_previousTimeScale;
    private CursorLockMode m_previousCursorLock;
    private bool m_previousCursorVisible;
    private bool m_previousInputBlocked;
    private static float s_feedbackOffset;

    public static GameSession Current { get; private set; }
    public static bool IsPaused => Current != null && Current.m_pauses.IsPaused;
    public static float FeedbackTime => Current != null ? Current.m_feedbackClock.Time : Time.unscaledTime - s_feedbackOffset;
    public static float FeedbackDeltaTime => Current != null ? Current.m_feedbackClock.DeltaTime : Time.unscaledDeltaTime;
    public int PauseCount => m_pauses.Count;
    public event Action Ending;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Current = null;
        s_feedbackOffset = 0f;
    }

    private void OnEnable()
    {
        if (Current != null && Current != this)
        {
            Debug.LogError("同一训练场只能启用一个 GameSession", this);
            enabled = false;
            return;
        }

        m_feedbackClock.Synchronize(FeedbackTime);
        Current = this;
        m_pauses.Changed += ApplyPause;
    }

    private void Update() => m_feedbackClock.Advance(Time.unscaledDeltaTime, m_pauses.IsPaused);

    public IDisposable AcquireMenu()
    {
        if (!isActiveAndEnabled || gameplayInput == null)
            throw new InvalidOperationException("GameSession 未就绪或没有绑定玩法输入");

        return m_pauses.Acquire();
    }

    private void ApplyPause(bool paused)
    {
        if (paused)
        {
            m_previousTimeScale = Time.timeScale;
            m_previousCursorLock = Cursor.lockState;
            m_previousCursorVisible = Cursor.visible;
            m_previousInputBlocked = gameplayInput.GameplayInputBlocked;
            player?.ClearTransientInputRequests();
            player?.StopMoving();
            gameplayInput.SetGameplayInputBlocked(true);
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            Time.timeScale = m_previousTimeScale;
            Cursor.lockState = m_previousCursorLock;
            Cursor.visible = m_previousCursorVisible;
            if (gameplayInput != null) gameplayInput.SetGameplayInputBlocked(m_previousInputBlocked);
        }
    }

    private void OnDisable()
    {
        if (Current != this) return;
        try { Ending?.Invoke(); }
        finally
        {
            m_pauses.Clear();
            m_pauses.Changed -= ApplyPause;
            s_feedbackOffset = Time.unscaledTime - m_feedbackClock.Time;
            Current = null;
        }
    }
}
