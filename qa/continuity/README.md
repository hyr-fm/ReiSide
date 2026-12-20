# 复测 2.0.1 的散步、气泡与换装

在 64 位 Windows 的 PowerShell 中进入源码根目录。普通编译与 C# 测试只需 .NET Framework 4.8。确认正在检查自己信任的程序，测试工具会加载传入的 EXE 并执行其中的代码。

```powershell
.\build.ps1
$exe = (Resolve-Path -LiteralPath '.\dist-v2.0.1\凌波丽桌宠.exe').Path
$old = (Resolve-Path -LiteralPath '.\release\凌波丽桌宠.exe').Path
```

最后一行仅供跨版比较，按实际位置指定单独保存的 2.0 正式版。源码包内没有旧版可执行文件。使用说明和常规自测见根目录的「编译说明.txt」。

## 检查已有程序

`Run.ps1` 将探针编译到本目录下以 `-Label` 指定的子目录，输出日志、采样表或图像。相同标签会覆盖同名的测试结果。内置测试模式不连接正式档案和托盘。不同的跨天与关系接续测试使用独立的虚构资料。

```powershell
foreach ($test in 'Speech','Desktop','Motion','Stop','Floor','Experience') {
  .\qa\continuity\Run.ps1 -Test $test -InputExe $old -Label original -Baseline
  .\qa\continuity\Run.ps1 -Test $test -InputExe $exe -Label current
}
foreach ($test in 'Range','Practice','Path','Seams','Fit') {
  .\qa\continuity\Run.ps1 -Test $test -InputExe $exe -Label current
}
.\qa\continuity\Run.ps1 -Test Migration -InputExe $exe -PreviousExe $old -Label current
```

| 检查项 | 如何解释 |
| --- | --- |
| Speech、Range | 记录整句文字的位置、文字区域像素、字框和人物的间距。覆盖呼吸、走动、翻书、睡觉、伸展、刚收起就换长句和意外切换姿势。额外的渲染倍率为离屏采样。 |
| Desktop | 创建全透明、无焦点的原生窗口，使用实际系统缩放测量屏幕坐标。记录文字上沿和窗口相对位移。此项需要图形桌面环境，未捕获桌面内容。 |
| Motion、Path、Seams | 比较侧面头部轮廓、步幅与两脚支撑。测量地面接触时采用脚掌中段，以避开摆动脚交叠。透明区域检查可发现分离的手脚或接缝。 |
| Stop、Floor | 在起身、转身、行走和暂停时叫停。另用固定随机种子触发正常的抱膝结尾，检查五个屈膝姿势及起身，输出 floor.png 和 floor.csv。 |
| Fit | 在同一倍率采样六种外观的头宽、头发色调和局部对比度。面部、衣长与细节还应在回放中逐幅看。 |
| Practice | 走程序内的坐标命中、点击队列、换帽、抱枕和停止指令，不向真实桌面注入输入。 |
| Experience | 用虚构资料、程序提供的时钟及输入空闲时长测试日常。跨天只移动虚构记录的日期。涵盖持续输入、短暂停顿、专注、无回应、离开、重开与主动说出近况。 |
| Migration | 让 2.0 写入虚构聊天档案，用 2.0.1 打开。设置通过内存中的字典交接，核对昵称、喜好、好感度、服饰、缩放与提醒。 |

单独检查散步可运行 `.\qa\stroll-faces\CheckStride.ps1 -InputExe $exe`。

## 动作与素材

- 原始图集和校准图集分别由 `art/stroll.sha256` 和 `art/continuity.sha256` 校验。常规构建使用已校准的图集。
- 需要重新生成时先在副本中运行 `.\qa\continuity\Bake.ps1`。它会写入 `art/continuity` 和校验清单。`Cloth.cs` 处理衣色、裙摆、头部比例和画面精细度。`RigBake.cs` 切分手臂、衣摆和腿。`FloorBake.cs` 从起坐图中分离凳子，再用同一幅画的躯干、膝盖、袖口和裙摆生成两个更低的姿势。
- `src/SideModel.cs` 中的关节坐标与离线分层共用。运行时按实际路程计算步态，不在两帧之间交叠人物。换底图时需要重查轮廓、膝盖、脚踝和视线。
- 测试工具 `BuildStage.ps1` 仅用于手动调试。它在已有正式版程序副本的标签目录里编译独立的可见动作面板，打开后会在同目录记录面板内的操作。它不随分享版发布，也不参与自动试玩结论。

## 前后回放

需要本机 Node.js、可供 Node 加载的 `sharp`、`playwright` 和支持 WebCodecs 的 Microsoft Edge。生成的页面可以离线查看。复录两版前，建议为画面缓存留出约 1 GB 空间。

```powershell
.\qa\continuity\BuildReview.ps1 -PreviousExe $old -InputExe $exe -Check
```

1. `Record.cs` 记录 WPF 原图及坐标，每帧间隔 32 毫秒。每种外观各采 505 帧整段散步、117 帧途中停止、171 帧抱膝起坐、168 帧读书和 12 个静态姿势。同一时刻另用新建画布复核采样，防止复用画布留下残像。
2. `Trip.cs` 为两版指定同一条路线，整段从转向时刻对齐。专注计时只用来隔离真实电脑的空闲时长，抱膝分支在决定落座时暂时解除这项限制。气泡使用固定样句，以便比较字形和位置。
3. `Pack.js` 和 `WebM.js` 将两侧人物打包为同步 VP9 画面。气泡保留逐帧 PNG 和实际位置。装扮对照使用无损 WebP。
4. `Assemble.js` 先比对录制时与本次传入的两个程序的 SHA-256。随后检查路线、停止位置、气泡及晚安抱枕，再将素材嵌入单页文件。`CheckReview.js` 用离线 Edge 验证播放与逐帧操作。

## 试玩报告

报告中的体验判断和摘录是本轮的实测记录。重新生成前请先运行上面的跨版测试和回放，核对文字、实测值及 DPI。变更行为后，旧报告中的结论可能不再适用。

```powershell
node .\qa\continuity\PublishNotes.js original current dist-v2.0.1
node .\qa\continuity\CheckNotes.js dist-v2.0.1 qa/continuity/current/notes
```

`PublishNotes.js` 会检查本轮的关键数字和新版程序摘要。若环境或结果不同，请查明原因并按新证据修改报告。不要将旧截图或旧结论套用到不同的版本。

## 打包

将正式 EXE、使用说明、两张预览图及两个 HTML 放在同一目录。运行下面的命令，在新的输出目录生成两个独立的 ZIP。脚本按文件名选择内容，并逐项校验解压后的数据。它会保留同名旧包，遇到重名时请换一个输出目录。

```powershell
.\qa\continuity\Package.ps1 -ReleaseFolder .\release-v2.0.1 -ArchiveFolder .\archives
```

完整模式用于 2.0.1 的离线回放与试玩报告。两个 HTML 的摘要必须对应实际打包的 EXE。程序包会附上根目录的许可、贡献者和更新记录。

发布后续版本时，标签构建模式从源码重新编译，核对 EXE 版本，运行隔离自测，再从测试输出中仅取两张预览图。它生成 Windows ZIP 和本次发布说明，源码由 GitHub 按标签提供。使用新目录可在本地复核此流程。

```powershell
.\qa\continuity\Package.ps1 -BuildTag v2.0.1 -ArchiveFolder .\archives\check
```
