# 第 3 章 · 同一条路，两种时钟

**问题：两名跑者同时出发、同时到达，为什么中间只有一个保持匀速？** 本实验把两个标记放在同一条开放曲线上；没有复制赛道或给某一方换起点。

## 打开与复现

Unity 2022.3.62f2 打开仓库根目录，双击本目录的 `ArcLength.unity`，按 **Play** 并点一下 Game 窗口。金色空心框按曲线参数前进，青点按路程前进，白刻度将**路程**十六等分。按 **Space** 暂停/继续，**R** 从头播放。

1. 起点金框包住青点。观察第一段弯道：金框一开始前进得很慢，青点经过等距白刻度的节奏较稳定。
2. `JOIN` 是两段共享的端点。两者都不跳位，但金框在总时间的一半经过它；青点到此的时间由第一段占总弧长的比例决定。
3. 8 秒后两个标记在终点重合并停住，不瞬移回起点。下方的两个速度区间是整趟的测量值，不是当前帧速度。

## 为什么这样实现

`ArcLength.unity` 保存七个控制点、每段采样数和运行时长。`ArcPath.cs` 将相邻两段三次 Bézier 拼起来：第 4 个点既是第一段的终点也是第二段的起点；本地图还让它两侧控制柄共线、等长，因此接缝切向连续。参数等速只是让每一段分到同样的时间，并不约束每秒经过多少米。

初始化时每段取 96 个小区间，把相邻采样点的弦长加成一张**跨段累计**表。给定已经走过的米数，二分找出左右两个采样点，在它们之间估算参数，最后仍在原曲线上求位置。建表成本与采样数成正比；每次按距离查找是对数时间。增加采样可以减小弯道误差，但占用更多初始化时间和存储。起终距离钳制，不做闭环接缝或反向巡航。

## 如何验收

退出 Play，选 **Demo Lab → 03 Arc length → Run scene checks**。Console 的 `[ARC] PASS` 来自本场景的控制点：同样分成 240 个时间窗，以两端的直线距离除以窗长求速度；用 8,192 段更细的折线独立复核总长和反查位置；另检查接缝两侧切向与越界距离钳制。弦长不是精确的解析弧长，尤其在急弯处，不能把很窄的速度区间理解为数学上零误差。修改 Inspector 控制点后可观察变化；验收阈值针对交付的路线。

**本机实测（Unity 2022.3.62f2，Windows）：** 表长 16.3263 m；等参数速度 0.084～4.501 m/s，按路程推进 1.999～2.063 m/s；抽测的最大反查位置误差 0.00055 m。

### 三章共用的批处理与播放验收

在仓库根目录运行以下 PowerShell 命令。若当前项目已经在编辑器中打开，优先使用上面的菜单，不要同时启动第二个实例。`RunAll` 逐一加载这三份 `.unity`，失败时抛出异常、批处理退出非零。

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f2-x86_64\Editor\Unity.exe'
& $unity -batchmode -nographics -quit -projectPath "$PWD" -executeMethod TXYDome.PhysicsLab.Editor.PhysicsSceneChecks.RunAll -logFile - | Out-Host
```

可选的 Windows Mono 播放探针需要 Windows Build Support 和可用图形桌面。它运行同样的数值检查，再仅为这次构建编入探针；启动 Player 后自动播放三章并截图。普通编辑器 Play 不会自行切章。

```powershell
$out = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ("physics-" + [guid]::NewGuid()))
$exe = Join-Path $out.FullName 'Lab.exe'
& $unity -batchmode -nographics -quit -projectPath "$PWD" -executeMethod TXYDome.PhysicsLab.Editor.PhysicsSceneChecks.BuildPlayProbe -physicsBuild "$exe" -logFile - | Out-Host
if ($LASTEXITCODE -eq 0) { & $exe -screen-fullscreen 0 -screen-width 1056 -screen-height 600 -physicsImages "$($out.FullName)" -logFile - | Out-Host }
```

三条 `[PHYSICS PLAY] PASS` 表示实际加载并推进了三个场景，已在 Windows Mono 验证。探针不代替人工键盘操作和其他后端、平台测试。
