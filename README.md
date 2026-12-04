# DarkWoodsHunter · 黑暗森林猎手

DarkWoodsHunter 是一个用 Unity 制作的第一人称科幻战斗原型。玩家携带两把各自装填的红、蓝手枪。普通工蜂的颜色决定哪把枪能打穿它，面对来弹时则要判断该举盾、侧移，还是提前把威胁击落。举盾、冲刺和跳跃共用体力，换枪和换弹也需要时间。清掉一波敌人后，可以查看两种弹药各自的消耗，再为下一波整理装备。

版本记录见 [开发日志](DEVLOG.md)。

## 打开项目

1. 安装 Git、Git LFS 和 Unity Hub。在 Hub 中安装 **Unity 6000.3.21f1**。项目使用 Universal Render Pipeline 17.3 和 Unity Input System。
2. 使用下面的命令克隆项目并取回美术和音频文件。

   ```sh
   git lfs install
   git clone --branch main --single-branch https://github.com/YeagerYuan/DarkWoodsHunter.git DarkWoodsHunter-Unity
   cd DarkWoodsHunter-Unity
   git lfs pull
   ```
3. 在 Unity Hub 的 **Projects → Add → Add project from disk** 选择含有 `Assets`、`Packages`、`ProjectSettings` 的目录。首次打开时，等待 Package Manager 下载依赖、编辑器完成导入和编译。
4. 在 Project 窗口打开 `Assets/DarkWoods/Game/Scenes/Gym_FlatGround.unity`，点击 **Play**，再点击 Game 窗口即可控制角色。想查看其他战斗场景，可按 **I**，进入「关卡与刷怪」选择关卡。

## 第一次交战

在开阔平地遇到工蜂时，先看它当前的颜色。用同色手枪射击，命中头部光点会造成额外伤害。异色射击会被工蜂弹开，并触发它的换色过程。两把枪的弹匣独立，切枪后要等掏枪动作完成才能开火。

| 来袭方式 | 应对方法 |
| --- | --- |
| 直线弹 | 横移离开弹道，或朝向来弹按住右键，用正面护盾挡下。 |
| 空中追踪弹 | 用障碍物截断追击，同色射击也能击落它。正面格挡消耗的体力比直线弹更多。 |
| 地面机械鼠 | 它会贴地追击。拉开距离，用同色手枪击落，机械鼠可穿过护盾。 |
| 领域冲击 | 看清预警颜色，及时换枪、面向发射源举起同色盾，并留足体力。叹息之塔的共鸣会锁定高度，可借浮台换层躲避。 |

## 键鼠操作

下表对应开阔平地、白盒和首领关卡的默认绑定。

| 操作 | 按键 |
| --- | --- |
| 移动、观察 | W / A / S / D，移动鼠标 |
| 冲刺、下蹲、跳跃 | 按住左 Shift、按住左 Ctrl、空格 |
| 红枪、蓝枪、战斗刀 | 1、2、3（默认装备顺序） |
| 开火或挥刀、举盾 | 左键，按住右键 |
| 换弹、拾取或补给 | R、E |
| 整理背包 | B，左键拖动物品，右键旋转急救包 |
| 使用道具 | 按住 Tab，向目标道具移动鼠标，松开 Tab 使用。右键可取消选择。 |
| 游戏内调试与灵敏度 | I，进入「玩家与枪感」调整视角灵敏度 |
| 重新挑战当前关卡 | P |

## 装备与体力

背包界面分别显示武器槽、装备区和背包仓储区。按 **R** 只会消耗装备区里的同色备弹。靠近弹药桌按 **E** 补给后，可以按 **B** 查看「弹匣 / 装备区备弹 / 背包备弹」，将仓储区里的弹药拖到装备区。急救包同样需要放进装备区，才会出现在 Tab 轮盘中。

默认弹匣容量为 24 发。体力上限为 100，地面冲刺每秒消耗 12，跳跃消耗 20。正面举盾的默认覆盖角为 120°，格挡直线弹和追踪弹分别消耗 15 和 25 点体力。举盾会降低移速，耗尽体力还会带来短暂的破盾时间。这些数值可以在编辑器中调整。

## 场景导览

战斗场景位于 `Assets/DarkWoods/Game/Scenes/`。

| 场景 | 可体验的内容 |
| --- | --- |
| `Gym_FlatGround`、`Gym_Columns`、`Gym_Verticality` | 在开阔平地、立柱掩体和垂直高台三种地形里练习交战与走位。 |
| `Lvl_PolarityWhitebox` | 用受控的靶标组合观察颜色判定、命中反馈和护盾表现。 |
| `Trial_LamentStone`、`Boss_PillarOfLament` | 观察发射前的预警，处理地面与空中威胁，寻找核心暴露后的射击角度。 |
| `Boss_LamentTower`、`Boss_LamentTower_Resonance` | 沿弹射浮台换层，在多圈眼睛中找出有效核心，应对分阶段的共鸣冲击。 |
| `Boss_QueenBee` | 蜂王召唤工蜂护卫。清空护卫会让蜂王短暂暴露核心。 |
| `Lvl_ClassicRange`、`Lvl_FirstPerson`、`Lvl_Horror`、`Lvl_Shooter` | 查看经典靶场、基础第一人称移动、手电探索和射击示例。各示例使用自己的场景规则。 |

## 制作自己的战斗关卡

1. 停止播放，在菜单中打开 **工具 → 极性关卡编辑器**。选择「关卡与波次 → 新建空白战斗关卡」，输入名称并保存。新场景会带有地面、主光和玩家入口，并登记到关卡列表。
2. 点击「添加怪物出生点」并在 Scene 视图中摆放。点击「添加波次」，在关卡规则的「波次 → 怪物清单」中指定每一波的怪物原型与数量。也可以通过「放置普通怪物与首领」指定遭遇地点和出现波次。
3. 按需放置弹药桌、急救包和弹射浮台。浮台支持「同层落点」与「换层落点」，可把目标浮台拖入相应字段。站上对应箭头区域就会弹向目标。
4. 点击 **保存当前关卡与数值**，进入 Play 测试。**工具 → 极性怪物编辑器** 可新建怪物原型、设置攻击权重和冷却。**工具 → 极性玩家编辑器** 可调整移动、体力、换弹和武器参数，也可为当前关卡创建独立的玩家数值。

## 项目结构

| Unity 项目内路径 | 用途 |
| --- | --- |
| `Assets/DarkWoods/Runtime/` | 玩家、敌人、弹体、背包、HUD、战斗反馈与波次逻辑 |
| `Assets/DarkWoods/Editor/` | 中文关卡、怪物与玩家编辑工具 |
| `Assets/DarkWoods/Game/Data/` | 玩家数值、怪物原型与阶段配置 |
| `Assets/DarkWoods/Game/Prefabs/`、`Game/Meshes/`、`Game/Materials/` | 角色、装备、场景物件及其网格和材质（均位于 `Assets/DarkWoods/` 下） |
| `Assets/DarkWoods/Game/Resources/` | 默认输入绑定 `DarkWoodsControls.inputactions` 与战斗界面资源 |
| `Packages/`、`ProjectSettings/` | 包依赖、编辑器版本、渲染与构建配置 |
