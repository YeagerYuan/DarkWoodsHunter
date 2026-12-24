# 双臂工作室 05 的制作与验证

本目录只放制作脚本。工作室位于本机的 `美术素材/双臂工作室`，原始资产与成品不入 Git。使用 Blender 5.3.1 及内置 Rigify，原始人物来自 MPFB 2.0.18。美术目录的 `制作/MPFB-LICENSE.ASSETS.md` 是素材许可。这里的脚本针对项目自己的母版，检查程序会执行母版内的面板代码。

## 05 腕肘修订

本轮沿用 05 的静置网格、58 根骨的路径和绑定矩阵。与上次发出的 05 比较，面板里「屈腕」「伸腕」「深屈肘」仍是同样的角度。双臂 05 面板标题显示「腕肘修订」。

- `joint_support.py` 分别处理腕掌中段和侧缘的过渡。腕部叶骨读取手骨的本地四元数，向受压侧移动并沿本地 X 补厚。仅扭转或手腕放平时额外支撑归零。肘窝按深屈肘时两侧皮肤的间距分配权重，软组织增厚更多沿屈肘轴分布。没有追加姿势修正形态键。
- **动画烘焙**时记录整套游戏骨的求值结果。两侧 `wrist_helper_l/r` 要保留本地位置、旋转和缩放曲线，尤其是横向 X 缩放。它们没有子骨，Y 长度始终保持 1 倍，手掌和手指沿用主链旋转。FBX 不携带 Blender 驱动，运行时手动旋转手骨不会自动重新求值。后续若要在游戏里做程序化 IK，需要另外同步辅助骨。
- 预览页的「腕肘修订」对比的是上次发出的 05 与本次版本。「屈肘对照」的第一版 05 是更早的调试样本。原始 04 和游戏中的手模保持独立。

## 新建比例试版

在工作室双击 `制作/05/另存臂长试版.command`，输入两段关节中心间距，单位为毫米。它会在「臂长试版」下建立独立子目录，保留新母版、匹配的面板和测试结果。Mac 启动器优先使用已安装的 Steam 版 Blender。命令行也可以运行 `./另存臂长试版.command 271 232`。如使用完整压缩包，制作脚本从包内的 `制作/05/源` 取原始 04。单独使用 05 做动画不依赖原始 04。

在工程根目录运行下列命令，可以另存一次默认构建。若在工作室运行，把 A 改为工作室绝对路径，D 改为 `$A/制作/05`，并将 SOURCE 指向相应的 04 文件。

```zsh
export B="$HOME/Library/Application Support/Steam/steamapps/common/Blender/Blender.app/Contents/MacOS/Blender"
export A="$PWD/美术素材/双臂工作室"
export D="$PWD/Tools/Blender/arms05"
export SOURCE="$A/双臂_女性_04.blend"
export WEIGHTS05="$A/制作/05/default.npz"
export WORK="$(mktemp -d)"
export OUT05="$WORK/双臂_女性_05.blend" PANEL05="$WORK/双臂面板_05.py"
SIZE05=balanced "$B" -b --factory-startup --disable-autoexec "$SOURCE" --python-exit-code 1 -P "$D/build.py"
```

- `SIZE05` 接受 `source`、`balanced`、`median` 或者用逗号分开的毫米数。默认保留原始总长，参考 [《Biomechanics of the Upper Limbs》表 1.1 续表](https://api.pageplace.de/preview/DT0400.9781420091205_A37902058/preview-9781420091205_A37902058.pdf#page=49) 中女性关节中心间距的比例。形体改动平滑分摊在两段臂骨中间，并同步形态键和骨头，不缩放动画控制器。
- 04 的 Basis 已包含 02 阶段的指长调整。保留 11 个表面滑块，移除旧手势、骨长和比例滑块。修改后从 `Rest` 属性对应的中性空间以最近面插值传递 MPFB Default 的 9 组权重。归一化前舍弃小于 0.001 的影响，单点最多四根。使用现有 `default.npz` 无需安装 MPFB。重新提取时在原始 hm08 种子场景运行 `default_source.py`，设置 A 和 MP，后者指向 MPFB 的 src/mpfb，并保留原始的 `制作/left.json`。
- `Arms05` 是唯一挂在网格上的骨架。眼位 Root 不蒙皮，spine_03 连接两侧锁骨。48 个主链节点与元骨架对齐，Root 跟随 Rigify 的 root，其余读 ORG 的旋转。主链仅 Root 和 spine_03 接受位移。每侧另有 5 根辅助骨。局部 Y 沿骨长，上臂扭转补偿系数为 −0.53，前臂两处为腕部扭转的 0.5 和 0.9，肘辅助骨取前臂局部 Z 弯曲的一半。手骨直接挂在前臂下。
- 从隐藏的 `Arms05_META` 重建时请在副本里启用 Rigify，保留 Target Rig 为 `Arms05_CTRL`。生成后钩子恢复 IK 非拉伸、肘柄、锁轴与可见性。重建会更换 Rigify 的脚本 ID，需要运行新内嵌的「05 · 双臂面板.py」，若要继续独立启动则同时导出该文本为对应的面板副本。不要把仓库的 studio05.py 直接当作已生成面板。
- 05 对 04 的导出路径与静置矩阵有改动。以定稿的 `导出/05/Arms05.json` 为骨架基准，正式制作动作前确定比例。FBX 仅提供裸绑定，后续动作须烘焙游戏骨架上的求值结果，包括辅助骨。

## 从可信任的 05 母版导出和复测

下面命令沿用上面的环境变量。也可跳过构建，将 OUT05 设为已有 05 的完整路径，并使用新的空 WORK 目录。每条命令都在新进程中执行，不保存原场景。

```zsh
export POSE_DATA05="$WORK/poses.npz" COMPARE05="$WORK/skin.npz" FBX05="$WORK/Arms05.fbx"
export REPORT05="$WORK/Checks.json" STRESS05="$WORK/Stress.json" DENSE05=1
for NAME in check05 stress05 joints05 joint_stress regenerate_test export05; do
  "$B" -b --factory-startup --disable-autoexec "$OUT05" --python-exit-code 1 -P "$D/$NAME.py" || break
done
"$B" -b --factory-startup --disable-autoexec --python-exit-code 1 -P "$D/roundtrip.py"
```

`export05.py` 只选游戏骨和网格，使用基础网格、三角形和当前混合的表面形体。关闭补尾骨和动画，保留非蒙皮祖先。另存 JSON 记录设置、层级、矩阵和文件校验值。需要贴图时以母版内的两张打包图及材质节点为准。骨骼路径记录从 Root 开始，Unity 保留层级后还会有 Arms05 前缀。

## 在独立 Unity 工程复核

在带 NumPy 的 Python 3 中运行封装脚本。它只接受尚未存在的临时工程目录。C# 检查器会修改临时工程内的 FBX 导入设置，勿将其放入正式工程。下列命令沿用上面的数据与路径。

```zsh
export UNITY_FIXTURE05="$WORK/UnityCheck"
export UNITY="/Applications/Unity/Hub/Editor/6000.3.21f1/Unity.app/Contents/MacOS/Unity"
export PY05="$(dirname "$B")/../Resources/5.3/python/bin/python3.13"
export PROBE05="$WORK/BakeProbe05.fbx"
"$B" -b --factory-startup --disable-autoexec "$OUT05" --python-exit-code 1 -P "$D/bake_probe.py"
"$PY05" "$D/unity_fixture.py"
"$UNITY" -batchmode -nographics -quit -projectPath "$UNITY_FIXTURE05" -executeMethod CheckArms05.Run -logFile "$WORK/unity.log"
"$B" -b --factory-startup --disable-autoexec --python-exit-code 1 -P "$D/unity_surface.py"
```

`Result.txt` 和 `Paths.txt` 记录实际导入结果。设置为 Generic、保留层级、关闭优化游戏对象和网格压缩，正式模型使用 Standard 四骨，关闭动画导入。读取网格后仅作轴换算，不拟合缩放比例。工具在同一姿势把 CPU 蒙皮结果与母版逐点比较，再按原顶点编号合并 UV 接缝检查穿插。

`bake_probe.py` 只在后台内存副本里给 Rigify 加测试帧。12 个离散姿势以 30 fps 每帧采样一次，关闭曲线简化，单独写入临时测试 FBX。Unity 将这条未压缩的 Generic 片段采样到正式裸绑定实例，检查两侧腕辅助骨的位置与缩放曲线，并逐点核对各帧。仅做矩阵回放时，跳过 PROBE05 与 bake_probe 两行，并确保未设置 PROBE05。测试文件不随成品分发。

## 对照图与问题复现

- 在独立 Blender 进程打开母版，设置 `JOINT_VIEWS05` 指向输出目录，`VIEW_TAG05` 取 before 或 current，再运行 `joint_views.py`。工作台着色需要可用的图形设备。前后两次必须分别使用相应的旧、新母版。对照总图可直接用 `plates.py` 重绘，`STUDY05` 指向材料包的 `验证/05/腕肘`，`PLATE_TYPE05` 取 wrist。网格样本已转换到相同的检查相机坐标。

- 在原始比例的 05 材料包中，设 `EARLY_WEIGHTS05` 为 `验证/05/屈肘/Early_weights.npz` 的绝对路径。用 Blender 后台打开 05 运行 `elbow_isolation.py`，将第一版肘部权重暂时换回、比对初版照片所用的顶点。该脚本不写回母版。
- `elbow_study.py` 按 MODEL05 选择 MPFB、04、04Linear、Early、Final，使用各自的源场景。材料包保留所有角度的裁切数据，重画对照图时无需初版全场景。使用 `plates.py`，STUDY05 指向屈肘或臂长数据目录，PLATE_TYPE05 取 elbow、series 或 lengths，PLATE05 为输出图片路径或 series 的输出目录。单独发包时可设置 FONT05 指向本机的 Noto Sans CJK SC 字体。
- 在 05 场景运行 `rig_plate.py` 可重新生成骨架图。运行 `render05.py` 并设置 RENDER05 为新输出目录，可重新渲染 12 个姿势。预览网页是静态文件 review.html 的副本，所有图片用相对路径。
- `interface_test.py` 只为隔离的空白配置 GUI 测试进程设计，测试后会退出该进程。不要在日常工作窗口运行。
