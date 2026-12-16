# OpenWeiss

> 基于 **Godot 4.8 (.NET / C#)** 实现的 **Weiß Schwarz（黑白双翼）** 离线 3D 卡牌对战与规则引擎工程。

## 特性概览

- **纯 C#（.NET 10 / Godot 4.8 Mono）实现**：战斗规则内核、卡效解析器、CPU AI、3D 牌桌渲染、界面动效与音频系统均由 C# 编写。
- **完整离线游玩流程**：
  - **序章剧情（Story）**：多段式剧情演出、立绘与道具展示框、分支选择及剧情对战衔接。
  - **11 节交互式新手教学（Tutorial）**：覆盖 537 个教学步骤与 49 处实操交互，支持按课程顺序连续学习或目录跳转。
  - **自由对战（Free Fight）**：内置 12 副自由对战卡组与 2 副剧情卡组，支持猜拳决定先后攻、同步换牌（Mulligan）、3D 牌桌对战与结算统计（WSP）。
  - **多语言界面**：内置简体中文（`zh-CN`）、日语（`ja`）、英语（`en`）、韩语（`ko`）、西班牙语（`es`）五语切换。
- **3D 立体牌桌与交互体验**：
  - 3D 牌桌光影、边缘灯带律动与事件染色、立体牌堆厚度、3D 双面翻牌、粒子爆裂与阻尼震屏。
  - 支持点击与左键拖拽出牌（带目标槽位高亮与贝塞尔瞄准光束）、前排悬停攻击预览、卡牌详情与对战日志查看。

## 环境要求

- [.NET 10 SDK](https://dotnet.microsoft.com/)
- Godot 4.8 (.NET / Mono) 编辑器（支持 `Godot.NET.Sdk/4.8.0-beta`）
- 支持 OpenGL 3.3+（GL Compatibility 渲染模式）的显卡环境

## 快速开始

1. 克隆仓库并还原/编译 C# 工程：

```bash
dotnet build WsoGodot.sln --nologo
```

> 若使用本地/测试版 Godot 4.8 Mono 且 `Godot.NET.Sdk/4.8.0-beta` 未发布至 NuGet.org，请先将编辑器自带的 `GodotSharp/Tools/nupkgs` 目录添加为本地 NuGet 源：
> `dotnet nuget add source "<你的Godot目录>/GodotSharp/Tools/nupkgs" --name GodotLocal`

2. 使用 Godot 4.8 (.NET) 编辑器打开项目根目录下的 `project.godot`：
   - 首次打开会自动导入图像、音频与场景资源。
   - 导入完成后在编辑器内按 `F5`（或通过命令行 `godot --path .`）即可运行。

3. 首次启动会进入语言选择界面，使用方向键或鼠标选择语言后进入标题界面。用户设置、剧情进度与对战结算记录保存在 Godot 的 `user://` 目录中。

## 基本操作

| 功能 | 操作方式 |
| --- | --- |
| 菜单与选牌 | 方向键 / 鼠标移动与点击，`Enter` 确认，`Esc` 返回，选牌页按 `L` 打开筛选 |
| 换牌 / 回合末弃牌 | 点击手牌切换选中状态，或方向键定位 + `Space` 切换选中，`Enter` 提交 |
| 出牌与发动 | 点击手牌再点目标位置，或左键按住手牌直接拖至舞台槽位 / 牌桌上方 |
| 攻击阶段 | 悬停或选中前排竖置角色查看攻击预览，选择正面 / 侧面 / 直接攻击 |
| 查看信息 | `I` 查看焦点卡牌详情，右键查看公开卡或可查阅牌堆（牌堆内右键关闭） |
| 界面快捷操作 | `H` 收放手牌，`L` 打开对战日志，`O` 打开战斗内设置 |
| 取消 / 关闭 | `Esc` 取消当前选位、拖拽或关闭弹窗 |

## 目录结构

```text
.
├── audio/          # 音频播放控制与音效/语音/BGM 资源
├── battle/         # 离线战斗规则引擎、触发结算、能力解析器、CPU 策略与结算账本
│   ├── abilities/  # 通用能力解析与各作品卡池效果实现
│   └── cpu/        # CPU 出牌与对局决策策略
├── cards/          # 卡牌数据库与预设卡组定义
├── original/       # 公共界面图集与字体资源
├── screens/        # 各业务界面与 3D 牌桌场景
│   ├── deck_select/
│   ├── fight/      # 3D 场地、HUD 交互、演出队列与卡牌详情/日志
│   ├── fight_menu/
│   ├── language/
│   ├── main_menu/
│   ├── options/
│   ├── result/
│   ├── story/
│   ├── title/
│   ├── tutorial/   # 11 节新手课程与教学牌桌
│   └── vs/
├── ui_runtime/     # 自定义图集动画、窗口与多语言字体渲染运行时
├── WsoGodot.csproj
├── WsoGodot.sln
└── project.godot
```

## 声明

本项目仅用于技术学习、规则引擎研究与 Godot C# 客户端架构探索。Weiß Schwarz 及相关作品角色、美术与音频素材版权归 Bushiroad 及各原版权方所有。
