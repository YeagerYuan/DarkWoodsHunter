# 修普诺斯港 · 重构版的第三方素材

本页记录[正式港区](../Assets/DarkWoods/Game/Scenes/修普诺斯港.unity)用到的外部模型和贴图，文件都在 [HypnosRuins](../Assets/DarkWoods/Game/Art/HypnosRuins/)。来源按本机「城市搭景库」的取用记录整理。场景里原有的玩法部件沿用各自的来源说明。

## 需要署名 · CC BY 4.0

发布包含这些素材的版本时，在制作人员名单或随附说明里保留作者、链接、许可和修改说明。许可原文见 [Creative Commons Attribution 4.0](https://creativecommons.org/licenses/by/4.0/)。

| 原作 | 作者 | 项目中的使用与修改 |
| --- | --- | --- |
| [Maple trees pack (lowpoly, game ready, LODs)](https://sketchfab.com/3d-models/maple-trees-pack-lowpoly-game-ready-lods-b5d2833c258f4054a01ee2b4ef85adf0) | LOLIPOP | `枫_大`、`枫_中`、`枫_苗`。分离树皮与树叶材质，重配颜色。 |
| [Five Birch trees pack (lowpoly, LODs)](https://sketchfab.com/3d-models/five-birch-trees-pack-lowpoly-lods-08fe5117138e4fdaa7ca440ef1201e07) | LOLIPOP | `桦_高`、`桦_宽`。同上。 |
| [Reed Plants Pack](https://sketchfab.com/3d-models/reed-plants-pack-bc77ea5218e44f2dbc23b2a4aef0c898) | Nicholas-3D | `芦苇_1`、`芦苇_2`。选取部分植株。 |
| [Shipwrecked Boat](https://www.fab.com/listings/3ade308e-f346-418d-94fc-c0e0865dfe68) | Arhidrona | `搁浅渔船`。减面，重配材质。 |

## 有许可记录

| 原作 | 作者 | 许可 | 项目中的使用 |
| --- | --- | --- | --- |
| [Industrial Sawmill Conveyor Belt Metal Rusty 02](https://www.fab.com/listings/57805be2-f15d-4ba5-b4f3-7278813ed37a) | Quixel Megascans | [Fab Standard License](https://www.fab.com/eula) | `传送带` |
| [Wrinkled Tarp](https://www.fab.com/listings/b4cd9451-85e9-434e-ab18-8f5a7a3e1f5d) | Quixel Megascans | [Fab Standard License](https://www.fab.com/eula) | `帆布_法`，机修站白布的褶皱 |
| Coast Rocks 02、Coast Rocks 05、Coast Line 02 | Poly Haven | [CC0](https://polyhaven.com/license) | `海岸岩_甲`、`海岸岩_乙`、`岸线礁石` |
| Overhead Crane | Poly Haven | [CC0](https://polyhaven.com/license) | `行车葫芦` |
| Fern 02、Concrete Moss、Shell Floor 01、Damp Beach Sand 02 | Poly Haven | [CC0](https://polyhaven.com/license) | `蕨_1`、`蕨_2` 和地面的青苔、泥沙、湿沙贴图 |
| Cracked Salt Flat Ground | 3d.freegameui.net | CC0（按下载记录） | `盐壳_色` |

草叶、水纹、做旧噪声、地面总控图和帆布底色由本项目脚本生成。

## 2026-12-27 · 工业区表面细节

正式版沿用「首层车间」在本机归档的 [Poly Haven](https://polyhaven.com/license) 和 CGBookcase 材质。下面列出这次实际进入 [Furnace/Maps](../Assets/DarkWoods/Game/Art/HypnosRuins/Furnace/Maps/) 的来源。本机用材记录均为 CC0。源图经过裁切或降采样，按需保留底色并重组法线、粗糙度、金属度与灰皮高度通道。

| 用途 | 图组与来源 |
| --- | --- |
| 钢梁、压型板与锈层 | Oxide [Rusty Metal 04](https://polyhaven.com/a/rusty_metal_04)、Flake [Rust Coarse 01](https://polyhaven.com/a/rust_coarse_01)、Zinc [Worn Corrugated Iron](https://polyhaven.com/a/worn_corrugated_iron) |
| 混凝土、抹灰与砖 | Cast [Dirty Concrete](https://polyhaven.com/a/dirty_concrete)、Vein [Concrete Layers](https://polyhaven.com/a/concrete_layers)、Lime [Cracked Concrete Wall](https://polyhaven.com/a/cracked_concrete_wall)、Brick [Red Brick Plaster Patch 02](https://polyhaven.com/a/red_brick_plaster_patch_02) |
| 地面骨料、磨耗 | Grit [Gravel Embedded Concrete 02](https://polyhaven.com/a/gravel_embedded_concrete_02)、Floor [Worn Concrete Floor](https://polyhaven.com/a/worn_concrete_floor) |
| 叶脉表面 | Leaf_NR [Autumn Leaf 17](https://www.cgbookcase.com/textures/autumn-leaf-17)，Dorian Zgraggen，CGBookcase |

## 仍待核对 · 发布前要确认来源

下面这些包在本机没有找到许可文件或购买记录。游戏对外发行、或者把工程连同源素材交给别人之前，需要逐包查回来源。

| 本机目录 | 用到的内容 | 工程内位置 |
| --- | --- | --- |
| `09 Unity整包` · Warehouse - Abandoned Factory District 1.1（ScansFactory） | 厂墙、钢架、储罐、蒸汽机、阀门、混凝土地面贴图 | `Library/厂房` |
| `09 Unity整包` · Abandoned Industrial Factory Environment 1.0（LeartesStudios） | 厂房楼体、管道、爬梯、混凝土梁、路障 | `Library/厂区管件` |
| `09 Unity整包` · Post Apocalyptic World Pack 1.1 | 旧路灯 | `Library/废土件` |
| `01`、`02`、`04`、`06` 里 K 开头的 .blend（K012、K022、K023、K025 等） | 残楼、高楼、断桥、公交站、旧式岸吊、混凝土和钢材贴图 | `Library/城市楼体`、`Library/港口件`、`Meshes/楼` |
| `05 车辆` · abandoned-old-bus、burned-out-cars | 废弃公交、焚毁轿车 | `Library/港口件` |
| `07 植被` · highpoly_tree_model、hanging-plants-pack-lods-game-ready、grass_clumps_rbdoo_high | 橡树、常春藤、爬藤、地被 | `Meshes/植物` |
