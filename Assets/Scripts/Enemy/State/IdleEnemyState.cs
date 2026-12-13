using UnityEngine;

// 有目标进入追击范围时判断距离。远了就追，近了就转向并等待攻击条件。
public class IdleEnemyState : EnemyState
{
    protected override void OnEnter(Enemy enemy)
    {
    }

    protected override void OnExit(Enemy enemy)
    {
    }

    protected override void OnStep(Enemy enemy)
    {
        if (!enemy.TryGetChaseDirection(out Vector3 direction))
        {
            return;
        }

        if (!enemy.IsInAttackRange(direction))
        {
            enemy.states.Change<ChaseEnemyState>();
            return;
        }

        enemy.TurnToward(direction);
        if (enemy.CanStartAttack(direction) &&
            (!(enemy.states.last is AttackEnemyState) || timeSinceEntered >= enemy.recovery))
        {
            enemy.states.Change<AttackEnemyState>();
        }
    }
}
