# 击破反馈的素材来源

[游戏素材目录](../Assets/DarkWoods/Game/Art/Blast/)内的序列图和混音使用 [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) 来源。下表中的中文方案名、音画配对、混音和播放参数由本项目制作。

## 图像

Thomas Iché（Unity Technologies）在 [Free VFX image sequences and flipbooks](https://unity.com/blog/engine-platform/free-vfx-image-sequences-flipbooks) 发布的 CC0 序列。使用下载包中的 TGA 图集，文件名与下表对应。游戏在运行时叠加冲击环、破片，按方案调整颜色、尺寸与播放速度。

## 声音

[Kenney · Sci-fi Sounds](https://kenney.nl/assets/sci-fi-sounds) 采用 CC0。采样来自 [Open Game SFX Index 的镜像](https://github.com/Mcamento8/open-game-sfx-index/tree/34bbe8b525b5ceff3804915ea745532af11f6055/audio/sci-fi-sounds)，另见[来源清单](https://github.com/Mcamento8/open-game-sfx-index/blob/34bbe8b525b5ceff3804915ea745532af11f6055/SOURCES.md)。使用 `explosionCrunch`、`impactMetal`、`laserLarge` 各组的 `_000.ogg` 至 `_004.ogg`。裁去前导静音、调整音高与包络，加入合成低频、短噪声和部分延迟二次冲击，输出与图集同名的 44.1 kHz、16 位单声道 WAV。

| 编号 | 游戏方案 | 图集与混音文件名 | explosionCrunch 主音 | impactMetal | laserLarge | 二次冲击 |
| --- | --- | --- | --- | --- | --- | --- |
| 01 | 破片短爆 | Explosion00 | 000 | 000 | 001 | — |
| 02 | 重装殉爆 | Explosion01 | 002 | 001 | 002 | 001 |
| 03 | 熔芯喷发 | Explosion02 | 003 | 002 | 003 | — |
| 04 | 电弧闪爆 | Explosion01-light | 001 | 003 | 004 | — |
| 05 | 钢壳崩解 | Explosion01-nofire | 004 | 004 | 000 | — |
| 06 | 深海脉冲 | Explosion01-light-nofire | 003 | 000 | 001 | 001 |
| 07 | 燃气爆燃 | FireBall01 | 001 | 001 | 002 | — |
| 08 | 余烬翻卷 | FireBall02 | 004 | 002 | 003 | 003 |
| 09 | 等离子火球 | FireBall03 | 002 | 003 | 004 | — |
| 10 | 反应堆过载 | FireBall04 | 004 | 004 | 000 | 001 |

