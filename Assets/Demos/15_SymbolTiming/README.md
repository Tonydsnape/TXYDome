# 第 15 章 · 找出耗时函数：测绘站

打开同目录的 `SymbolTiming.unity`，按 **Play**。一艘测绘船每批发出 64 次探测，同时算地形爬升量和信标亮码得分。面板按**本批各方法的累计实测耗时**排序，并列出方法名和调用数；金条是本批第一名，不是固定标注的“慢函数”。

| 操作 | 负载及观察点 |
| --- | --- |
| **T / Survey terrain**（默认） | 每次读取 4,096 个地形格、16 位信标数据。看 `SurveyKernels.ScanRidges` 的排名。 |
| **B / Receive beacons** | 地形格减至 16，信标增加到 4,096 位。同一组探测种子，两种方法调用数不变，热点应换到 `SurveyKernels.DecodeBeacons`。 |
| **R / Repeat this batch** | 清空计数重测当前任务。不累计上一批时间；确定性结果应不变，毫秒数允许波动。 |

## 从符号到计时

1. **选符号。** `Workload/TXYDome.SurveyWorkload.asmdef` 是独立的纯 C# 程序集。编辑器生成器用编译时写死的 `typeof(SurveyKernels)` 获取该类型自身声明的公共静态方法的托管元数据（`MethodInfo`），按方法名稳定排序，验证签名是非泛型 `uint (SurveyPing)`。不扫描进程、磁盘、其他程序集，也不接受外部目标。
2. **生成可读代码。** **Demo Lab → 15 Symbol timing → Regenerate wrappers** 从上述符号生成 `SurveyBindings.g.cs`。每个符号对应一个直接调用真实方法的 C# 包装器和一个直调委托；编译器会检查实参、返回类型和 `nameof`。包装器在调用前读时间戳，在 `finally` 中结算时间和次数，不吞异常。`SurveyKernels.cs` 不需要写一行计时逻辑。Player 编入的是生成的代码，运行时不反射、不改写方法体。
3. **测量与核对。** `SurveyBatch` 先让每个包装器预热一次并清零，再将 64 次探测传给所有包装器。累计的是两次 `Stopwatch.GetTimestamp()` 之间的墙钟时间，换算因子来自本机 `Stopwatch.Frequency`。它包含被调用方法及其同步子调用，不含排行、绘制、核对与计数入账，也不是 CPU 采样次数。随后用同样顺序和输入直接重跑，比较输出摘要。排行用时间排序，但摘要始终按稳定符号顺序计算。

现有生成文件随工程提供，直接 Play 即可。练习扩展时，可给 `SurveyKernels` 新增同签名的纯函数，等 Unity 编译，再执行 **Regenerate wrappers**；无需给方法列表、UI 或计数器逐个接线。不兼容的签名会显式报错。若要删除或改名，先移除旧的 `.g.cs` 生成物，待新工作负载编译后重新生成；不要手改包装器。场景检查和本章的构建检查会拒绝过期生成物。

## 在本机复现

手动检查用 **Demo Lab → 15 Symbol timing → Run scene checks**。它在实际场景中切换任务，验证热点、每个方法恰好 64 次（不含预热）、直调与插桩摘要一致；另用零、小批和较大批输入逐方法比对返回值和计数，而不只看摘要。验收不设毫秒数门槛。

在项目根目录运行以下 PowerShell。若工程已在 Unity 中打开，使用菜单和手动 Play，或在独立副本中运行批处理；不要关闭已有的编辑器。

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f2-x86_64\Editor\Unity.exe'
$checks = 'TXYDome.DevTools.Editor.DevToolsChecks'
# 实际进入编辑器 Play，检查第 14 章，再加载第 15 章；探针自行退出，故不加 -quit。
& $unity -batchmode -nographics -projectPath "$PWD" -executeMethod "$checks.PlayInBatch" -logFile - | Out-Host
```

下面构建仅含这两章的 Windows x64 Mono Development Player，需 Windows Build Support 和可用图形桌面。它运行两关、读回屏幕并保存 PNG，再连续切换负载采集主线程样本；普通 Player 不包含自动验收或退出逻辑。构建结束会还原项目原有脚本后端。

```powershell
$out = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ("dev-tools-" + [guid]::NewGuid()))
$exe = Join-Path $out.FullName 'DevTools.exe'
& $unity -batchmode -nographics -quit -projectPath "$PWD" -executeMethod "$checks.BuildPlayProbe" -devToolsBuild "$exe" -logFile - | Out-Host
if ($LASTEXITCODE -eq 0) {
    & $exe -screen-fullscreen 0 -screen-width 1080 -screen-height 640 -devToolsImages "$($out.FullName)" -logFile - | Out-Host
}
```

找日志中的 `[FRAME TRACE] PASS`、`[SYMBOL TIMING] PASS` 和 `[DEV TOOLS PLAY] PASS`。Unity 2022.3.62f2 本机 Editor Play 的一批样本如下，每个方法都是 64 次；两种任务的插桩／直调摘要分别同为 `D10ECD1F` 和 `D2D2A905`。

| 任务 | `ScanRidges` 累计 | `DecodeBeacons` 累计 |
| --- | ---: | ---: |
| 地形 | **0.6643 ms** | 0.0023 ms |
| 信标 | 0.0051 ms | **0.3339 ms** |

同机 Windows Mono Development Player（D3D11，1080×640）中，地形任务两方法依次为 **0.7757 / 0.0027 ms**，信标任务为 **0.0059 / 0.3636 ms**，调用数和摘要与编辑器一致。另在关闭垂直同步、每帧主动重跑测量和直调基线的压力循环中，ProfilerRecorder 的 125 个主线程样本均值为 **3.396 ms**；这是整帧主线程口径，不是被包装方法的耗时或 GPU 帧时。

**边界：** 这是基于托管程序集元数据生成的**调用入口插桩**，不是通过原生 PDB、地址或机器指令给运行中函数打补丁。只有从本批生成入口进入的调用会被记录；直接调用、引擎内部、其他线程和 GPU 不在测量范围内。墙钟包含可能的线程抢占，读时钟和调用边界对很短的函数也有影响。不使用 Sleep 或人为延迟；真实排名和绝对耗时取决于输入、后端、硬件和当时系统负载，单批结果不能替代长期采样。
