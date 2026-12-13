// 敌人非攻击期间的基础受击状态，受击动画播完后回待机重新判断追击。
public class HurtEnemyState : EnemyState
{
    protected override void OnEnter(Enemy enemy) { }
    protected override void OnExit(Enemy enemy) { }

    protected override void OnStep(Enemy enemy)
    {
        if (enemy.animator.IsHitFinished())
        {
            enemy.states.Change<IdleEnemyState>();
        }
    }
}
