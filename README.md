# TinyTails（小尾巴）

**简体中文** · [English](README.en.md)

挑一只桌面小伙伴陪着你的鼠标。可以是小猫、狐狸，也可以是一只跟着鼠标越跳越快的兔子。

TinyTails 基于 [brocketdesign 的 Cat Cursor](https://github.com/brocketdesign/cat-cursor) 开发。[Mac 版](#在-mac-上构建)和 [Windows 版](#在-windows-上构建)都支持指针跟随、自主漫游、推拉窗口、五种动物的专属步态和自适应渲染。下方的原版下载不包含这些更新。

![小动物们边跑边说话](docs/demo.gif)

## 下载原版 Cat Cursor

**[下载 Mac 版](https://github.com/brocketdesign/cat-cursor/releases/latest/download/Cat-Cursor.zip)** · 需要 macOS 14 或更高版本，支持 Apple 芯片和 Intel 处理器

**[下载 Windows 版](https://github.com/brocketdesign/cat-cursor/releases/latest/download/Cat-Cursor-Windows.zip)** · 支持 Windows 10 和 11，Windows 版推出不久，测试相对较少

[观看演示视频](https://github.com/brocketdesign/cat-cursor/releases/latest/download/cat-cursor-square.mp4)

## 在 Mac 上安装

1. 下载并打开 ZIP 压缩包，将 **Cat Cursor** 拖到「应用程序」文件夹。
2. 打开 **Cat Cursor**。由于应用尚未在 Apple 注册（注册需要付费开发者账号），macOS 会在首次打开时阻止它运行。
3. 打开 **系统设置 → 隐私与安全性**，向下滚动，点击 **仍要打开**。这一步只需操作一次。

## 在 Windows 上安装

1. 下载 ZIP 压缩包，右键点击它，选择 **全部解压缩**。
2. 打开 **Cat Cursor.exe**。由于应用没有数字签名（签名需要付费证书），Windows 可能会弹出蓝色警告窗口。确认文件来源可信后，点击 **更多信息 → 仍要运行**。

如果使用 TinyTails 的框架依赖版本，请先安装 [Windows x64 版 .NET 10 桌面运行时](https://dotnet.microsoft.com/download/dotnet/10.0)。

小猫图标会出现在任务栏时钟旁边。按 **Ctrl + Alt + Shift + C** 可以开启或关闭小猫。要移除应用，先从图标菜单中退出，再删除应用文件。

## 如何关闭小猫

应用不会请求任何权限，也不会联网。在 Mac 上，按 **Control + Option + Command + C** 或使用菜单栏图标即可关闭小猫。退出应用后，鼠标指针会恢复成普通箭头。

## 小动物会做什么

![小动物对各种操作的反应](docs/reactions.png)

点击鼠标、滚动滚轮时会响起轻柔的音效，小动物打呼噜或晕乎乎地摔倒时也有配音。每种动物还有自己的叫声。你可以在应用图标的菜单中开关音效，也可以在 **光标** 选项卡中调节音量。

同一个菜单里还有个毛线球，你可以把它扔到屏幕上，让小猫去追。

## 玩具

![小猫拨弄毛线球、跟踪发条老鼠、扑打羽毛、抱着毛绒小鱼](docs/toys.png)

鼠标静止几秒后，小猫就会自己玩起来。你可以在 **光标** 选项卡中为它挑选毛线球、发条老鼠、羽毛或毛绒小鱼，也可以选 **随机** 或 **不玩**。

## 12 个角色

![内置的 12 个角色](docs/characters.png)

## 6 位超级英雄

![Voltpaw、Emberfox、Frostbun、Bouldor、Duskclaw 和 Novahound](docs/heroes.png)

快速移动鼠标或点击，就能看到它们分别召唤闪电、火焰、冰霜、地震、暗影烟雾和星光。你可以在 **样式** 一栏的末尾找到这 6 位英雄，也可以给自己的角色披上披风、穿上英雄服，或赋予它一项超能力。

在 Windows 上，按鼠标中键或在 Studio 里选择 **双爪**，就能触发当前超能力的专属动作。打开 **显示骨骼** 可以观察四肢、耳尖、尾巴和披风的运动。

[看看它们如何施展超能力](https://www.youtube.com/shorts/15-0VEQwVsY)

## 选择语言

![语言选择器，每种语言都有自己的喵喵声](docs/languages.png)

应用支持英语、简体中文、法语、日语和西班牙语，默认跟随系统语言。点击窗口顶部的对话气泡即可切换语言。

找不到你想用的语言？点击对话气泡，选择 **创建语言…**，就能得到一个待翻译的小文本文件。翻译完成后，选择 **添加语言…** 即可立即使用。想把译文分享给大家，可以参考[翻译指南](Languages/README.md)。

## 定制自己的角色

你可以调整配色、花纹、眼睛、耳朵、尾巴和配饰，也可以用任意表情符号或自己的图片，或者点击 **随机生成** 试试手气。应用图标也会跟着角色一起变。

设置界面有两种外观，分别是红色的 **毛线** 和金色的 **猫咪部件**。在窗口顶部即可切换。

![设置界面的两种外观](docs/make-your-own.png)

## 自行构建

### 在 Mac 上构建

需要 macOS 14 或更高版本及 Xcode 命令行工具。运行 `./build.sh --no-install` 会重新生成 `build/`，包含支持 Apple 芯片和 Intel 的 `TinyTails.app` 及 `TinyTails.zip`。用 `open build/TinyTails.app` 启动。省略 `--no-install` 会安装到 `~/Applications`。

在 Studio 右上方或菜单栏选择 **自主模式**，拖动其他应用的普通窗口。宠物会追赶并贴住窗口边缘，松手后继续漫游。短距离拖动可能在宠物追上前就结束。贴纸只会漫游。窗口检测仅读取窗口位置和大小等信息，不读取窗口内容，也不会移动其他应用的窗口。

在 **设置** 中可以预览三种推拉动作、选择玩具、调节音量，并分别设置桌面和预览帧率。新用户默认静音。英雄的双爪招式可用鼠标中键或 Studio 里的 **双爪** 触发。

| 文件 | 功能 |
|---|---|
| `Pose.swift` | 角色动作 |
| `Rig.swift` | 角色骨骼 |
| `Renderer.swift` | GPU 渲染 |
| `Follower.swift` | 角色对鼠标操作的反应 |
| `Style.swift` | 内置角色 |
| `Powers.swift` | 超级英雄的能力 |
| `Toys.swift` | 玩具及其玩法 |
| `Play.swift` | 两种设置界面和 Mac 菜单 |
| `Lang.swift` | 多语言支持，每种语言在 `Languages/` 目录下各有一个文件 |

### 在 Windows 上构建

在 Windows 上安装 .NET 10 SDK，然后在仓库根目录运行 `dotnet build windows -c Release`。运行此版本时，请将 `windows/bin/Release/net10.0-windows/` 下的文件保留在同一目录中。

要生成带有应用图标的 Windows x64 单文件可执行程序，请在构建完成后，从仓库根目录运行以下 PowerShell 命令。

```powershell
Start-Process 'windows/bin/Release/net10.0-windows/TinyTails.exe' -ArgumentList '--icon', 'windows/cat.ico' -Wait
dotnet publish windows -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o windows/out
```

首次启动时，如果 `%APPDATA%\TinyTails` 尚不存在，TinyTails 会从 `%APPDATA%\Cat Cursor` 复制设置、自定义样式、图片和已添加的语言，原文件会保留。

`windows/out/TinyTails.exe` 需要 .NET 10 桌面运行时。如果希望把运行时一起打包，可将 `--self-contained false` 替换为 `--self-contained true -p:IncludeNativeLibrariesForSelfExtract=true`。这样生成的文件会更大，但无需另行安装运行时。

### Mac 版的样式、测试与素材

首次启动会从 Cat Cursor 导入偏好设置、样式、图片和语言，保留原始文件。TinyTails 的自定义样式保存在 `~/Library/Application Support/TinyTails/styles.json`。添加 `--frame-trace` 启动参数后，会在同一目录生成 `frames.csv`，记录桌宠绘制提交前的 CPU 耗时和可用的 Metal GPU 耗时。

运行 `./build.sh --test` 会重新构建通用二进制文件并在临时配置中执行无界面测试。在有桌面环境的 Mac 上，先运行 `./build.sh --no-install`，再运行 `TINYTAILS_DIR=$(mktemp -d) build/TinyTails.app/Contents/MacOS/TinyTails --logictest`，可同时检查菜单和音频播放。

`promo/` 目录中的工具用于生成演示视频和图片，`promo/sound.py` 用于制作所有音效和音乐。

## 致谢

感谢 [brocketdesign](https://github.com/brocketdesign/cat-cursor) 从零创作了原版 Cat Cursor 的代码和美术素材。原作的灵感来自 [bitan paul (@bitan_builds)](https://x.com/bitan_builds/status/2136065279038029899) 提出的「Cat cursor」创意。
