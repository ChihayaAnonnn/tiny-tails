# TinyTails Windows 架构

Windows 客户端是[一个 .NET 10 项目](../windows/TinyTails.csproj)。指针模式和自主模式共享动画、物种策略和绘制路径。切换模式只更换桌宠控制器及其输入源。

## 1. 从哪里读起

```mermaid
flowchart TB
    App["Program.Run"] --> Model["Model · 设置与当前外观"]
    App --> Tray["Tray · 托盘与快捷键"]
    Tray --> Studio["Studio.Tick · WPF 主线程"]
    App --> Loop["Overlay.RunFrames · 桌宠线程"]
    Model --> Studio
    Model --> Loop
    Loop -->|指针模式| Ears["Ears · 全局鼠标采样"]
    Ears -->|MouseSample| Follow["Follower"]
    Loop -->|自主模式| Tracker["WindowTracker · 窗口平移"]
    Tracker -->|WindowSample| Auto["AutonomousController"]
    Auto --> Interaction["WindowInteraction · 追赶、接触、收尾"]
    Interaction --> Live["桌面 Animator"]
    Auto -->|自由活动| Live
    Follow --> Live
    Studio --> Preview["预览 Animator 或 WindowPreview"]
    Live --> Rig["AnimalRig + Rig.Build"]
    Preview --> Rig
    Rig -->|RigFrame| Paint["PetPainter.Draw"]
    Paint --> GPU["Renderer.Shared · D3D11"]
    GPU --> Views["DirectComposition · 分别提交到桌面和预览"]
```

图中下半段表示共享的代码路径。桌面和预览各自创建 `PetPainter` 和合成目标，各自构建 `RigFrame`。

| 想查的问题 | 入口与职责 |
| --- | --- |
| 谁启动和停止桌宠 | [Program.cs](../windows/Program.cs) 创建 `Model`、`Overlay`、`Tray`，由 `Model.Toggled` 控制桌宠线程。关闭 Studio 后托盘仍可运行。首次替换指针时才启动 `--guard`，以便进程被终止时恢复系统指针。 |
| 外观怎么同步 | [Model.cs](../windows/Model.cs) 持有设置和当前 [Style](../windows/Style.cs)。编辑时复制并替换样式，桌宠线程读取 `model.Current`。设置与自定义样式分别写入 `settings.json`、`styles.json`。 |
| 预览在哪里驱动 | [Studio.Tick](../windows/Studio.cs#L148) 播放动作，另可在设置页启动[推拉窗口预览](../windows/WindowPreview.cs)。[StudioShell.cs](../windows/StudioShell.cs) 组织布局和动作按钮，[TrayPanel.cs](../windows/TrayPanel.cs) 提供快捷设置。两者共用 [Theme.cs](../windows/Theme.cs) 和 [Controls.xaml](../windows/Themes/Controls.xaml)。 |
| 桌宠怎样显示在其他窗口之上 | [OverlayWindow.cs](../windows/OverlayWindow.cs) 管理 Win32 窗口、消息分发和销毁。[Overlay.cs](../windows/Overlay.cs) 中的 `PetLayer` 和 `PowerLayer` 使用置顶、点击穿透、不激活的窗口。桌面毛线球有独立的可点击窗口。 |
| 玩具、声音和特效在哪里 | [Toys.cs](../windows/Toys.cs) 编排宠物身边的玩耍动作与道具，桌面上可抛掷的 [Yarn](../windows/Overlay.cs#L539) 另有位置和速度。[Sounds.cs](../windows/Sounds.cs) 播放音效，[Effects.cs](../windows/Effects.cs) 画表情等装饰，[Powers.cs](../windows/Powers.cs) 驱动英雄粒子。 |

## 2. 模式与输入

[Model.SetMode](../windows/Model.cs) 保存选择并通知 [Studio](../windows/Studio.cs) 和 [TrayPanel](../windows/TrayPanel.cs) 中的 [ModePicker](../windows/Theme.cs)。缺省或无法识别的模式使用 `PetMode.Pointer`。Windows 专用标签由 [Lang.cs](../windows/Lang.cs) 合并 [WindowsStrings.json](../windows/WindowsStrings.json) 与共享语言包。

[Overlay.RunFrames](../windows/Overlay.cs#L307) 在独立的 STA 线程上分发 Win32 消息，维护宠物窗口、特效、毛线球和帧率。切换模式时沿用这些资源，按新显示器缩放换算脚底坐标，保留朝向。每个 [PetController](../windows/PetController.cs) 拥有独立的 `Animator`。

| 模式 | 输入与控制 | 退出时 |
| --- | --- | --- |
| 指针 | [Ears](../windows/Overlay.cs#L125) 汇总原始鼠标事件和系统状态。[Follower.step](../windows/Follower.cs#L27) 按原逻辑选择动作、计算指针跟随与步频。系统箭头替换由 [SystemPointer](../windows/Native.cs#L108) 管理。 | 注销鼠标输入并恢复修改过的指针。 |
| 自主 | [WindowTracker](../windows/WindowTracker.cs) 获取窗口移动样本。[AutonomousController.step](../windows/AutonomousController.cs) 负责自由行走、休息、玩耍和响应窗口。桌面毛线球单独处理用户的抓取。 | 在创建钩子的桌宠线程上释放监听器。 |

每次更新的时间步限在 1–50 毫秒。控制器先推进模拟，随后更新 [PowerLayer](../windows/Overlay.cs#L460) 和透明度，再由 [FrameClock](../windows/Frames.cs) 决定是否绘制。静坐、睡眠满足条件后可分别降到 15、5 FPS。窗口跟踪和接触判断独立于绘制频率。

## 3. 从动作到爪尖

| 环节 | 谁负责 | 调动作时看什么 |
| --- | --- | --- |
| 桌面位移 | [PetController.cs](../windows/PetController.cs) | `pos` 是脚底参考点。`heading` 控制面朝方向，`gait` 控制步频，`turnRate` 和 `push` 描述转身与加减速。 |
| 动作混合 | [Animator.step](../windows/Pose.cs#L154) | `target()` 求目标姿态，`Pose.Spring` 用最长约 1/240 秒的子步更新关节。每个 `Animator` 保存自己的关节速度、步态相位、[尾巴](../windows/TailMotion.cs)和[披风](../windows/Cape.cs)状态。 |
| 物种差异 | [AnimalRig.cs](../windows/AnimalRig.cs) | `RigRegistry` 按物种复用无状态策略。例如[猫](../windows/Cat.cs)采用交替步态，[兔子](../windows/Rabbit.cs)按起跳、腾空、落地组织动作。英雄沿用物种骨骼，双爪招式由 [HeroMoves.cs](../windows/HeroMoves.cs) 叠加。 |
| 投影与接触点 | [Rig.Build](../windows/Rig.cs#L243) | 局部三维姿态经过转向、挤压、抬升和投影，得到 [RigFrame](../windows/Rig.cs#L24)。其中有图元、两只前爪的趾端、后脚、胸、头、耳尖等坐标。 |
| 绘制 | [Still.Build](../windows/Still.cs#L23) → [PetPainter](../windows/Overlay.cs#L66) → [Renderer](../windows/Renderer.cs) | 桌面和预览共用 D3D11 路径。宠物主体每帧上限为 100 个图元，由 [cat.hlsl](../windows/cat.hlsl) 和 C# 缓冲区共同约束。自定义图片由 `Sticker` 单独绘制。 |

### GPU 绘制范围

[Renderer.PrepareRig](../windows/Renderer.cs) 按图元的两端和半径计算身体与投影的边界，按原顺序用平滑并集合并。范围包含轮廓、光晕、柔和阴影和子像素采样余量，向外对齐到 2 × 2 像素，保留着色器求导需要的相邻像素。交换链尺寸、分辨率和帧率策略保持不变。绘制前清除旧画面，已有粒子背景时保留背景。玩具、文字、骨骼等附加内容仍使用完整画布。

[cat.hlsl](../windows/cat.hlsl) 先检查图元能否影响当前像素的最近距离、轮廓融合和身体交叠线。中心采样为四个偏移采样保留候选图元，四个 32 位掩码覆盖全部 100 个图元。像素距某个图元的距离和当前最近距离都可能随采样点移动而变化，因此判断范围向外扩展了两倍最大采样偏移，并保留浮点余量。颜色变化明显的边缘仍按原有四个位置、顺序和权重采样。地面阴影只在可能露出的区域计算。

### 坐标怎样对齐

桌面窗口用屏幕像素，Y 向下。`PetController.pos` 用逻辑点，Y 向上。骨骼画布是 240 × 220，脚底原点在 (120, 58)，Y 向上。对于当前桌面绘制路径，可由[窗口摆放计算](../windows/Overlay.cs#L432)得到下式，忽略最后的像素取整。

```text
S = 显示器 DPI / 96
k = 宠物大小百分比 / 100 × shrink
屏幕 X =  (pos.x + (爪尖.x - 120) × k) × S
屏幕 Y = -(pos.y + (爪尖.y -  58) × k) × S
```

`RigFrame.Paw(Act.leftPaw)` 和 `Paw(Act.rightPaw)` 分别给出两侧的投影趾端，`Paw(Act.bothPaws)` 返回中点。各物种的掌垫到爪尖的偏移和爪尖绘制半径有所不同。检查贴边时要分别看两爪的外轮廓，只看中点会漏掉一只爪子悬空或穿过边框的情况。

## 4. 窗口移动检测

[WindowTracker.Sample](../windows/WindowTracker.cs) 只跟踪当前移动操作。WinEvent 回调记录开始与结束，桌宠线程采样 DWM 可见边界，读取失败时尝试普通窗口矩形。横向和纵向的对边位移都相等且确实发生移动，才算平移。拖动过程中短暂停下会保留接触。

自身窗口、缩放、最小化和无效几何不会产生平移样本。调整大小或跨 DPI 后需要重新取得同尺寸的移动样本。部分自绘标题栏不发送系统移动事件，可能无法触发。程序只移动自己的窗口。

## 5. 各物种怎样推拉窗口

[AnimalRig.Window](../windows/AnimalRig.cs) 提供物种专属的不可变 `WindowProfile`，定义接触点、惯性、步幅和支撑期。`CanBrace` 由物种是否提供这组参数决定。英雄复用对应物种的骨骼和参数。图片贴纸没有可贴边的爪子，只会漫游。

[WindowAnchor.Choose](../windows/WindowInteraction.cs) 在四条边上分别检查可见范围、圆角余量和宠物需要的站位空间。左右候选按可用高度判断，上下候选按可用宽度判断。开始拖动时先按距离选边，在最初 85 毫秒内观察移动方向，优先考虑与移动方向垂直的边。追赶开始后，接触点相对窗口的位置固定，反向时保留同一条边。

| 阶段 | 动作与物理反馈 |
| --- | --- |
| 观察与追赶 | 先转向，再按有上限的加速度追赶。根据剩余距离减速。短距离操作可能在追上前就结束。 |
| 接触 | 两只前爪逐渐贴住边框，`Grip` 控制贴合程度。身体相对移动边框做临界阻尼运动，急停产生短暂压缩或伸展。 |
| 左右两侧 | 各物种覆写 `BraceSide`，根据有符号的 `Load` 调整躯干倾斜、重心、耳朵和尾巴。反向时后脚倒退，前爪仍抵住同一侧。 |
| 上沿和下沿 | 复用指针模式中按住左键拖动时的 `Act.drag`。各物种通过 `Move` 保留原有拖拽步态，`Animator.WalkGait` 按窗口速度调节步频。上沿沿用俯身姿势，下沿将整个姿势旋转并抬高，让前爪挂在边框上。 |
| 松爪 | 高速甩脱、边界跳变或目标消失时释放，消耗剩余速度再回到自主活动。 |

在侧面，步频按水平速度、朝向和物种步幅修正，倒退使用负相位增量。高速超过步频上限时允许打滑。以猫为例，后脚在占周期 60% 的支撑期内沿身体局部坐标后移 31.2 个单位，每个周期对应 52 个单位。

弹簧更新后，[AnimalRig.Plant](../windows/AnimalRig.cs#L64) 在上下沿只修正两只前爪，保留躯干与后腿的自然运动。[Rig.Projection.Pin](../windows/Rig.cs) 沿相机平面移动爪尖，保持深度不变，再由 `Forepaw.Wrist` 反算腕部位置。贴边时计入前爪的绘制半径和描边宽度。

| 物种策略 | 在左右两侧推拉时的动作特点 |
| --- | --- |
| [CatRig](../windows/Cat.cs) | 后爪交替迈步，推时肩膀前倾，拉时降低臀部、抬起下巴。 |
| [FoxRig](../windows/Fox.cs) | 保持低重心，用长尾平衡身体。 |
| [DogRig](../windows/Dog.cs) | 后脚快速交替，尾巴随步伐摇摆。 |
| [RabbitRig](../windows/Rabbit.cs) | 两只后脚同步蹬跳，长耳稍后跟随身体摆动。 |
| [BearRig](../windows/Bear.cs) | 宽掌撑住边框，步伐缓慢，急停时重心明显前移。 |

## 6. 调试与验证

- 在 Studio 切换到自主模式，选择任一动物或英雄，打开 **设置 → 预览推拉窗口**，选择 **侧面**、**上方** 或 **下方**。预览把重复轨迹送入独立的自主控制器，切换动物时保留预览方向。可叠加骨骼，点击其他动作或拖动旋转即可退出。
- [WindowMotionTests 和 VerticalWindowTests](../windows/SelfTest.cs#L205) 在 30、60、180 Hz 下重放四条边上的移动、停顿和反向，检查掌垫与爪尖间隙、支撑期滑步、松爪和缩放换算。界面测试覆盖托盘与 Studio 切换和三种推拉预览。
- 使用 `--frame-trace` 启动时，[frames.csv](../windows/FrameTrace.cs) 记录每次绘制的 CPU 耗时和 GPU 时间戳，单位为微秒。`simulation_us` 只包含 `power.Step`。
- [GpuTimer](../windows/GpuTimer.cs) 异步读取较早帧的时间戳。用 `pet_gpu_start_us` 对应之前一行的 `start_us`，读取同一对数据中的 `pet_gpu_us`。测量范围包括桌宠主体和附加图层，不含 Present、独立英雄特效窗口、Studio 和系统合成。查询未完成、设备不支持或时间戳无效时两列留空，统计时排除空值。静帧复用不发起新查询。

实际测试按仓库指引隔离配置。`--logictest` 会改动当前用户的启动项，运行后要恢复原值。`--studiotest --offscreen` 用于界面回归。`--screentest` 会发送真实桌面输入，窗口轨迹回放无需依赖它。
