/// <summary>
/// 调用者显式传入自己的时间轴，不能把状态时间和全局游戏时间混用
/// </summary>
public struct BufferedInputRequest
{
    private float m_expiresAt;
    private bool m_hasRequest;

    public bool IsPending(float now) => m_hasRequest && now < m_expiresAt;

    public void Buffer(float now, float lifetime)
    {
        m_hasRequest = true;
        m_expiresAt = now + lifetime;
    }

    public void Clear() => m_hasRequest = false;

    public void ExtendAcrossStop(float now, float deltaTime)
    {
        if (IsPending(now - deltaTime)) m_expiresAt += deltaTime;
    }
}
