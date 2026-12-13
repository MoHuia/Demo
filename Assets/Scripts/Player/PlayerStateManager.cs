using System.Collections.Generic;
using UnityEngine;

// 登记玩家可用的状态。切换和派发通知由 EntityStateManager<Player> 完成。
[RequireComponent(typeof(Player))]
public class PlayerStateManager : EntityStateManager<Player>
{
    // 第一项是初始状态，动画由状态类型映射，不依赖登记顺序
    protected override List<EntityState<Player>> GetStateList() => new List<EntityState<Player>>
    {
        new IdlePlayerState(),
        new WalkStartPlayerState(),
        new WalkPlayerState(),
        new RunPlayerState(),
        new RunEndPlayerState(),
        new DashIdlePlayerState(),
        new DashRunPlayerState(),
        new TurnBackPlayerState(),
        new NormalAttackPlayerState(),
        new NormalAttackEndPlayerState(),
        new HurtPlayerState(),
        new DodgeCounterEndPlayerState(),
        new HitFlyPlayerState(),
        new DodgeCounterPlayerState(),
        new DeadPlayerState(),
        new DodgeRushPlayerState(),
        new DodgeRushEndPlayerState(),
        new SpecialAttackPlayerState()
    };
}
