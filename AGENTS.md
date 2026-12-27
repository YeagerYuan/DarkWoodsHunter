# 黑暗森林猎手 · Unity 主线

这是当前玩法和美术工程。引擎版本见 [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt)，使用 URP、Input System 和 Git LFS。同名 UE 工程保留作历史原型。

## 协作与保护范围

- 收到新的需求文档，先对照现状，把影响实现且尚未拍板的问题集中向用户确认，再修改相关部分。需求文档在 [任务需求](任务需求/)。
- `新手教程关.unity` 的布局由用户维护。`新手教程关_巨构版.unity` 已定稿并锁定，不重建。不恢复已删除的独立叙事过场。
- 当前美术方向是雾中的后末世混凝土巨构，保持写实 URP Lit。不要执行「应用全项目三渲二风格」或重新启用全屏描边。原始美术留在本机 `美术素材/`，不进 Git。
- 灰潮港禁止用旧交通中心装配器或 Blender 全量导出覆盖。保留 `.bwmesh`、`.meta`、共享材质、场景引用以及用户保存的 [OrchidFraming.asset](Assets/DarkWoods/Game/Data/OrchidFraming.asset) 取景和材质选择。完整生成仅在隔离副本使用。
- 项目顶栏入口集中在「工具」，保留关卡、玩家、怪物、道具数值编辑器和「Sonny → 声音试听与选择」。永久保存型编辑器使用中文，放置物体沿 Scene 视野中心射线贴合表面。HUD、开发者出生点弹窗和触屏按钮共用 Noto Sans CJK SC，字体走 LFS，许可见 [OFL](ThirdPartyNotices/NotoSansCJK-OFL.txt)。

- 新增道具优先复用最新版精修资产和材质。编辑器放置和游戏生成共用 [物资预制体](Assets/DarkWoods/Game/Prefabs/)，外观在编辑时可见。弹药桌使用 P15 铸造场套件，保留港区已有的 AmmoTable 与野战急救箱实例覆盖，避免重复挂模型。波次、Sonny 对话触发及街区封锁见 [修普诺斯港](任务需求/Docs/HypnosPort.md)。
- 正式场景 `修普诺斯港.unity` 沿用重构美术及 `修普诺斯港_重构/` 下的探针烘焙。剧情、重玩只进正式版。`修普诺斯港（原版）.unity` 保留在调试选关。M1 绑定正式版的记忆体电脑，宝箱独立放置。
- 怪物门的编队、数量、条件、属性和奖励统一在主门检查器配置。出生点只提供位置和朝向，次门跟随主门。「关卡编辑器 → 关卡与主门」负责定位。两张旧教程只在运行时兼容原配置，禁止通过迁移重写锁定场景。
- 巨构序章按 [Sonny01.txt](Assets/DarkWoods/Game/Resources/Sonny01.txt) 逐步推进，每次重玩都展示指定卡片，保留旧收藏。序章与港区共用 [SonnyVoiceBank.asset](Assets/DarkWoods/Game/Resources/SonnyVoiceBank.asset)。敌人标签距离在玩家全局数值的「战斗界面」调整。
- 「关卡编辑器 → 新手引导」按事件名定位并绑定本关的「位置触发点」。绑定保存在关卡规则的 SonnyRegions，替代该步默认位置判断，保留动作和视线条件。未绑定时沿用 [Sonny.asset](Assets/DarkWoods/Game/Resources/Sonny.asset) 及原有判定。只预览时不往巨构场景写入物体。

## 按改动选择资料

路径以 `Assets/DarkWoods/` 为基准。运行逻辑在 `Runtime/`，工具在 `Editor/`，关卡、数值和物资分别在 `Game/Scenes/`、`Game/Data/`、`Game/Prefabs/`。

- [战斗与关卡](任务需求/Docs/Combat.md) 涵盖武器、盾、背包、敌人、机关、角色「兰」及存档待办。白色空中追踪弹与地面机械鼠的处理不同。
- [巨构关种子库](任务需求/Docs/Svalbard.md) 记录装饰预制体、活动门与落柱绑定、急救站和分区烘焙。沿用锁定布局，移动布景后在静音副本复核接地、反射、遮挡及交互。
- [灰潮港玩法和道路](任务需求/Docs/Harbour.md) 涵盖主场景、街区、载具、导航、首领和特殊区域。道路以 `Game/Data/OpenWorld/Resources/HarbourRoadSettings.asset` 的 `applied` 为准，使用城市道路编辑器修改。
- [灰潮港美术与烘焙](任务需求/Docs/HarbourArt.md) 记录 BW3 通道、网格修订、反射、静态遮光和接地。移动静态环境后更新相关导航、遮挡与受影响的烘焙数据。
- [Orchid 第一人称](任务需求/Docs/Orchid.md) 涵盖灰潮港手枪、刀具、04 双臂与 U 键取景。F 优先交互，无交互目标时才检视刀具。保持其他场景、装备、第三人称及战斗数值不变。
- [零号摄影棚与双臂制作](Docs/Studio.md) 记录独立手模、极简面板、动画测试、05 和 06 双臂及 Blender 试镜。保留摄影棚选关入口、渲染器和共享贴图。
- 指定用 Tripo 生成游戏模型时，按 [Tripo 道具制作](Docs/Tripo.md) 用 Studio MCP 提交、跟踪并下载。普通静态道具经后台 Blender 转换，在 Unity 预览场景中制作独立预制体。复用任务编号，避免重复计费。

## 验收和记忆

代理启动的游戏测试和回放默认静音。启动 Unity 副本前用 [静音脚本](Tools/Unity/mute_test_copy.py) 关闭副本音频。保持系统音量、用户正在使用的编辑器及主工程音频配置不变。仅在用户明确要求时外放。

玩法改动尽量在相关场景做 PlayMode 复测。灰潮港 LOD 与静态标记体检先看 [HarbourQualityAudit.cs](Assets/DarkWoods/Game/Data/OpenWorld/Editor/HarbourQualityAudit.cs) 的 `InspectOnly`，它也会切换或打开场景。保护未保存工作，避免误选会改写场景的 `OptimizeAll`。

完成新功能、数值调整或待办后，将实测范围和未验证项按日期倒序写入 [DEVLOG.md](DEVLOG.md)，同步更新本文件的长期决策或对应专题，供 Codex 与 Antigravity 共用。发布说明写入开发日志，勿重写整个 README。对外用玩家熟悉的动作描述玩法。
