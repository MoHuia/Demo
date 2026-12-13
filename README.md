# Unity 第三人称动作 Demo

训练场里可以打出五段普攻、闪避反击和强化特殊技，也可以在战斗中打开角色页更换装备。角色面板和伤害结算读取同一份属性，关掉菜单就能试新配装。

[运行时源码](Assets/Scripts) · [招式配置](Assets/Settings/PlayerAttackSettings.asset) · [训练场场景](Assets/Scenes/TrainingGround.unity)

| 角色属性 | 背包中两件同款音擎的等级 |
| :---: | :---: |
| [![训练场角色基础页](Preview/basic.png)](Preview/basic.png) | [![独立强化后的音擎列表](Preview/inventory.png)](Preview/inventory.png) |

## 运行

1. [下载项目 ZIP](https://github.com/MoHuia/Demo/archive/refs/heads/main.zip) 并解压。使用 Git 的话，请先安装 [Git LFS](https://git-lfs.com/)，克隆后在仓库内执行 `git lfs pull`。
2. 在 Unity Hub 中添加包含 `Assets`、`Packages`、`ProjectSettings` 的目录，使用 **Unity 2022.3.62f3** 打开。工程解压后约 3.24 GB，首次导入需要联网解析包依赖。
3. 打开 `Assets/Scenes/TrainingGround.unity`，点击 **Play**，在 Game 窗口内操作。

| 按键 | 操作 |
| --- | --- |
| WASD / 方向键、鼠标移动 | 移动、转动视角 |
| 鼠标左键 | 普攻，连续点击接下一段 |
| 左 Shift / 鼠标右键 | 闪避，极限闪避后按左键反击 |
| E | 特殊技，能量达到 50 时消耗 50 点发动强化版 |
| C / B | 角色页 / 背包 |
| Esc | 菜单内逐层返回 |

## 试试同款装备的独立强化

新存档中有两件相同的橙色音擎。按 **B** 打开背包，选中其中一件，点击「查看」再「强化」。回到列表，另一件仍是 0 级。

关闭背包，按 **C** 进入「装备」，点击中央音擎槽。分别装备这两件音擎，观察攻击力变化。回到训练场后再退出并重新进入 Play，检查装备和强化等级是否保留。

## 代码入口

| 问题 | 实现 |
| --- | --- |
| 一帧跨过多个命中点怎么办？ | [普攻状态](Assets/Scripts/Player/States/Attack/NormalAttackPlayerState.cs) 按动画进度依次处理到期的命中点。触发命中停顿时保留下一个索引，恢复后接着判定。 |
| 普攻和强化特殊技如何衔接？ | [命中判定](Assets/Scripts/Player/PlayerAttackHitbox.cs) 在普攻有效命中后增加能量。[特殊技状态](Assets/Scripts/Player/States/Attack/SpecialAttackPlayerState.cs) 在起手时确定分支。 |
| 关掉装备弹窗时，为什么战斗仍然暂停？ | [GameSession](Assets/Scripts/Core/GameSession.cs) 分别记录角色页和弹窗的暂停请求，最后一个窗口关闭后才恢复时间、光标和战斗输入。 |
| 两件同款音擎如何区分？ | [EngineItem](Assets/Scripts/Inventory/EngineItem.cs) 保存每件物品的实例编号和等级，共享 [EngineData](Assets/Scripts/Player/EngineData.cs) 配置。[角色数据](Assets/Scripts/Player/CharacterRuntimeData.cs) 在换装和升级时重算属性。 |
| 进度怎样保存？ | [存档组件](Assets/Scripts/Save/SaveLessonProbe.cs) 合并连续变更，写入临时文件后替换主档。读取时先迁移旧版本并校验数据，主档缺失或数据无效时尝试备份。 |

## 素材说明

本项目用于个人学习和求职展示。玩法参考《绝区零》，角色、动画、场景、界面和音频等第三方素材的权利归原权利人所有。训练场地板着色器基于 Unity URP Lit 修改，见[随附许可](Assets/Arts/ZZZ/TrainingGround/TrainingFloor-LICENSE.md)。
