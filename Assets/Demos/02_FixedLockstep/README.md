# 第 2 章 · 定点数与帧同步回放

这一章回答一个问题：**两端拿到完全相同的输入后，第 1 到第 600 帧的状态是否一字节不差？** 实验是一段三维飞行：定点航向控制 XZ 平面转向，高度沿 Y 轴变化。Unity 画出俯视轨迹与高度；服务端不创建 GameObject，不需要 Unity。

## 运行和观察

用 Unity 2022.3.62f2 打开仓库根目录，双击本目录下的 `FixedLockstep.unity`，按 Play。第 1 章的场景仍独立，未被替换。

| 操作 | 可以观察到什么 |
| --- | --- |
| 默认播放 | 30 Hz 运行 600 帧。青色是服务端副本，黄色是客户端副本；标记重合、两列指纹相同、状态为 `IN SYNC`。这里是**进程内双副本演示**，不是通过网络连接了服务器。 |
| **Pause / Space**，**Step / N** | 暂停或前进一个逻辑帧，比较 tick、轨迹、Y 高度和两份状态指纹。显示快慢不会改变每 tick 的步长。 |
| **Flip input / X** | 翻转客户端**下一帧**的转向。暂停时要再按一次 Step。`FIRST MISMATCH` 锁定第一次出现差异的帧，即使以后轨迹看起来接近也不会抹去。 |
| **Replay / R** | 清空两端状态、第一处分歧和时钟余量，从同一条输入带重新播放。到第 600 帧自动停止。 |

例如暂停后按 Replay、立即暂停，在第 23 帧按 Flip input 再 Step，第一处分歧应为第 24 帧。屏幕上的 32 位 FNV 指纹只方便人看，不是安全摘要；程序按完整状态判定失步，跨进程验收则逐字节比较。

## 代码导读

1. **先锁定数值语义。** 独立 UPM 包 `Packages/com.txydome.fixedmath` 中的 `Fix64` 用有符号 Q32.32，`Turn32` 用一圈回绕的整数角。详见[库的接入与数值契约](../../../Packages/com.txydome.fixedmath/README.md)，包括三角函数精度、溢出、截断和字节序。
2. **只给模拟传确定的数据。** `Shared/FlightReplay.cs` 的 `CommandAt` 生成固定的整数输入带，`FlightState.Step(command)` 是一次纯状态转移。一个字节的低两位控制转向，第 2 位控制升降；保留位和无效转向会被拒绝。移动使用固定的每 tick 距离，而不是渲染帧长。
3. **渲染只读。** `FixedLockstepLab.cs` 用墙钟安排何时展示下一帧；模拟不读墙钟。只有绘制才把坐标投影成 `float`。两份输入只在人为翻转的那一帧不同，方便找到失步起点。
4. **独立运行时对账。** `DotNet/LockstepServer` 是无头的 .NET 8 回放程序，引用 .NET Standard 2.1 库项目，并直接编译场景使用的同一份 `FlightReplay.cs`。编辑器检查读取真实场景、验证组件，独立生成回放，然后与该程序的文件比较。

## 从零重复跨端验收

需要 .NET 8 SDK；Unity 批处理前请关闭正在打开同一项目的编辑器。以下命令在仓库根目录的 PowerShell 执行。服务端拒绝覆盖已有回放，所以使用新的临时文件名。

```powershell
dotnet run --project .\DotNet\FixedMath.Checks -c Release
$trace = Join-Path $env:TEMP ("flight-" + [guid]::NewGuid() + ".fxr")
dotnet run --project .\DotNet\LockstepServer -c Release -- "$trace"
$unity = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f2-x86_64\Editor\Unity.exe'
& $unity -batchmode -nographics -quit -projectPath "$PWD" -executeMethod TXYDome.FixedLockstep.Editor.FixedLockstepChecks.Run -fxReference "$trace" -logFile - | Out-Host
$LASTEXITCODE
```

成功输出 `[FXR1] PASS`、600 帧及 `all server bytes matched`；不一致时退出非零，并报告第一个不同的帧和状态字节。编辑器内也能选 **Demo Lab → 02 Fixed point → Verify replay**：不传外部文件时只核对冻结的 SHA-256、改动输入的首次分歧及重启回放，**不能**当作刚刚验证了一台远程服务端。

**Windows 独立 Player 验收（可选）**：安装 Windows Build Support，以及 IL2CPP 所需的 MSVC 与 Windows SDK。以下构建仅含第 2 章，专用探针不会进入通常的游戏构建；不传 `-fxIl2cpp` 可改测 Mono。

```powershell
$out = Join-Path $env:TEMP ("fx-player-" + [guid]::NewGuid() + "\FixedLab.exe")
& $unity -batchmode -nographics -quit -projectPath "$PWD" -executeMethod TXYDome.FixedLockstep.Editor.FixedLockstepChecks.BuildProbe -fxIl2cpp -fxBuild "$out" -logFile - | Out-Host
if ($LASTEXITCODE -eq 0) { & $out -screen-fullscreen 0 -screen-width 960 -screen-height 640 -fxReference "$trace" -logFile - | Out-Host }
```

Player 需要图形桌面。它运行实际场景，按服务端记录对比 600 个状态，验收 Flip input / Replay，并在完成后自行退出。可附加 `-fxScreenshot <新PNG路径>` 保存 Game 画面。

**当前实测基线（Windows x64）**：.NET 8 服务端、Unity 2022.3.62f2 编辑器和同版 Mono 独立 Player 的 600 个状态逐字节一致。第 24 帧故意改变输入能定位到第 24 帧；重置后回放恢复一致。本机 .NET Release 的 600 个预热后模拟 tick 测得当前线程新增分配为 0 字节（不含 HUD、导出和日志）。本机 VS 2022 缺少 C++ 工具组件，Windows IL2CPP 未完成构建；Linux、移动端、ARM64 亦未在本机验证。仓库提供 Windows/Linux .NET CI 配置，不将未运行的 CI 当成实测。

## FXR1 格式与范围

头部 12 字节：ASCII `FXR1`、小端 `int32` tick 率、小端 `int32` 记录数。每条状态 32 字节：帧号（从 1 开始，偏移 0）、X/Y/Z 三个 `int64 raw`（偏移 4/12/20）、`uint32` 航向（偏移 28）。600 帧合计 19,212 字节。输入带由本示例确定生成，`.fxr` 保存的是**期望状态**而非输入录像；知道两端的第一个差异比只比较终点更便于定位。

本章没有实现联机传输、输入延迟队列、回滚、断线重连、碰撞或反作弊。正式接入应提供按玩家和帧排序的输入、稳定的实体遍历顺序、带版本的快照和真实平台的一致性流水线。不要把渲染浮点数、Unity 物理结果或未排序集合带回锁步逻辑。
