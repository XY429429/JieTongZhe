# 借瞳者

[在 Unity Play 试玩](https://play.unity.com/en/games/a49f1a81-bb04-4da4-b969-df045dbd7c5a/5ycf556z6icf) · 电脑键鼠

为找回妹妹，岚向守瞳人借来一双能看穿迷雾的眼睛。每一次开眼都会消耗生命。穿过钟楼和镜街后，玩家将在无相之庭迎战无相。

## 在 Unity 中运行

1. 克隆仓库，在 Unity Hub 添加仓库根目录。工程版本为 Unity 2022.3.62f3c1。
2. 等待包管理器解析依赖、导入资源。
3. 打开 `Assets/JT/Scenes/Title.unity`，点击 Play。从「章节选择」可以直接进入某一幕。

| 操作 | 按键 |
| --- | --- |
| 跳跃、二段跳 | 空格 |
| 滑铲、冲刺 | S、Shift |
| 挥刀 | J 或鼠标左键 |
| 开启慧眼 | 按住 K 或鼠标右键 |
| 首领战移动 | A、D |
| 暂停 | Esc |

## 构建

安装对应平台的 Unity Build Support 模块。在编辑器的「借瞳者」菜单中选择「4 打包 Windows」或「5 打包 WebGL 网页版」。输出分别为 `Build/借瞳者.exe` 和 `Build/WebGL/`。网页构建会重新生成 `Build/WebGL/`，请先另存需要保留的版本。

## 工程结构

- `Assets/JT/Scripts/Player` 存放移动、战斗、慧眼和角色骨骼动画。
- `Assets/JT/Scripts/Boss` 和 `Assets/JT/Scripts/FX` 存放首领招式、伤害判定与特效。
- `Assets/JT/Resources/Painted` 存放场景、角色与界面插画。
- `Assets/JT/Editor` 存放关卡生成和构建工具。
- `Packages` 与 `ProjectSettings` 记录依赖和项目配置。
