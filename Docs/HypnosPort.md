# 修普诺斯港 · 关卡与编辑指南

[打开 Unity 场景](../Assets/DarkWoods/Game/Scenes/修普诺斯港.unity)　[拓扑](HypnosPort/01-route.png)　[总平面](HypnosPort/02-plan.png)　[节奏与波次](HypnosPort/03-tempo.png)　[灰潮港与道路](Harbour.md)

在 Unity 的 Project 窗口搜索 `修普诺斯港 t:Scene`，打开后播放。也可从「自建关卡」进入。游戏内用开局手枪对应颜色射击石块和按钮。黄线围成的地面标出战场入口。蓝绿色终端可以更新本关的复活点，旁边的弹药桌独立提供补给。

## 路线

![关卡拓扑](HypnosPort/01-route.png)

从南端抵岸。海关的红门把运输船挡在视野尽头。先向西进入升降井，击败叹息之柱，再沿西北侧寻找泵站。穿过三层室内空间后，会从上方重新看见最初的海关。

| 区段 | 在哪里绕行 | 回程与解锁 |
| --- | --- | --- |
| 入口 → 叹息之柱 | 从零号海关向西走，进入 01 黄线。 | 调用原关 `Boss_PillarOfLament`。返回后北闸开启。 |
| 叹息之柱 → 运输船 | 打碎红石，清掉 E1，在北侧罐体背面打 B1。进蓝门，上到二层清 E2。三层吊控室的配电柜后藏有 R1。 | R1 打开海关红门与 S1 高架回路。回海关，往东击碎登船桥蓝石。 |
| 运输船 → 交通中枢 | 船上先打三批护航单位，舰炮会加入战斗。清场后分别击破两侧红蓝火控核心。沿登船桥返岸，向北清 E3。可直达 E4，或从东侧外堤打 E5 拿补给。 | 在转运廊北侧找到 B2，打开向西的门和 S2。由黄线进入原关 `交通中枢`。 |
| 交通中枢 → 修普诺斯塔 | 西进冷却井，打完 E6，穿过蓝石，回头打柜后 R2。沿档案坡道清 E7，上坡绕过挡墙打 B3。 | R2 同时供电给档案门与塔前引桥。B3 打开引桥通路和 S3。到封存库门外结束。 |

两次独立战场胜利后会自动返港，战斗中可以用重开键 P 撤回。保留本次进程的门、已清遭遇、已消失的一次物件、装备及背包，返港点成为当前检查点。此机制不写跨进程存档。返回时门扇会重新完成开门动作。落海按死亡处理。离开未结束遭遇太远时撤回本场敌人，重新进入会从本场第一波开始。

运输船目前是固定在岸外的战斗原型，两门炮台与双核心承担首领机制。修普诺斯塔当前有九层封存环外观、144 组外置保存单元、引桥、前厅台阶和终点。塔内与最终首领战待后续制作。

## 空间和尺度

![俯视布局](HypnosPort/02-plan.png)

以海关中心为坐标原点，X 向东、Z 向北、Y 为高度。入口位于 (0, −53)，泵站位于 (−14, 52)，船体位于 (112, 0)，中枢入口位于 (0, 110)，塔前庭位于 (0, 160)。图纸是设计索引，现场细节以层级中的坐标和碰撞为准。

度量取自 [玩家全局数值](../Assets/DarkWoods/Game/Data/玩家全局数值.asset) 与 [Hunter](../Assets/DarkWoods/Runtime/Hunter.cs)。本次布局按持枪走路 3.3 m/s、奔跑 6.5 m/s、起跳速度 6.4 m/s、重力加速度 18 m/s² 校核。无额外装置的理想起跳高度约 1.14 m，同高落地的平移距离约为 2.35 m 和 4.62 m。角色半径 0.34 m，站姿高度 1.80 m，跨步 0.48 m，坡度上限 52°。

泵站按地面、+6 m、+12 m 分三层。主路有 5.5–6 m 宽坡道，无强制跳跃。L1 北侧另有 8 个破损踏块，各级升高 0.75 m，踏面碰撞宽 1.86 m，水平净隙约 0.39 m。斜坡也能到达同一层。调整跳跃数值时，应复测低体力、步行起跳和离开掩体后的视线。

## 战斗节奏

![战斗节奏与逐波构成](HypnosPort/03-tempo.png)

主线按 2、2、2 场小规模遭遇穿插在四个战场节点之间。第二段可增打 E5。含运输船护航共有 8 个波次控制器、19 波，按默认配置合计 41 个敌人出生条目。图上时间为设计预算，主线参考约 33 分钟，实际取决于找路与战斗。

## 二次编辑

1. 展开场景唯一根节点「修普诺斯港 · 独立路线」。按 00–22 分区，三层泵站分开编组。移动区域时选整个分组，使路标、出生点和机关一起移动。相邻桥接段是独立对象，需要检查接缝。
2. 在「00 入口、记忆与场景接驳」的 [HypnosPort](../Assets/DarkWoods/Runtime/HypnosPort.cs) 调整遭遇、开关、闸门、战场、提示牌和脱战余量。选中后打开 Gizmos，黄色框表示遭遇，青色框表示战场入口，白色框表示提示牌。编号是进度键，改名要同步前提和解除条件。
3. 展开「精英战」下的出生点，在 `EncounterSpawnPoint` 清单改怪物、所属波次、移动、攻击与倍率。在 `MonsterGate` 维护出生点绑定。上一波清空后才接受下一波。
4. 在「射击按钮」改 `ColorSwitch` 的绑定门，在「闸口」改 `ColorGate` 的路径和时间。R2 绑定两道门。进度门采用一次解锁，按钮在首次全开后消失。要做可反复重启的限时谜题，应单独放置普通颜色按钮和门，避免把它放入一次性开关列表。
5. 「障碍石」与「火控核心」用 `BreakableBarrier` 设置次数和颜色。改变颜色要同步子网格材质。甲板炮的射速、伤害、连射间隔和追踪参数在 `ProjectileEmitter` 设置。改跳石外形时一起校准父物体 Box Collider 与黄线。
6. 原有结构和材质在 [Game/Art/HypnosPort](../Assets/DarkWoods/Game/Art/HypnosPort)，新增组装件在 [Game/Art/Tideworks](../Assets/DarkWoods/Game/Art/Tideworks)。它们由场景直接引用，无需运行生成器。修改共享材质会影响多个实例，单独调整前可先复制。跨场景运行逻辑见 [HypnosTransit](../Assets/DarkWoods/Runtime/HypnosTransit.cs)。

7. 选中「00 入口、记忆与场景接驳」可以关闭「港区调色」或调整对比度、饱和度和曝光补偿。这些参数随本关玩家相机启动，在 Play 模式看效果。桌面单相机默认采用时域抗锯齿，关闭后使用高质量 SMAA。天空沿用铸造场的 `P15Sky`，按地段分别调整下列地坪材质。

## 铸造场风格与地面

美术对照取自独立战场 `Boss_PillarOfLament` 实际加载的 [P15 铸造场](../Assets/DarkWoods/Runtime/P15Foundry.cs)。可以在层级中核对 `Furnace`、`Crucible` 和四个镜组。港区沿用其水泥、氧化和风化贴图与海上天光，单独控制积水、材料反射和曝光。

- 在港区各分区展开「铸造场 · 二次装配」。门板和可打碎的矿脉挂在原来能运动、破坏的父物体下。移动机关时选父物体。个别旧外观已关闭 Renderer 以保留碰撞和脚本，勿批量开启所有 Renderer。替换静态装饰后，检查遮挡、入口宽度和射击视线。
- 新增 [Tideworks](../Assets/DarkWoods/Game/Art/Tideworks) 下的十二组 Blender 网格由 [TideKitImporter](../Assets/DarkWoods/Editor/TideKitImporter.cs) 导入。Unity 场景直接引用已导入的网格。每个部件能在层级中单独移动和更换材质。原始 Blender 文件在本机 `美术素材/港区铸造场实机/Blender/`。修改 .blend 不会自动回写 .tidekit。单独替换时可从 Blender 导出选中的物体，在 Unity 给对应节点换 Mesh 并按槽分配材质，保留原节点上的脚本、父子关系和碰撞。
- `salvage.blend` 包含海关折断檐沟、防风布、散落钢件、救生圈、系缆和运输船左舷应急盲板。掩体和集装箱的防风布作为子物体随原物体移动。海关滴水处与登船桥地面旧漆按世界坐标绘制，移动整片建筑后记得同步检查地面的水迹和标线。
- [第一人称护袖](../Assets/DarkWoods/Game/Resources/PortCuff.tidekit) 是单独一组 Blender 模型，源文件为 `PortCuff.blend`。它在本关的手枪视图中沿双臂前臂骨骼装配，使用独立的 `Cuff_*.mat`。不改变原手臂、枪械骨架或用户的枪械取景配置。
- 桌面平台的单相机默认开启时域抗锯齿，平滑远处灯架、路面板缝和标牌。如果希望比较运动时的清晰度，可在 `HypnosPort` 关闭「时域抗锯齿」，使用高质量 SMAA。触屏设备保留原设置。
- 海关与庭院使用 `quay`，桥面使用 `causeway`，机房与坡道使用 `plant`，船面和登船桥使用 `deck`。四者都在材质面板中提供积水、粗糙度、底色和侵蚀调节。当前材质按世界坐标铺设，适合静止地坪。局部调整先复制材质，保留强光下和阴影里的接缝可读性。
- 地坪表层使用 Dimitrios Savva 拍摄的 [Worn Concrete Floor](https://polyhaven.com/a/worn_concrete_floor)，按 [Poly Haven 的 CC0 许可](https://polyhaven.com/en/license) 使用。原文件名保留在 Tideworks 目录。底色走 sRGB，ARM 的红、绿通道提供环境遮挡和粗糙度，OpenGL 法线图用线性采样并转到世界方向。三张贴图共用朝向，叠加另一尺度的磨损来减少重复。排水槽、井盖与盐水泄流区各自控制湿度。
- `Footprint.png` 记录原来 0、6、12 米三层的近地遮蔽。`SkyLoss.png` 在 16 层高度中记录了周围建筑遮住天空的程度。这两张贴图与 16 个分区的 HDR 反射贴图是静态数据。移动大型物件或区域后，要复查旧位置的阴影和镜面残像。必要时重做对应贴图，可暂将材质的地坪接触遮挡纹理换为纯黑，或在相应探针上重新指定自定义立方体贴图。入口减速漆、引桥中线、海关转弯轮迹、泵庭泄水与盐仓轮胎磨痕在 [TideSurface](../Assets/DarkWoods/Game/Art/Tideworks/TideSurface.shader) 中按当前坐标铺设。
- 外海位于 22 区。材质 `ocean` 里的「风浪」会同步影响三个锚链航标的浮动。近海使用 [OuterBreakwater](../Assets/DarkWoods/Game/Art/Tideworks/OuterBreakwater.shader) 和独立的 512 像素立方体贴图 `Probes/Tide22.exr`。这张静态反射从 (133, -3.8, -4) 采集，未包含动态物体。大幅移动岸线后要重做。
- 二层「回风机 02 · 运转叶轮」的「每分钟转数」可调速，设为 0 停机。受损的另一侧保持静止。

## Sonny 随行

进入修普诺斯港后，Sonny 在肩侧伴飞，转身和跟随时保留惯性，靠墙收翼。路标、拾取、武器操作、死亡、机关、战斗预警和往返提示由他在身边说出。紧急战斗反馈会打断低优先级提示。文字配现有机器人音节。生命、弹量、首领进度等持续数值以及操作菜单仍按原方式显示。通过本关前往叹息之柱和交通中枢时，随行和港区手枪材质一同生效。直接从独立场景启动仍用其原有设置。

改台词时，先看区域中的提示字段。内置文本映射在 [PortDialogue](../Assets/DarkWoods/Runtime/PortDialogue.cs)，新填的自定义提示会按原文交给 Sonny。[HunterHUD.Port](../Assets/DarkWoods/Runtime/HunterHUD.Port.cs) 负责优先级、冷却和过期，[SonnyProjection.Port](../Assets/DarkWoods/Runtime/SonnyProjection.Port.cs) 负责机位与字幕。

## 制作依据与复看

按 [Unity 的写实环境指南](https://learn.unity.com/tutorial/creating-believable-visuals) 分开检查比例、材质与光照。按 [Unity 6.3 的局部反射说明](https://docs.unity.com/en-us/engine/6000.3/manual/lighting-overview/reflections/reflection-probes) 将室内、引桥与甲板分区采样。参考[城市雨景的实时渲染方法](https://advances.realtimerendering.com/s2006/Chapter3-Artist-Directable_Real-Time_Rain_Rendering_in_City_Environments.pdf#page=3) 分开控制水迹、底色与表面粗糙度。

本机 `美术素材/港区铸造场实机/验收.html` 包含实机分段、旧版对照、复测记录和原始工程入口。录制取自独立验证副本的 Unity 播放模式。地图、模型与运行脚本用文件校验核对。测试在段间定位角色，段内按脚本转头并用模拟手柄移动，直接采集第一人称相机。固定采样率不能用于推算游戏帧率。

## 在 Windows 编辑器中复测

先保存工作并退出播放。菜单仅在手动点击时运行。播放验收使用临时启动场景，结束后恢复原场景。正式随行的 Sonny 会继续工作。模拟另在出生点和入港栈桥临时摆放供动作检查的 Sonny 和四辆追击或拦截载具，检查翼尖、兰花挂瓶、轮组、车灯和独立车门开合。测完会移除临时模型，再移动玩家、补血并直接清除测试敌人。交通中枢会从四个方向检查灯组，保留立柱斜角的视线样本，再从可攻击的斑马线核对红灯。该流程用于检查动作和通路，难度与通关耗时需手动试玩。

| 菜单 | 输出 |
| --- | --- |
| 黑暗森林 → 美术 → 检查修普诺斯港与六件模型并输出预览 | `Library/HypnosAudit/` 下的校验表、场景截图与模型近景 |
| 黑暗森林 → 验证 → 模拟修普诺斯港战斗与往返 | `Library/HypnosRouteCheck.txt` 与 `Library/HypnosFPS/` 中的游戏相机画面 |
| 黑暗森林 → 验证 → 模拟灰潮港整城加载与换区 | `Library/HarbourBudgetTest/run.txt`，逐区导航、碰撞、换区、破坏状态与车辆路线 |
| 黑暗森林 → 验证 → 录制九类战斗声音 | `Library/CombatAudioReview/` 下按时间分组，含 125 个事件、九段 WAV、混音轨和报告 |

本机 `美术素材/1221修普诺斯港/验收.html` 汇总白底图、Unity 独立预览、第一人称相机截图、录音与测试原始记录。模型文件和测试素材只保存在本机，独立关卡不依赖此目录。

原始图纸可在 [拓扑 SVG](HypnosPort/01-route.svg)、[布局 SVG](HypnosPort/02-plan.svg)、[节奏 SVG](HypnosPort/03-tempo.svg) 和 [波次表](HypnosPort/beats.json) 继续编辑。图纸不会随场景移动自动更新。
