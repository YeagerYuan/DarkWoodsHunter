# 修普诺斯港 · 雨后遗城的第三方素材

本页记录[场景副本](../Assets/DarkWoods/Game/Scenes/修普诺斯港_雨后遗城.unity)在零号海关和旧泵庭新增的[第一版网格与贴图](../Assets/DarkWoods/Game/Art/HypnosAfterRain/)及[第二版工业资产](../Assets/DarkWoods/Game/Art/HypnosReclamation/)。来源和许可按本机「城市搭景库」的取用记录整理。原场景已有资源沿用各自的来源说明。

## 第二版使用的 Unity 原包

本机 `城市搭景库/09 Unity整包/` 中选取了以下 81 个预制体对应的模型或贴图。原包内的演示场景、控制器与工程设置未随之导入。对所选部件做了网格简化、近远景切换、尺寸适配、贴图重采样和 URP 材质重配。以下包名和制作方标识依据本地文件。未核实购买、授权主体和分发范围，发行游戏或共享含源资产的工程前需逐包核对。

| 编号 | 本机原包或内层来源 | 使用与修改 |
| --- | --- | --- |
| W · 64 件 | `Warehouse - Abandoned Factory District1.1.unitypackage`，ScansFactory 的 Warehouse / URP 与 Common | 厂墙、楼板、吊车、轨道、储罐、仓门、蒸汽机、阀门、电箱和防护灯。防护灯分红、蓝、暖白三种发光材质。 |
| U · 6 件 | `Abandoned Industrial Factory Environment 1.0.unitypackage` 中的 `Assets/LeartesStudios/AbandonedFactory/URP/AbandonedFactoryURP.unitypackage` | 楼体、苔藓、两种常春藤、水泥路障及混凝土地坪。地坪另作湿地表面和局部光雾的包围体。 |
| S · 9 件 | `UNT-0537/SciFi Industrial Level Kit 2.0.unitypackage` | 货箱、门楣数字、罐号、警示字样和条纹。罐号贴花按罐体表面裁切和调整 UV。 |
| P · 2 件 | `Post Apocalyptic World Pack v1.1.unitypackage` | P45 破损铁网和 P50 旧路灯，调整表面与摆放角度。 |

本机 `美术素材/修普诺斯港_雨后遗城/第二版/` 内的 `原包选件定位.csv` 记录预制体、原始模型的路径和 GUID。`资产来源与减面.csv` 对应工程网格，`摆放位置.csv` 对应场景位置。清单中的一件可拆为多个变体，也可与其他件组合。场景里的检修盒使用电箱、灯具和管件，交互判定沿用原项目。

## CC BY 4.0 署名

以下四项均按 [Creative Commons Attribution 4.0 International](https://creativecommons.org/licenses/by/4.0/) 记录。发布包含这些素材的版本时，请在制作人员名单或随附说明中保留作者、原作链接、许可链接与修改说明。

| 原作 | 作者 | 项目中的使用与修改 |
| --- | --- | --- |
| [Maple trees pack (lowpoly, game ready, LODs)](https://sketchfab.com/3d-models/maple-trees-pack-lowpoly-game-ready-lods-b5d2833c258f4054a01ee2b4ef85adf0) | LOLIPOP · Sketchfab | `maple`、`maple_mid`、`sapling` 及其远景版。选取原有细节等级，分离树皮和树叶材质，将透明度并入底色图。 |
| [Five Birch trees pack (lowpoly, LODs)](https://sketchfab.com/3d-models/five-birch-trees-pack-lowpoly-lods-08fe5117138e4fdaa7ca440ef1201e07) | LOLIPOP · Sketchfab | `birch`、`birch_wide` 及其远景版。近景采用 LOD0，远景组合 LOD2 树皮和 LOD1 树冠。 |
| [Reed Plants Pack](https://sketchfab.com/3d-models/reed-plants-pack-bc77ea5218e44f2dbc23b2a4aef0c898) | Nicholas-3D · Sketchfab | `reed`、`reed_b`。选取部分植株，从 GLB 提取底色、透明度和茎秆法线，重配材质。 |
| [Water Splashes and Ripples](https://vinish.dev/free-vfx/water-splashes-and-ripples) | VFX by [vinish.dev](https://vinish.dev/free-vfx), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | 选用 `water_splash_sheet_2048.png`，项目中命名为 `water_splash.png`。着色器按 8 × 8 序列播放，调整色调、透明度与边缘羽化。 |

上述植被网格均已转换为 Unity 米制坐标，调整原点并重新打包贴图。

## 有领取记录的模型

下列模型经减面、坐标转换和材质重配。许可名称沿用各项领取记录。

| 项目网格 | 原作与作者 | 领取记录中的许可 |
| --- | --- | --- |
| `roadroot` | [forest ground damaged road tree roots photogrammetry FREE](https://www.fab.com/listings/3d8761cb-978c-41e1-9022-c51ed8936c61) · ScanForge | [Fab Standard License](https://www.fab.com/eula) |
| `pillar` | [Urban Ruin Building Structure Column Damaged](https://www.fab.com/listings/643e0814-d94a-4c1e-bcfd-65406683e094) · Quixel Megascans | [Fab Standard License](https://www.fab.com/eula) |
| `window` | [Industrial Abandoned Factory Window Frame Metal Damaged 01](https://www.fab.com/listings/445b1be6-2720-4093-841b-fab73e97d678) · Quixel Megascans | [Fab Standard License](https://www.fab.com/eula) |
| `rebar` | [Concrete 01](https://sketchfab.com/3d-models/concrete-01-e657e32cfb3246c8a4f1cf38d06a8ca1) · Console Art Cybernetic | [Sketchfab Free Standard](https://sketchfab.com/licenses) |

## Poly Haven

本地记录标为 [CC0 · Poly Haven](https://polyhaven.com/license)。

- [Single Root](https://polyhaven.com/a/single_root) · Jenelle van Heerden。单根减面后用于 `rootline`。
- [Root Cluster 01](https://polyhaven.com/a/root_cluster_01) · Jenelle van Heerden、Rico Cilliers。根团简化为近景和远景网格，嵌入路肩与破墙。
- [Shrub 03](https://polyhaven.com/a/shrub_03) 和 [Shrub 04](https://polyhaven.com/a/shrub_04) · Rico Cilliers。重配透明度和植被材质，用于第二版树下灌丛。
- [Grass Medium 01](https://polyhaven.com/a/grass_medium_01)、[Grass Medium 02](https://polyhaven.com/a/grass_medium_02) 和 [Fern 02](https://polyhaven.com/a/fern_02)。草丛与蕨类按株拆分或合并为小片地被，部分草叶减面。
- [Brown Mud Leaves 01](https://polyhaven.com/a/brown_mud_leaves_01) 与 [Concrete Moss](https://polyhaven.com/a/concrete_moss) · Rob Tuytel。[Leaf Scattered Gravel](https://polyhaven.com/a/leaf_scattered_gravel) · Dimitrios Savva。底色用于路面泥叶、苔痕与碎砾，Concrete Moss 的法线图同时用于水面扰动，项目中命名为 `ripples_n.png`。

## Unity Shader Graph 17.3.0

[Shader Graph 水体示例](https://docs.unity3d.com/Packages/com.unity.shadergraph@17.3/manual/Shader-Graph-Sample-Production-Ready-Water.html)及共用样例提供 `Samples~/ProductionReady/Environment/Water/foam_detail_tiling.png` 和 `Samples~/Common/Textures/SoftNoise.tga`。本项目将两张贴图用于泡沫、落水、水雾与接触阴影。

com.unity.shadergraph copyright © 2020 Unity Technologies ApS

Licensed under the Unity Companion License for Unity-dependent projects--see [Unity Companion License](https://unity.com/legal/licenses/unity-companion-license).

Unless expressly provided otherwise, the Software under this license is made available strictly on an “AS IS” BASIS WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED. Please review the license for details on these and other terms and conditions.

## 仍待核对的本地素材

以下目录中未找到足以确认授权的记录。公开发布前需查回原下载页、许可或购买凭据，核对游戏发行和源文件共享的适用范围。目录名与贴图前缀仅供定位。

| 城市搭景库目录 | 来源文件或标识 | 副本中的用途 |
| --- | --- | --- |
| 04 废墟与残骸 | `K001——后启示录破旧建筑模.blend` 及内嵌贴图 | `tower1`、`tower2`、两栋塔楼的远景版和 `ruin1`、`ruin2`。拆出楼体，减面并合并部分材质。另从楼体提取 4 个仅用于投影的简化网格。 |
| 04 废墟与残骸 | `xjiocea`、`xjiiee3`、`wmklbez`、`wmklbaq` | `rubble`、`rubble2`、`slab`、`chunk`。减面后的混凝土碎堆和断板。 |
| 05 车辆 | `abandoned-junk-car/source/SM_JUNKCAR1_DEFORMED2.fbx` 和同目录包内贴图 | `Junk01`，南引道废车。简化为近景 17,400、远景 5,190 个三角面，重配锈蚀与车身材质。 |
| 06 工业与施工 | `unfinished_building_high` 下的 `tmclcaeiw`、`tmjgderjw`、`tmclbcpiw`、`tl0mbbihw`、`uc1jagbjw`、`vk2sdis` | `chip` 至 `chip4`、`pebble`、`brick`。拆分并简化路侧碎块。 |
| 07 植被 | `highpoly_tree_model`、`hanging-plants-pack-lods-game-ready`、`grass_clumps_rbdoo_high` | `broadleaf` 及其远景版、`ivy`、`vine`、`vine2`、`grass_patch` 及其成片版本。抽稀树冠与草叶，提取藤蔓，重配透明材质。 |
