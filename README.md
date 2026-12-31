# TinyTails（小尾巴）

**简体中文** · [English](README.en.md)

在 Windows 或 macOS 上养一只桌宠。它可以跟着鼠标跑，也可以自己散步、打盹，在你拖动窗口时跑来帮忙。

![Studio 推拉窗口演示，橘猫在侧面推拉，兔子趴在上沿，狐狸用前爪挂在下沿](docs/window-help.gif)

[下载源码 ZIP](https://github.com/ChihayaAnonnn/tiny-tails/archive/refs/heads/main.zip) · [在 Windows 上运行](#在-windows-上构建) · [在 Mac 上运行](#在-mac-上构建) · [更多角色动图](docs/demo.gif)

## 两种模式

可以在 Studio、Windows 系统托盘或 Mac 菜单栏切换模式。TinyTails 会记住你的选择。

- **指针模式**是默认模式。宠物跟着鼠标跑，点击、拖拽和滚动时都有不同的反应。
- **自主模式**让宠物自己走动、玩耍和休息，系统指针保持原样。按住窗口标题栏来回拖动，看看它怎么从推变成拉。窗口始终由你控制。

猫、狐狸、狗、兔子和熊各有自己的步态，6 位超级英雄也会来帮忙。图片贴纸只会漫游。

想看看不同角度的动作？选一只小动物或一位超级英雄，切到自主模式，打开 **设置 → 预览推拉窗口**，试试 **侧面**、**上方** 和 **下方**。

在 **设置** 里可以分别调整桌宠和 Studio 预览的帧率上限。Windows 版还优化了 GPU 绘制，在相同帧率下减少了显卡开销。

## 小动物会做什么

![指针模式下，小猫跟随鼠标、伸爪点击、翻滚和打盹](docs/reactions.png)

在 **设置** 里打开音效，就能听到点击声、呼噜声和每种动物的叫声。还可以从托盘或菜单栏扔出一个毛线球。

### 玩具

![小猫拨弄毛线球、追发条老鼠、扑打羽毛、抱着毛绒小鱼](docs/toys.png)

鼠标静止一会儿，或是自主散步结束后，宠物可能会自己玩起来。可以在 **设置** 里挑一种玩具，也可以选 **随机** 或 **不玩**。

## 邦布「伊埃斯」（仅 macOS）

在 Studio 左侧的 **样式** 列表底部，可以找到《绝区零》中的邦布 **伊埃斯** 和机器人 **小邮差**。它们会跟着鼠标跑，在你点击或拖拽时伸手帮忙。切到自主模式后，它们会散步、玩耍和打盹，暂不参与窗口推拉。

![伊埃斯转身、走路、跳起打招呼和伸手点击，最右侧同步显示骨骼](docs/eous.webp)

选中伊埃斯，拖动预览区旋转角色。手臂自然下垂，手尖向两侧微弯，转到侧面就能看到完整的白叉。

- 打开 **显示骨骼**，再点 **说话** 或 **双手**，看脊柱、长耳、手臂和领巾怎样弯曲、回弹。开启音效后，伊埃斯跳起来说「嗯呢！」时还会发出两声合成音。
- 在 **屏幕 → 预览表情** 里试试圆环、尖角、笑眼、闭眼和等待五种表情。
- 在 **外壳** 里给外套和领巾换色，在 **体型** 里调整头身比例、耳长、腿长和腿粗。

## 12 个基础角色

![Windows 和 macOS 共有的 12 个基础角色](docs/characters.png)

## 6 位超级英雄

![Voltpaw、Emberfox、Frostbun、Bouldor、Duskclaw 和 Novahound](docs/heroes.png)

在指针模式下按鼠标中键，或在 Studio 里选 **双爪**，就能触发英雄的专属招式。打开 **显示骨骼**，还可以看看四肢、耳朵、尾巴和披风怎么一起动。

[观看超能力演示](https://www.youtube.com/shorts/15-0VEQwVsY)

## 定制自己的角色

在 Studio 里调整配色、花纹、五官、体型和配饰，给宠物加上披风或超能力。也可以导入自己的图片、使用表情符号，或点击 **随机生成** 试试手气。

窗口顶部可以切换红色的 **毛线** 和金色的 **猫咪部件** 两种[界面外观](docs/make-your-own.png)。

### 调整四肢（仅 macOS）

Mac 版的五种动物和六位超级英雄都有了更圆润的腿型和更大的爪子。打开 **Studio → 体型 → 四肢**，可以分别调整**腿长**（75%–130%）、**腿粗**（70%–140%）和**爪子大小**（75%–150%）。每条滑杆同时作用于四肢，拖动时可以实时预览。

![同一只橘猫的短腿大爪、默认造型和修长细腿，图中数值依次为腿长、腿粗和爪子大小](docs/limbs-zh.png)

双击滑杆可将该项恢复到 100%，点击 **恢复默认** 可重置四肢的全部三项设置。调整会随样式自动保存。首次编辑内置角色时，Studio 会创建一个副本。

## 选择语言

应用默认跟随系统语言，支持简体中文、英语、法语、日语和西班牙语。点击窗口顶部的[语言选择器](docs/languages.png)即可切换。

想添加一种语言？选择 **创建语言…**，翻译生成的文本文件，再用 **添加语言…** 导入。欢迎参考[翻译指南](Languages/README.md)分享译文。

## 开关桌宠

| 平台 | 快捷键 |
| --- | --- |
| Windows | `Ctrl + Alt + Shift + C` |
| macOS | `Control + Option + Command + C` |

也可以从系统托盘或菜单栏开关桌宠。退出应用后，系统指针会恢复原样。

## 自行构建

自主模式和窗口互动已包含在 `main` 分支中。解压[源码压缩包](https://github.com/ChihayaAnonnn/tiny-tails/archive/refs/heads/main.zip)，或用 Git 克隆仓库，然后在项目根目录运行对应平台的命令。

首次启动时，TinyTails 会导入已有的 Cat Cursor 设置、自定义样式、图片和语言，保留原文件。

### 在 Windows 上构建

安装 .NET 10 SDK 后运行以下命令。

```powershell
dotnet run --project windows -c Release
```

<details>
<summary>构建单文件程序和查看开发文档</summary>

先运行 `dotnet build windows -c Release`，再生成图标并打包。

```powershell
Start-Process 'windows/bin/Release/net10.0-windows/TinyTails.exe' -ArgumentList '--icon', 'windows/cat.ico' -Wait
dotnet publish windows -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o windows/out
```

`windows/out/TinyTails.exe` 需要 [Windows x64 版 .NET 10 桌面运行时](https://dotnet.microsoft.com/download/dotnet/10.0)。要一起打包运行时，可将 `--self-contained false` 替换为 `--self-contained true -p:IncludeNativeLibrariesForSelfExtract=true`。

用户设置保存在 `%APPDATA%\TinyTails`。双模式、窗口交互、骨骼动画和渲染的实现见 [Windows 架构说明](docs/windows-architecture.md)。

</details>

### 在 Mac 上构建

需要 macOS 14 或更高版本及 Xcode 命令行工具。

```sh
./build.sh --no-install
open build/TinyTails.app
```

构建会生成支持 Apple 芯片和 Intel 处理器的 `TinyTails.app` 和 `TinyTails.zip`。省略 `--no-install` 会安装到 `~/Applications`。

关闭 Studio 窗口后，桌宠会继续运行。点击 Mac 菜单栏里的角色图标，可以重新打开 Studio、切换模式或退出 TinyTails。

<details>
<summary>Mac 版源码、测试与素材</summary>

| 文件 | 功能 |
|---|---|
| `Pose.swift` | 角色动作 |
| `AnimalRig.swift`、`Rig.swift` | 角色注册、骨骼组装与投影 |
| `Eous.swift`、`EousMotion.swift`、`EousLimbs.swift` | 伊埃斯的骨骼、步态、摆臂与点击落点 |
| `EousFlex.swift`、`EousSpine.swift`、`EousShader.swift` | 关节回弹、躯干弯曲和 Metal 绘制 |
| `Biped.swift`、`Pip.swift`、`PipShader.swift` | 小邮差的动作、骨骼和绘制 |
| `Renderer.swift` | GPU 渲染 |
| `Follower.swift` | 角色对鼠标操作的反应 |
| `AutonomousController.swift` | 自主模式下的散步、玩耍和休息 |
| `WindowTracker.swift` | 跟踪拖动中的窗口位置 |
| `Frames.swift` | 帧率控制 |
| `Style.swift` | 内置角色 |
| `Powers.swift` | 超级英雄的能力 |
| `Toys.swift` | 玩具及其玩法 |
| `Play.swift` | 两种设置界面和 Mac 菜单 |
| `Lang.swift` | 多语言支持，每种语言在 `Languages/` 目录下各有一个文件 |

TinyTails 的自定义样式保存在 `~/Library/Application Support/TinyTails/styles.json`。添加 `--frame-trace` 启动参数后，会在同一目录生成 `frames.csv`，记录桌宠绘制提交前的 CPU 耗时和可用的 Metal GPU 耗时。

运行 `./build.sh --test` 会重新构建通用二进制文件并在临时配置中执行无界面测试。在有桌面环境的 Mac 上，先运行 `./build.sh --no-install`，再运行 `TINYTAILS_DIR=$(mktemp -d) build/TinyTails.app/Contents/MacOS/TinyTails --logictest`，可同时检查菜单和音频播放。

`promo/` 目录中的工具用于生成演示视频和图片，`promo/sound.py` 用于制作所有音效和音乐。

</details>

## 致谢

感谢 [brocketdesign](https://github.com/brocketdesign/cat-cursor) 从零创作了原版 Cat Cursor 的代码和美术素材。原作的灵感来自 [bitan paul (@bitan_builds)](https://x.com/bitan_builds/status/2136065279038029899) 提出的「Cat cursor」创意。

<details>
<summary>下载和安装原版 Cat Cursor（不含 TinyTails 的自主模式和窗口互动）</summary>

[下载 Mac 版](https://github.com/brocketdesign/cat-cursor/releases/latest/download/Cat-Cursor.zip) · [下载 Windows 版](https://github.com/brocketdesign/cat-cursor/releases/latest/download/Cat-Cursor-Windows.zip) · [观看原版演示](https://github.com/brocketdesign/cat-cursor/releases/latest/download/cat-cursor-square.mp4)

- **macOS 14 及以上**　解压后将 **Cat Cursor** 拖到「应用程序」。如果首次启动被系统阻止，请先确认来源可信，再到 **系统设置 → 隐私与安全性** 中选择 **仍要打开**。
- **Windows 10 和 11**　解压后运行 **Cat Cursor.exe**。如果系统提示应用未签名，请先确认来源可信，再选择 **更多信息 → 仍要运行**。

</details>
