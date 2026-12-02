# 第 10 章 · 有限多线程：一座集市的两个世界

打开 `RealmTicks.unity` 并按 **Play**。相同种子（2019）生成两份初始世界：512 名商贩在环形分布的 12 个市场领取限量补给。每个模拟 tick **两份世界都推进一次**；左侧在主线程串行计算，右侧在有限的常驻线程上分区计算。图表是本次结算、补货后的市场库存，`grants / unmet` 是成功／未满足的请求数。默认约每 0.2 秒演示一 tick，故意放慢以便观察，不代表服务器目标频率。

| 操作 | 实验 |
| --- | --- |
| **Space**、**N** | 暂停／继续；N 单步一次并暂停。看序号、库存、两个状态摘要和实测毫秒数。 |
| **W** | 在线程上限 1、2、4 间切换（默认 2）。切换时先回收旧线程，再建新池；不重置世界。`peak` 是这次分区计算中同时进入内核而未返回的线程峰值，不代表同时占有的物理核心数。 |
| **R** | 保留线程上限，用场景种子重建两份世界并暂停在 tick 0。按相同 tick 数重播可复现相同摘要；底部亦有对应按钮。 |

## 一个 tick 的所有权

1. **冻结。** `MarketWorld` 用数组保存每名商贩的位置与累计所得，以及每个市场的库存。计划阶段主线程不修改这些数组，两份世界各自持有状态。这里的快照是阶段内只读，不是每 tick 复制一份世界。
2. **提议。** 每人比较当前位置和左右两个市场；用由种子、tick、NPC ID 和市场决定的样本，估算拥挤程度。默认每 tick 计算 1,536 个市场评分，每个评分采样 12 次。串行与并行调用完全相同的计划内核，没有在线程上调用 Unity API、创建 GameObject 或共享可变随机数。
3. **完成屏障。** `TickWorkers` 用 W 个常驻 `Thread` 和 `Monitor` 派发一代工作。每人只写所属 `intent[id]`，主线程等所有分区都结束后才读取。工作线程异常带回主线程，不发布半个 tick。W 约束线程数，而非“每名 NPC 新建一个 Task”；W=1 仍是独立工作线程，不等于左侧的主线程串行基线。
4. **归并。** 按稳定的 NPC ID 顺序扣库存、累计所得，再按固定规则补货。竞争最后一份库存时，与哪个线程先跑完无关。两个世界逐项比较每个位置、所得、市场库存、tick 和发放数；摘要只是便于肉眼记录，不能替代相等性证明。切场景、退出 Play 或禁用组件时，在 `OnDisable` 唤醒并 `Join` 所有本池线程。

**时间口径：** 场景显示最近一次完整 tick 的墙钟时间，含计划、派发／等待及归并，不含画图、指纹计算、相等性校验及建池。串行先跑、池后跑，单次数字会受 JIT、OS 调度、缓存和机器负载影响。受限并行不是必然加速；当分区很小、归并占主导或工作不均时，额外的屏障开销可能更贵。

本机 Unity 2022.3.62f2 编辑器的一轮结果：128 tick 共发放 **16,874** 份，三种上限的最终摘要均为 **`48B12F2E`**。线程上限为 1、2、4 时，后 120 tick 的串行／池平均耗时分别为 **0.040／0.054、0.040／0.036、0.040／0.037 ms**。Windows Mono Development Player（D3D11，1080×640）亦得到同一摘要；仅在探针中关闭垂直同步、每帧各推进一次串行和四线程世界时，125 帧的主线程采样均值为 **2.463 ms**，包含场景逻辑、渲染提交及可能的等待，并非 GPU 耗时。状态应可复现，耗时不应当作通过阈值。

**边界：** 这是单进程教学世界，不含客户端、网络、持久化、跨服事务或真实 CPU 绑核。固定 ID 结算有利于教学和复现，不保证分配公平；生产实现还需明确公平策略、任务超时、背压与慢分区处置。目标是支持 .NET 线程的 Windows 桌面；没有验证 WebGL、移动平台或长期容量。

## 批处理与播放验收

在编辑器选 **Demo Lab → 10 Realm ticks → Run scene checks**：按 1、2、4 个工作线程，各从同一种子跑 128 tick，逐 tick 核对全部状态；前 8 tick 不计时，输出后 120 tick 平均值。另取 67 个元素检查不等长分区没有重叠或遗漏，各分区确由不同工作线程执行。

在项目根目录运行以下 PowerShell 可一次验收第 8～10 章。若当前工程已被 Unity 打开，使用三个菜单，或在独立项目副本上跑批处理；不要终止占用工程的编辑器。

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f2-x86_64\Editor\Unity.exe'
$checks = 'TXYDome.AiSystems.Editor.SystemsChecks'
& $unity -batchmode -nographics -quit -projectPath "$PWD" -executeMethod "$checks.RunAll" -logFile - | Out-Host
```

可选的 Windows Mono Development Player 探针需要 Windows Build Support 和可用图形桌面。它构建这三个实际场景，并在专用构建中驱动生命周期、输入所调用的操作、切图和线程池回收，读回每个场景画面。`-systemsImages` 指定已存在的目录时还会留下每章一张 PNG。普通 Play 不包含自动验收或自动退出逻辑；构建结束会还原项目原有脚本后端。

```powershell
$out = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ("ai-systems-" + [guid]::NewGuid()))
$exe = Join-Path $out.FullName 'AiSystems.exe'
& $unity -batchmode -nographics -quit -projectPath "$PWD" -executeMethod "$checks.BuildPlayProbe" -systemsBuild "$exe" -logFile - | Out-Host
if ($LASTEXITCODE -eq 0) {
    & $exe -screen-fullscreen 0 -screen-width 1080 -screen-height 640 -systemsImages "$($out.FullName)" -logFile - | Out-Host
}
```

检查 Console／日志中的 `[COURIER] PASS`、`[JUMP GRID] PASS`、`[REALM] PASS` 以及 Player 的三条 `[SYSTEMS PLAY] PASS`。主线程 Recorder 的可用采样另列，不替代 tick 计时。
