using System.Collections.Generic;

// 注册敌人可用的状态，列表第一项是初始待机，其余切换流程由泛型基类负责。
public class EnemyStateManager : EntityStateManager<Enemy>
{
    protected override List<EntityState<Enemy>> GetStateList()
    {
        return new List<EntityState<Enemy>>
        {
            new IdleEnemyState(),
            new HurtEnemyState(),
            new DeadEnemyState(),
            new AttackEnemyState(),
            new ChaseEnemyState()
        };
    }
}
