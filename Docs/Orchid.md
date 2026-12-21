# Orchid · 第一人称视图与取景

[返回项目约定](../AGENTS.md) · 文中的资源路径相对工程根目录。本机复测目录可能未纳入版本控制。

保存的构图优先于旧演示截图。复现 R7 默认位置前保护 [用户取景](../Assets/DarkWoods/Game/Data/OrchidFraming.asset)，不要用默认值覆盖它。历史记录中的 R0 至 R7 是素材与实现版本。

## 灰潮港第一人称取景工具 · 2026-12-15

- 在灰潮港使用第一人称和 1 号位赤焰手枪时，按 U 或从「I → 玩家与枪感 → 第一人称取景」打开。播放中也可从「工具 → 灰潮港 → 第一人称取景」进入。用户希望自主摆放模型，后续美术迭代请保留用户保存的取景参数。
- `OrchidFPS.prefab` 引用 `Assets/DarkWoods/Game/Data/OrchidFraming.asset`。编辑器中的「保存并退出」只写这份资源，独立游戏用本机 PlayerPrefs。U / Esc / 取消放弃当次修改。「重置取景」将位置和角度归零，再保存才生效。零值对应 R7 构图。
- `OrchidFramingPanel.cs` 管理输入和动作预览。左右、上下以视口宽、高的百分比记录，推近以毫米记录。整套双臂和道具绕待机姿势的固定中心旋转，`OrchidView.Sample` 在动画求值后应用取景。偏航、仰角只影响外观，「对齐准星」单独将这两项归零。保留 Pulse 和父节点 OrchidPivot 的关系。
- 本机 `美术素材/Orchid_FPS/取景工具/` 留有输入、保存、重进及取消测试。用户后续已保存非零参数，更新功能时勿用测试数据覆盖。
- 面板中的「材质」支持「精修 / 原版」切换。原版使用 R3 的白色外壳和机械手材质，`OrchidOriginal.shader` 依赖原模型顶点色和旧手臂贴图。两套材质在 `OrchidFPS.prefab` 上直接引用，光效沿用原设置。选择记录在 `pose.originalMaterials`，旧存档默认精修。「重置取景」只重置六个位置和角度数值。切换材质的实测图在同目录 `材质切换/`。

## 灰潮港 Orchid 第一人称预览 · 2026-12-14

- 只在 `灰潮港.unity` 装备原版 1 号位红枪时，`Hunter.SetView()` 实例化 `Assets/DarkWoods/Game/Resources/OrchidFPS.prefab`。背包、HUD 名称和数值沿用赤焰手枪。其他关卡、其他装备和第三人称模型保持原样。
- `Assets/DarkWoods/Breakwater/Orchid` 下的 `OrchidView.fbx` 包含手臂、道具、光效以及 Idle、Walk、Run、Fire 四段 Generic 动画。`OrchidView.cs` 通过 Playables 混合动作，跟随角色实际移动并监听 WeaponFired。使用 FirstPersonOverlay 层，镜头内构图由预制体位置与脚本缩放共同决定，避免叠加旧挂点的待机摇摆与后坐。
- 本机 `美术素材/Orchid_FPS/` 保留 Blender 母版、`export_orchid_unity.py` 和 `灰潮港_Orchid_实机.mp4`。重新导出时保留 FBX 的 .meta、骨骼和片段名。预制体是模型变体，换网格后需检查材质与 Pulse 引用。无需重建灰潮港或重烘焙环境。

## 灰潮港 Orchid 动画复查 · 2026-12-14

- 最新母版为 `美术素材/Orchid_FPS/Orchid_FPS.blend`，R0 到 R3 留档与录像见同目录 `三轮复查/迭代日记.md`。父目录的两段旧视频仅供对照。运行时采用独立双臂骨架，按灰潮港 56.5° 垂直视场取景，等比缩放，窄画幅内移。不要恢复旧版 32 mm 变形缩放或附加预制体偏移。
- `OrchidView.fbx.meta` 的 Fire 片段以第 0 帧作为叠加参考姿势。`OrchidView.cs` 的步态层与开火层同时运行，保留首帧与光效的非零最小缩放。重新导出后核对这项导入设置、四个片段与 Pulse 引用。出生点构图、待机与移动开火时的屏幕消失点及腕部角度可用留档工具复查。

## 灰潮港 Orchid 近景精修 · 2026-12-14

- R7 基准构图采用统一变换。在 `美术素材/Orchid_FPS/Orchid_FPS.blend` 内用 FPS_Root 对整套双臂和道具统一取景，保留 56.5° 垂直视场。出生点 2700×1480 的待机主体宽度为屏宽 17.75%。以侧面可见度和手臂姿势为先，允许 HUD 覆盖前臂。
- `Assets/DarkWoods/Breakwater/Orchid` 下的 Finish、Graphite 共用 OrchidFinish.shader。Orchid_Coat 和 Orchid_Arm 为 sRGB，Orchid_Finish 和 Orchid_Patina 的线性 RGB 依次为金属度、光滑度、遮蔽，Orchid_Relief 为法线。保留原机械手底色与法线。换手臂或修改握姿后需检查两套接触阴影。
- `OrchidView.cs` 将转身和起停的跟随位移限制在近景根节点，保持原有相机和操作。最新实机录像、同机位对照和复查脚本在本机 `美术素材/Orchid_FPS/近景精修/`。从 `对照.html` 或 `迭代日记.md` 进入，R6 存最终 Blender、FBX 与贴图，R7 存当前 Unity 脚本、着色器和实测。
- `HarbourView.Start` 仅在灰潮港调整提示条布局。窄画面把按键提示放到状态栏上方，`DriveHUD` 将本关步行上车提示放在屏幕上部。未调整车辆逻辑、场景布局及装备数值。
