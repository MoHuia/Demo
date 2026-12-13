using UnityEngine;

// 在可追击范围内持续面对并靠近玩家，满足出招条件时切换攻击。
public class ChaseEnemyState : EnemyState
{
    protected override void OnEnter(Enemy enemy) { }

    protected override void OnStep(Enemy enemy)
    {
        if (!enemy.TryGetChaseDirection(out Vector3 direction))
        {
            enemy.states.Change<IdleEnemyState>();
            return;
        }

        enemy.TurnToward(direction);
        // 如果刚从一次攻击接进追击，要先走完攻击恢复时间，避免立刻出下一招。
        if (enemy.CanStartAttack(direction) &&
            (!(enemy.states.last is AttackEnemyState) || timeSinceEntered >= enemy.recovery))
        {
            enemy.states.Change<AttackEnemyState>();
            return;
        }

        enemy.AdvanceToward(direction);
    }

    protected override void OnExit(Enemy enemy) => enemy.StopMoving();
}
