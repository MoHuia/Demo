using System;
using System.Collections.Generic;
using UnityEngine;

// 非泛型基类集中保存切换事件。
public abstract class EntityStateManager : MonoBehaviour
{
    // 同一角色状态机的进入、退出和切换通知，Animator 等组件从这里订阅。
    public EntityStateManagerEvents events = new EntityStateManagerEvents();
}

// 玩家和敌人共用的状态管理流程，具体角色各自通过 GetStateList 注册状态。
public abstract class EntityStateManager<T> : EntityStateManager
    where T : Entity<T>
{
    // 列表提供稳定的顺序和索引，字典按具体类型查找实例。
    protected List<EntityState<T>> m_list = new List<EntityState<T>>();

    // 按具体 C# 类型保存状态实例，让 Change<TState>() 能直接找到它。
    protected Dictionary<Type, EntityState<T>> m_states = new Dictionary<Type, EntityState<T>>();

    // 这台状态机所控制的角色，传给每个状态的进入、更新和退出方法。
    public T entity { get; protected set; }

    // 当前正在运行的状态，Step 会更新这个实例。
    public EntityState<T> current { get; protected set; }

    // 上一次退出的状态，供新状态判断从哪个动作进来或读取旧动作的数据。
    public EntityState<T> last { get; protected set; }

    // 当前状态在注册列表里的位置，会送给 Animator。
    public int index => m_list.IndexOf(current);

    // 上一状态的列表位置。尚无上一状态时 IndexOf 返回 -1。
    public int lastIndex => m_list.IndexOf(last);

    protected abstract List<EntityState<T>> GetStateList();

    public virtual void Initialize(T owner)
    {
        if (owner == null)
        {
            throw new ArgumentNullException(nameof(owner));
        }

        entity = owner;
        current = null;
        last = null;

        m_states.Clear();
        m_list = GetStateList();

        if (m_list == null || m_list.Count == 0)
        {
            throw new InvalidOperationException("状态列表不能为空");
        }

        // 每种状态只注册一次，后续切换反复使用同一个实例。
        foreach (var state in m_list)
        {
            if (state == null)
            {
                throw new InvalidOperationException("状态列表中存在空状态");
            }

            var type = state.GetType();

            if (m_states.ContainsKey(type))
            {
                throw new InvalidOperationException("状态列表中存在重复类型");
            }

            m_states.Add(type, state);
        }

        // 注册列表的第一项就是初始状态。
        Change(m_list[0]);
    }

    public virtual void Change(int to)
    {
        if (to >= 0 && to < m_list.Count)
        {
            Change(m_list[to]);
        }
    }

    public virtual void Change<TState>() where TState : EntityState<T>
    {
        var type = typeof(TState);

        if (!m_states.TryGetValue(type, out var next))
        {
            Debug.LogError($"没有注册状态 {type.Name}", this);
            return;
        }

        Change(next);
    }

    public virtual void Change(EntityState<T> to, bool restart = false)
    {
        if (to == null || Time.timeScale <= 0f)
        {
            return;
        }

        if (current == to && !restart)
        {
            return;
        }

        // 先退出旧状态并保存成 last。新状态的 OnEnter 能读取它，继承必要的上下文。
        if (current != null)
        {
            current.Exit(entity);
            events.onExit.Invoke(current.GetType());
            last = current;
        }

        current = to;

        current.Enter(entity);
        events.onEnter.Invoke(current.GetType());

        // 等新状态初始化后再通知动画等监听者，这时已经能读到新状态的数据。
        events.onChange.Invoke();
    }

    // 显式重新执行当前状态的退出和进入，用于连续闪避、同类受击等。
    public void RestartCurrent()
    {
        Change(current, restart: true);
    }

    public virtual void Step()
    {
        if (current != null && Time.timeScale > 0f)
        {
            current.Step(entity);
        }
    }

    public virtual bool IsCurrentOfType(Type type)
    {
        return current != null && current.GetType() == type;
    }
}
