using UnityEngine;

// 普通 C# 状态对象，由管理器推进。泛型 T 让玩家状态直接拿到 Player，敌人状态直接拿到 Enemy。
public abstract class EntityState<T> where T : Entity<T>
{
    // 进入这次状态后累计的游戏秒数。状态未推进时不累加，重进状态时归零。
    public float timeSinceEntered { get; private set; }

    // 状态实例会复用，每次重新进入先清零时长，再执行具体状态的初始化。
    public void Enter(T entity)
    {
        timeSinceEntered = 0f;
        OnEnter(entity);
    }

    public void Exit(T entity) => OnExit(entity);

    // 先增加状态时长，再由具体动作判断输入、动画或切换条件。
    public void Step(T entity)
    {
        timeSinceEntered += Time.deltaTime;
        OnStep(entity);
    }

    protected abstract void OnEnter(T entity);
    protected abstract void OnExit(T entity);
    protected abstract void OnStep(T entity);
}
