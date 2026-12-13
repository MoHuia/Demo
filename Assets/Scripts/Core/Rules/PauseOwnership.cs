using System;
using System.Collections.Generic;

/// <summary>
/// 每份占用只能释放自己，最后一份释放时才恢复会话
/// </summary>
public sealed class PauseOwnership
{
    private readonly HashSet<int> m_leases = new HashSet<int>();
    private int m_nextId;

    public bool IsPaused => m_leases.Count > 0;
    public int Count => m_leases.Count;
    public event Action<bool> Changed;

    public IDisposable Acquire()
    {
        int id = ++m_nextId;
        bool wasPaused = IsPaused;
        m_leases.Add(id);
        if (!wasPaused) Changed?.Invoke(true);
        return new Lease(this, id);
    }

    public void Clear()
    {
        if (!IsPaused) return;
        m_leases.Clear();
        Changed?.Invoke(false);
    }

    private void Release(int id)
    {
        if (m_leases.Remove(id) && !IsPaused) Changed?.Invoke(false);
    }

    private sealed class Lease : IDisposable
    {
        private PauseOwnership m_owner;
        private readonly int m_id;

        public Lease(PauseOwnership owner, int id)
        {
            m_owner = owner;
            m_id = id;
        }

        public void Dispose()
        {
            PauseOwnership owner = m_owner;
            m_owner = null;
            owner?.Release(m_id);
        }
    }
}
