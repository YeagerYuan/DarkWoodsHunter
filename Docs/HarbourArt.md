# 灰潮港 · 环境、网格与烘焙

[返回项目约定](../AGENTS.md) · 文中的资源路径相对工程根目录。本机复测目录可能未纳入版本控制。

## 更改前的判断依据

- 几何或路面变动先看[街区与道路](Harbour.md)。主场景和街区的实际资源引用优先。下方机电设施按多个修订版本记录，同一编号优先核对最后采用的网格。旧网格留作回退，避免逐条重放历史修复。
- 只查视觉效果时，区分游戏相机和编辑器截图。照明或物件发生位移时，对照相关段落检查反射探针、遮光、导航和遮挡是否需要更新。

## 全局材质沿革

2026-12-10 起按用户决定改为写实方向（后末世、雾中的粗粝混凝土巨构），**全局三渲二样式与全屏描边已停用**：两个 Renderer 上的 `DarkWoodsToonOutline` 特性已停用，`Assets/DarkWoods/Game/Materials` 与 `Assets/Art` 下原用 `DarkWoods/Toon Surface` 的 106 个材质已改回 URP Lit（效果等同 `工具 → 渲染风格 → 恢复标准 URP Lit 材质`）。不要再执行「应用全项目三渲二风格」。`Effects.cs` 运行时生成的物体和 `M_ToonLava` 仍在用三渲二着色器，等对应美术重做时再替换。

## 车辆曲面与街区表面 · 2026-12-12

- 载具外观由 `Assets/DarkWoods/Vehicles/Editor/HarbourGarage.cs` 和 `HarbourContours.cs` 共同生成。调用 `HarbourGarage.RefreshContours()` 可单独更新网格，保留车辆预制体、场景内位置和驾驶参数。新网格沿用原资源 GUID。
- 灰潮港 BW3 可见网格的顶点色 A 通道低 4 位是原材质编号，高 4 位指定共面覆盖顺序。此约定与 `Breakwater.shader` 一起使用，覆盖颜色、深度、深度法线三个通道。贴花、共享道具和物理网格有各自的处理方式。重新导出 BW3 会丢失此轮静态车圆角和重合面处理，需在原始导出后重新应用离线处理，避免对已处理网格重复执行。
- 本机的 Unity 截图、双轮通行测试、移动镜头对照、离线处理脚本和修改前的输入备份位于 `美术素材/灰潮港曲面与闪烁验证`。此次未修改 Blender 母版。

## 灰潮港写实材质与分区反射 · 2026-12-13

- 灰潮港的 `Assets/DarkWoods/Breakwater/Survey` 存放墙体、地坪、沥青、锈钢的 CC0 贴图和阴天天空。Base 采用 sRGB，Micro 是线性 OpenGL RGB 法线，Rough 是线性粗糙度。请保留现有材质引用以及 BW3 的顶点色和深度规则。
- Lower、North 和 Quay 分别来自地下车库、北闸、东港的 Unity 现场反射。改动建筑或灯光后可以参考 `美术素材/灰潮港写实复测/Probes.cs.txt` 在干净的灰潮港编辑场景中重采样。该目录另含备份和校验截图。
- 影片另存于 `D:/blenderWorks/Breakwater09/FieldStudy`。离线的布景、道具和镜头动画与 Unity 运行场景独立。不要用影片工程覆盖原城市或重新生成已修复闪烁的 BW3 数据。

## 灰潮港湿地分层 · 2026-12-14

- Breakwater.shader 复用现有贴图和世界坐标，通过湿度、水膜、积水分别调节漫反射、表面起伏和反射。地下层降低湿度，北闸按灯位改变亮度和色温。
- `美术素材/灰潮港写实复测/水膜` 留有前后对照与原始材质着色器备份。编号 0 至 3 为地下出口、北闸、东码头、中心街口。编辑器截图不含第一人称界面。

## 灰潮港架空细节 · 2026-12-14

- 场景根物体「港务检修层 · 架空管线与岸桥」包含五组纯装饰 LOD，使用 Survey/Overhead.bwmesh 和现有城市材质。分布于地下层、北闸以及三台岸桥，不改变碰撞或导航。
- 全量重建场景会替换根物体。需要时可在干净的灰潮港场景对照 `美术素材/灰潮港写实复测/检修层/add_detail.cs.txt` 复原，脚本检查重名与导航，并在校验后保存场景。

## 灰潮港机电设施 · 2026-12-14

- 灰潮港根节点「雨后巡检 · 机电设备」来自 Survey/Machinery.bwmesh。静态风机、灯具护网、配电间附件、岸桥和压轨件共 7 组装饰 LOD。压轨器近景显示，其他组都有简模。保留原通道、碰撞和导航。配置和复查见 美术素材/灰潮港写实复测/设备/检查.md。
- 灰潮港 D0126、D0127、D0158 至 D0160 和 D0343 当前显示网格已转到 Survey/Drift/Bend.bwmesh，D0508 继续使用 Bracket，D0004 和 D0125 使用 Runoff，D0415 使用 Ridgeline，D0124 和 D0417 分别使用 Fender 和 Foreshore。壁灯位置相关遮光图为 LampCage.asset。第 30 版的盲评、录制说明与对照视频在 美术素材/灰潮港写实复测/弯管/视频/盲评.md。
- 灰潮港第 29 版 D0508、D0158 至 D0160 的显示网格在 Survey/Drift/Bracket.bwmesh。检修台的遮光图为 BenchAreaMask。第 29 版视频、盲评和工程检查见 美术素材/灰潮港写实复测/斜撑/视频/盲评.md。
- 灰潮港有四个盒投影静态反射探针，使用 Survey/Drift 下的 BenchRoom、ThresholdRoom、IntakeRoom、RailRoom。灯光或周边设施移位后需重新采集。桌面固定物体的遮光已单独烘入台面，Cart 材质不接收动态阴影，移动上层物件后需重烘。复测见 美术素材/灰潮港写实复测/回光/视频/盲评.md。
- 灰潮港北闸 D0124 当前显示网格在 Survey/Drift/Fender.bwmesh。推车材质使用 BenchWideLight，固定照明涉及两盏灯与台面物体。录制轨迹只用于巡检，来源及分段盲评见 美术素材/灰潮港写实复测/侧光/视频/盲评.md。
- 灰潮港第 26 版 D0126、D0127 和 D0343 的显示网格在 Survey/Drift/Relay.bwmesh，码头岩石和积砂使用同目录 Sediment.bwmesh。视距和导航复测、第一人称截图、与第 20 版的对照见 美术素材/灰潮港写实复测/回水管/视频/盲评.md。
- 灰潮港 D0417 的最终显示网格迁至 Survey/Drift/Foreshore.bwmesh。扫描碎砾、壁灯和草簇由「潮线 · 砾石和检修灯」管理，三组独立 LOD。原 D0417 的 Runoff 网格保留在工程中供回退。工程复查见 美术素材/灰潮港写实复测/潮线/视频/盲评.md。
- 灰潮港第 24 版 D0004、D0124、D0125、D0417 的显示网格在 Survey/Runoff.bwmesh。北闸两条排水槽只改变外观，车轮和人物沿原碰撞面通过。推车上、下板各用一套按当前摆放烘焙的遮光。单独移动工具或重设灯位需同步更新，源和备份见 美术素材/灰潮港写实复测/排水沟。实际游戏相机和镜头测试的差异见同目录 视频/盲评.md。
- 灰潮港第 23 版东侧山体 D0343、地下 D0415、推车及独立下层板使用 Survey/Ridgeline.bwmesh。第 23 版 D0158—D0160 的显示网格在 Survey/Aprons.bwmesh，原始碰撞和导航不变。下层板只在近景 LOD 单独渲染。具体依据见 美术素材/灰潮港写实复测/海岬/视频/盲评.md。
- 灰潮港装卸区使用 Survey/Stevedore.bwmesh 和 Survey/Service/Handwear.bwmesh，保留旧版网格用于回退。Bay 的顶点色 alpha 11、12 仅标记左右两套扇叶，游戏时间驱动。录片的 _HarbourStudyClock 只在临时相机渲染时使用。记录在 美术素材/灰潮港写实复测/装卸区。
- 灰潮港 D0124、D0399、D0416—D0418 的渲染网格修订见 Survey/Quayside.bwmesh。推车台面 CartSurface 绿通道含按现有工具位置烘焙的遮光。移动整车可保留遮光，单独移动工具需重烘。工作文件和恢复点在 美术素材/灰潮港写实复测/系缆。
- 灰潮港场景中「雨后巡检 · 工具与推车」有四个可独立移动的设备组。每组包含两档渲染、一个盒碰撞和一个挖孔的 NavMeshObstacle。ServiceContact 的 RGBA 通道依次为地下推车、北闸气瓶车、检修梯、码头空压机，不要交换引用。移动整组以同步局部接地。素材与复测见 美术素材/灰潮港写实复测/巡检推车/检查.md。
- 灰潮港早期的 D0158、D0159、D0160 显示网格在 Survey/Bogie.bwmesh，有三档 LOD。物理仍用 Districts/BW08.bwmesh。若再次从源城市重建需重新关联这九项显示网格。轮组静态接触遮光依赖岸桥的位置，详见 美术素材/灰潮港写实复测/岸桥/检查.md。
- 灰潮港「盐蚀混凝土与烤漆」材质的「港区涂层老化」控制北闸、码头、地下室的局部锈蚀变化，默认 0.86。Breakwater.shader 的 deckSurface 同时处理色彩、阴影及深度，旧水洼贴面下沉范围只限北闸。若移动地坪需同步更新。
- 北闸与码头的黄色甲板漆和岸桥构件在网格中共用第 6 类材质。Breakwater.shader 根据法线、标高和范围单独识别甲板漆。更改地坪标高时同步修改 apronLine 和 HarbourWater。近处积水波纹在约 21 米处淡出。

## 灰潮港静态遮光和载具接地 · 2026-12-14

- 港区材质使用 Survey/Shelter.asset 的 RG16 三维纹理，覆盖 B1、北闸、东码头和中央路口。材质面板的 Harbour shelter strength 可调节强度，设 0 可关闭。四个区域共 9.375 MiB 原始数据。
- 静态网格必须先应用场景实际变换。建筑移动或增删后参见 `美术素材/灰潮港写实复测/遮光/复查说明.md` 重新采样。移动载具不参与静态烘焙。
- QuayContact.cs 按相机传入车体逆矩阵，车型尺寸取自潮汐 09，最多四辆，当前场景三辆。它只影响灰潮港主材质上的车底和轮胎接触阴影，不参与物理或驾驶判定。

- HarbourWater.cs 在灰潮港运行时创建反射相机。北闸和东码头的积水使用局部平面反射，其他区域使用环境贴图。范围与地面高度改动需同步到着色器。测试步骤见 美术素材/灰潮港写实复测/遮光/积水.md。

## 灰潮港独立写实渲染与后期 · 2026-12-19

- 独立资产位于 `Assets/DarkWoods/Breakwater/Rendering/`：`Harbour_RPAsset.asset`（64-bit HDR、HDR Color Grading 64 LUT、无 MSAA、原生 1.0x STP）、`Harbour_Renderer.asset`（全分辨率 High/Bilateral SSAO + `HarbourRealismRendererFeature`）与 `Harbour_RealismVolume.asset`（ACES、High Quality Bloom、冷暖分层调色与 `HarbourRealismVolume`）。
- 场景根物体「灰潮港 · 写实光影后期」（`priority = 20`）优先于运行时 `CombatVfx` 的默认 `Neutral` 体积。`HarbourView` 仅在灰潮港 PlayMode 切换 `QualitySettings.renderPipeline` 并在退出/切场时自动恢复 `PC_RPAsset`，可通过 `HarbourView.启用写实增强` 一键对比开关。
- `HarbourRealism.shader` 包含 Contact Shadows、半分辨率追踪 + 双边模糊合成的湿面 SSR（自动避让 `HarbourWater` 平面镜区域与近距第一人称手模）和高度指数雾 / 逆光散射光束（自动避开 B1 室内）。如需重建配置，运行「工具 → 灰潮港 → 重建并应用灰潮港写实管线与后期」。
