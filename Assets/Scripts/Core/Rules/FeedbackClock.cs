using System;

/// <summary>
/// 菜单冻结这块表，局部命中停顿不冻结，停顿才能按时结束
/// </summary>
public sealed class FeedbackClock
{
    public float Time { get; private set; }
    public float DeltaTime { get; private set; }

    public void Synchronize(float time)
    {
        if (time < 0f || float.IsNaN(time) || float.IsInfinity(time))
            throw new ArgumentOutOfRangeException(nameof(time));
        Time = Math.Max(Time, time);
        DeltaTime = 0f;
    }

    public void Advance(float elapsed, bool paused)
    {
        if (elapsed < 0f || float.IsNaN(elapsed) || float.IsInfinity(elapsed))
            throw new ArgumentOutOfRangeException(nameof(elapsed));

        DeltaTime = paused ? 0f : elapsed;
        Time += DeltaTime;
    }
}
