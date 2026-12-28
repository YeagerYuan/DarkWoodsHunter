# 灰潮港 · 场景、驾驶与交通

[返回项目约定](../AGENTS.md) · 文中的资源路径相对工程根目录。本机复测目录可能未纳入版本控制。

## 先核对道路断面

[主场景](../Assets/DarkWoods/Game/Scenes/灰潮港.unity) 为 `Assets/DarkWoods/Game/Scenes/灰潮港.unity`。当前双向车道数、车道宽度和人行道宽度见 [HarbourRoadSettings.asset](../Assets/DarkWoods/OpenWorld/Resources/HarbourRoadSettings.asset) 的 `applied`。`previous` 仅供回退。入口和车辆坐标从场景读取。支路保留原宽。

- 道路编辑入口「工具 → 关卡编辑器 → 关卡与主门 → 城市道路」。HarbourAvenueBuilder 从六车道 BW3 原始几何经 BreakwaterImporter、AvenueGeometry 生成沿街网格、路缘、标线、碰撞与 LOD。需保留对应 .bwmesh.meta 内的参数与原点，勿用旧 Blender 导出覆盖。OpenWorld/Resources/HarbourRoadSettings.asset 保存当前和上次断面，改动请通过编辑器应用，保持路网与烘焙数据一致。东向沿 X、宽度沿 Z，北向相反。HarbourGrid 是地图、车流、导航与街区编辑器的共同尺度来源。自动烘焙导航、遮挡和 1440 × 1580 底图，地图总图快照见本机 美术素材/灰潮港十车道。

## 交通中枢怪

- 独立战斗关使用 [PortArt 预制体](../Assets/DarkWoods/Game/Resources/PortArt)。T20 的四向红黄绿灯以原战斗判定为准。底部转子独立运动，立交固定在机体上，保留原发射位置与伤害判定。
- B03、B04 为红蓝重装自行车，C03、C04 为红蓝拦截车。自选外观优先。车轮按位移滚动，前叉、曲柄、脚踏和链条联动。双门只在独立展示时开合，播放模式可在空展台调用 [NexusVehicleRig](../Assets/DarkWoods/Runtime/NexusVehicleRig.cs) 的 CreateDoorPreview，再调用 PlayDoorPreview 或 SetDoors，不接入战斗碰撞。
- 从 Blender 更新时保留同名 FBX 与装配 JSON，装配脚本为 `PortArtBuilder.Run()`。原始模型、分件三视图和还原脚本见本机 美术素材/122002机械装配。

- 灰潮港为自由探索关，保留地图、普通任务、可驾驶车辆与街区。场景移除交通中枢怪，不启动红蓝巡航车怪，波次热键和调试菜单不在这里生成敌人。
- 「工具 → 关卡编辑器 → 关卡与主门」的「交通中枢 · 首领战」会直接在[修普诺斯港](HypnosPort.md)内传送至西南角 4 区并开战。[独立交通中枢](../../Assets/DarkWoods/Game/Scenes/交通中枢.unity)和旧的「交通中心」仍单独保留。
- 新关直接保存中央路口、D4 / D5 / E4 / E5 街区及简化远景，沿用原工程的网格、材质和首领预制体，不加载整座城市。两关物体摆放可分别编辑，修改共享资源会影响两关。调整大道断面后要在战斗关复核玩家入口、四角路缘碰撞、过街标线和车流。
- 赫尔墨斯的首个安全区为西南 4 区，第一趟沿西侧斑马线去西北 1 区，随后按 1 → 2 → 3 → 4 顺时针轮转。港区正常走入路口时玩家留在原地，首次黄灯预留走到 4 区的时间。独立关开战和工具直达首领战会把玩家放在 4 区，面向 1 区。第一阶段仅在绿灯的本轮斑马线上用红枪攻击亮红灯，离开路线或到岸即关闭。越界白弹走通用追踪逻辑。
- 赫尔墨斯的信号灯和安全区在黄灯前同步闪烁。黄灯期间仍能赶到本轮目的地，转红时才判定轰炸。首次准备和破盾后的恢复没有待结算的过街。第一次实际受伤时播放受击特效，Sonny 提醒玩家在闪灯时进入安全区。
- 所有阶段都能提前按住同色枪盾弹开战斗车辆。接触扣体力，体力耗尽会破盾。远望右键开镜，不能弹车。城市日常巡航车保持避让。
- 第二、三阶段中枢升空，护罩免疫枪刀。车道不再显示碰撞双箭头和车辆倒计时，保留过街导航与信号灯计时。车辆水平行进方向的反向须指向中枢，弹飞抵达后才计数，换灯保留进度。第三阶段车流更快更密，每轮刷新两种自行车。自行车没有独立核心。
- 破盾后中枢下落，清场并停止轰炸和射击，四面红灯持续开放。玩家可从任何位置用红枪瞄准任一红灯。限时结束或转阶段后从随机相邻安全区恢复，重新展开护罩。阶段生命逐段结算。
- 在「工具 → 怪物编辑器 → 交通中枢怪」编辑[交通中枢怪配置](../Assets/DarkWoods/Game/Data/交通中枢怪.asset)。可调击破所需车辆、反弹容许夹角、体力消耗、瘫痪秒数、预警、车流和增援。运行逻辑在 Runtime/TrafficNexus、TrafficNexus.Hazards、TrafficNexus.Shield 与 Hunter.Nexus。

## 街区加载与独立港区

从「自建关卡」进入[修普诺斯港](HypnosPort.md)可以游玩有固定首领顺序、颜色机关与捷径的独立关卡。灰潮港仍使用原来的 64 个开放世界街区。两张地图有各自的出生点、任务及加载逻辑。

灰潮港从出生街区开始，按距离逐块加载。每个街区保留远景、物理、导航与已改变的物体状态。近处恢复详细网格，离开后按预算换回远景。没有可用远景或不兼容的物体保留原网格。不再对整座城市做运行时静态合批，避免一次性复制大量网格。要调整正常及低内存预算、切换距离、回收批量与恢复条件，请看 [HarbourWorld.Streaming.cs](../Assets/DarkWoods/OpenWorld/HarbourWorld.Streaming.cs)。

在 Windows 上，加载器同时检查可用物理内存和系统可提交余量。如果出现暂缓加载的提示，已进入的街区仍保留。关闭无关的大内存应用后，余量恢复会自动继续。使用`HarbourBudgetTest.Run()`可从编辑器重复遍历测试，报告保存在 `Library/HarbourBudgetTest/run.txt`。区分 Unity 分配量、编辑器进程私有内存、系统剩余提交空间和资源回收次数，四者含义不同。

## 灰潮港开放世界系统（64 街区 / 地图任务 / 道路自动导航 / 特殊区域）· 2026-12-14

- **64 街区子场景架构**（代码位于 `Assets/DarkWoods/OpenWorld/`）：灰潮港按 80m 道路网格拆分为 64 个独立子场景（`Assets/DarkWoods/Game/Scenes/灰潮港/街区/街区_A1.unity`..`H8.unity`），拆分后的网格资源位于 `Assets/DarkWoods/Breakwater/Regions/R_*.bwmesh`，目录资产为 `Assets/DarkWoods/OpenWorld/灰潮港区域目录.asset`。主场景保留道路、海岸线、光照/水体/反射、载具、空气墙（「城市边界 · 空气墙」）与 `HarbourWorld` 装载器；运行时由 `HarbourWorld` 分批加载，并按距离管理近景网格（所有 64 街区与关联 Boss 场景已登记在 `EditorBuildSettings`）。拆分前主场景备份位于 `美术素材/灰潮港区域拆分前备份/`。
- **区域编辑器与 ProBuilder 流程**：菜单「工具 → 关卡编辑器 → 关卡与主门 → 灰潮港街区」（`HarbourRegionWindow`）提供 8×8 二维街区图，支持单街区聚焦编辑、从此街区直接 Play 测试（通过 `SessionState` `HarbourWorld.TestRegionKey` / `TestOnlyKey`）、建筑一键转 `ProBuilderMesh`、新建白盒建筑以及「统一灰潮港写实美术处理」（不改变 Transform 位置，写入 `盐蚀混凝土与烤漆` 与顶点色材质 ID）。跨街区大型设施（北部城轨 `A6..H6`、工地塔吊 `C5`、闸体检修悬线 `D4/D5/E5`）共 12 个街区自动标记为 `禁止特殊区域`。
- **可破坏街道小物件**：`HarbourBreakable` + `BreakableDirector` 覆盖 4 类小物件（路灯/杆件、防撞柱/护栏、长椅/垃圾桶/单车架、街区小杂物，共 1,228+ 个），可被载具撞飞或子弹/刀打飞，约 8 秒后下沉消失、重进关卡恢复。
- **二维地图、任务与自动导航**：按 `M` 键开关 `HarbourMapUI`（步行/驾驶通用，底图由`HarbourMapBaker`生成至 `Resources/HarbourMap.png`），支持尼尔风格红色（首领）/黄色（一般任务）圆圈、点击查看与追踪、HUD 方向距离提示与抵达横幅。驾车时点击地图马路启动 `TideCarAutopilot`（`HarbourRoadGraph` 9×9 路网 A* + 靠右车道 + 弯道圆角，限速 50 km/h，障碍避让/刹停，按 `WASD` 或 `Space` 立即切回手动）。
- **特殊区域无缝切换**由 `SpecialZoneDefinition`、`SpecialZoneEntrance` 和 `SpecialZoneSession` 管理。[默认配置](../../Assets/DarkWoods/Game/Data/OpenWorld/SpecialZoneS/)与入口预制体仍可在区域编辑器中自行选址放置，原示例 `E4` 已恢复为街区建筑。步入入口后播放环绕镜头与标题过场，同时后台加载战斗场景。击败首领或在暂停菜单选择「系统控制 → 重新挑战」撤出后，保留 `FieldPack` 背包与生命值返回灰潮港入口。
- **2026-12-14 的 LOD、遮挡与性能复测记录**：`HarbourQualityAudit.cs`清除全部错位简模、按真实 56.5° FOV 校准 4,418 组 `LODGroup`（零错位、零过近剔除）、校验 9×9 道路碰撞连续性 100%、保持 `BreakwaterImporter` 区域网格可读以支持联合 65 场景烘焙 **1.70 MB `OcclusionCullingData.asset`** 与 `NavMeshSurface`，当时使用了运行期静态合批，现已由上述街区加载机制取代。区域编辑器打开单街区时始终保持 `灰潮港.unity` 为 `ActiveScene`，确保原天空盒与雾效渲染不受影响。
- **红蓝交通车怪物（历史功能，当前灰潮港不自动生成）**：`TrafficCarMonster` + `TrafficCarDirector` + `Assets/DarkWoods/OpenWorld/Resources/TrafficCarConfig.asset`。基于 `潮汐09.prefab` 替换 `潮汐蓝` 车漆为红/蓝涂装，默认全城巡航 16 辆（红 8 蓝 8），靠右行驶且礼让玩家不攻击；仅受同色子弹伤害（120 HP），受击后惊慌加速逃窜，打爆后爆炸并按 `TrafficCarConfig` 可自由配置的掉落表生成 `[E]` 可拾取地面物资。

## 灰潮港 · 2026-12-12

- 独立关卡 `Assets/DarkWoods/Game/Scenes/灰潮港.unity` 使用原 FPS 玩家和 HUD，默认自由探索，构建顺序查 `ProjectSettings/EditorBuildSettings.asset`。不要用旧交通中心装配工具重建灰潮港。旧路口脚本已限制自动初始化条件，并修正获取碰撞组件时对 Unity 空对象的判断。
- `Assets/DarkWoods/Breakwater` 内的自定义导入器负责读取 BW3 分区几何。保留 .bwmesh 与 .meta，保留 Art_交通中心 里的共享材质和贴图。移动静态环境后需重烘焙场景 NavMeshSurface 及 Occlusion Culling。`HarbourTour` 脚本保留导览与通行检查，可定位 14 处并检查 22 个目标。
- Blender 母版保留在 `D:/blenderWorks/Breakwater09/Breakwater09.blend`。本机同机位对照、实拍、验证脚本和结果存放在 `美术素材/灰潮港Unity验证`。完整生成方法只用于隔离副本，会重写同名场景。

## 灰潮港载具 · 2026-12-12

- 载具系统位于 `Assets/DarkWoods/Vehicles`，`Hunter` 和 `HunterHUD` 通过分部类切换驾驶输入及仪表。独立预制体在 `Assets/DarkWoods/Game/Prefabs/潮汐09.prefab`。灰潮港中央路口、B1 车库和货运码头各有一辆，街景车仍为场景模型。关卡作者可从「GameObject → 关卡 → 可驾驶载具  潮汐 09」摆放。
- F 靠近任一侧门上车或停车下车，G 步行时调度已有车辆。W、S 控制驱动和制动，停稳继续按 S 倒车，A、D 转向，空格手刹。C 切换座舱，鼠标环视，按住右键回看，L 近光灯，H 喇叭，长按 R 脱困。驾驶和步行都已取消 `P` 重开，可在暂停菜单选择「系统控制 → 重新挑战」。上下车保留玩家物品与生命。驾驶优先于常规战斗控制，普通场景未放置车辆时沿用步行逻辑。
- 驾驶速度、转向、制动、相机及坠落复位高度由预制体上的 TideCar 配置。移植到其他关卡时将复位高度设在最低路面以下。播放初始灰潮港后用`RoadTrial.Run()`复测，期间会接管输入并移动角色和载具。现场记录见本机 `美术素材/载具验证`。

街区材质、遮光和重新导出限制见 [灰潮港美术](HarbourArt.md)。

## 屋顶检修线

此处「修普诺斯港」是灰潮港攀爬编辑菜单的旧称。独立场景[修普诺斯港](HypnosPort.md)有自己的关卡结构。主场景播放时载入 `Game/Resources/HarbourClimbs.prefab` 和 `HarbourClimbsAnnex.prefab`。在 Project 窗口双击对应预制体即可编辑路线。按街区和楼栋分组，每段是一个 ProBuilder 网格。整段移动时碰撞会跟随，改面后要同步该段的 Box Collider。位置见[攀爬起点表](Climbs.md)。

只在港区应用重摔规则。高度达到[玩家全局数值](../Assets/DarkWoods/Game/Data/玩家全局数值.asset)的「港区重摔高度」时保留一点生命。普通跳跃、其他地图及其专用死亡触发区维持各自规则。
