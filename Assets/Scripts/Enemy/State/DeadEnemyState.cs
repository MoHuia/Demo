// 敌人的死亡终止状态。恢复可能冻结的 Animator，同时结束局部慢动作并清空待移动量。
public class DeadEnemyState : EnemyState
{
    protected override void OnEnter(Enemy enemy)
    {
        enemy.EndHitStop();
        enemy.EndPerfectDodgeSlow();

        enemy.StopMoving();
    }

    protected override void OnStep(Enemy enemy) { }

    protected override void OnExit(Enemy enemy)
    {
    }
}
