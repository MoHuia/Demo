// 玩家状态基类，提供无敌查询与多个动作共用的短时攻击缓冲
public abstract class PlayerState : EntityState<Player>
{
    // 默认可受击，闪避等子状态会按自己的无敌窗口重写
    public virtual bool isInvulnerable => false;

    // 本状态允许消费这次攻击请求的截止时刻，使用 timeSinceEntered 的时间轴
    private BufferedInputRequest m_attackRequest;

    protected void ResetAttackBuffer()
    {
        m_attackRequest.Clear();
    }

    internal void ClearTransientRequests() => ResetAttackBuffer();

    // 可以提前记下攻击键，动作允许取消后，凭有效的缓冲请求或获准的长按进入普攻
    protected bool TryCancelIntoAttack(Player player, bool canCancel, bool allowHeldAttack = false)
    {
        if (player.inputs.GetAttackDown())
        {
            m_attackRequest.Buffer(timeSinceEntered, player.stats.attackBufferTime);
        }

        if (!canCancel || (!m_attackRequest.IsPending(timeSinceEntered) &&
                           !(allowHeldAttack && player.inputs.IsAttackHeld)))
        {
            return false;
        }

        ResetAttackBuffer();
        player.states.Change<NormalAttackPlayerState>();
        return true;
    }
}
