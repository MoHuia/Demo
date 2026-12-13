// 敌人状态的共同基类，通过泛型继承让具体状态方法直接收到 Enemy。
public abstract class EnemyState : EntityState<Enemy>
{
}
