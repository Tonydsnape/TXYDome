# 第三册 · 第 2 章｜基于网格的视野技术方案

打开同目录 **`GridSight.unity`**，按 **Play**，点一下 Game 窗口获得键盘焦点。你指挥两名侦察员隔墙寻找信标。**A（金色）用 WASD，B（青色）用方向键**；每按一下走一格。两人不能穿墙或占同一格。`R` 回到起点并清除探索记忆。坐标从左下角 `(0,0)` 起，向右、向上递增。

### 六次移动看懂接力

| 从复位开始依次操作 | A / B 坐标 | 看棋盘 `(8,4)` 和右侧信号栏 |
|---|---|---|
| `R` | `(4,2)` / `(3,6)` | 从未探索：深蓝色，无信标。A 正东的墙格 `(6,2)` 可见，墙后的 `(7,2)` 不可见。 |
| A：`W W` | `(4,4)` / `(3,6)` | A 正对 `(6,4)` 的缺口，浅绿色地面上出现珊瑚色菱形；1 名观察者。 |
| B：`↓ ↓` | `(4,4)` / `(3,4)` | 两人都看到同一信标，显示 **Dual contact / 2 observers**。B 恰好在视距边缘。 |
| A：`S` | `(4,3)` / `(3,4)` | A 的视线被墙挡住，**B 单独接力**；信标仍可见。 |
| B：`↑` | `(4,3)` / `(3,5)` | 最后一人失去视线。原格变为蓝灰色记忆地面；**菱形消失**，不显示目标坐标或最后已知图标。 |

浅绿是**当前可见**；蓝灰是**已探索、当前不可见**，保留地形种类；深蓝十字纹是**从未探索**，连墙也不预先画出。右栏 `live` / `in memory` 分别统计前两类，互不重复。自由走位后也可以重新发现信标。

### 从静态地形到画面

1. `Passage.txt` 是 13 列 × 9 行的静态地图：`#` 是阻挡格，`.` 是地面，A/B/T 是两人和信标的出生格。入场时 `SightGrid` 为每个可站立的原点预计算一行可见格位图。这里把烘焙放在加载时，让改地图后直接 Play 就生效，不必同步外部烘焙文件。
2. 视距是含边界的 **5 格欧氏半径**。从格心连到格心，按穿过格线的先后次序前进；整数交叉相乘判定相等时刻。正面遇到的第一格墙本身可见，墙后不可见。刚好穿过格角时，两侧只要有一个阻挡格就封住这条射线。例如 `(5,3) → (7,5)` 擦到 `(6,3)` 的角，因此不可见。地图外不可站立、不可见，不会环绕到另一侧。
3. 侦察员成功移动时只查表：**当前 = A 行 OR B 行**，然后 **历史 = 历史 OR 当前**。目标是否可见只查当前位。`SightBoard` 用一张地形纹理更新变化的格子；目标是独立的 `SpriteRenderer`，失去当前视线即禁用，不依赖雾贴图、深度遮挡或历史截图。

这是单阵营、静态阻挡、全向视野的教学场景，不含动态门、光照、高度、敌方 AI 或联网同步。信标固定是为了能对同一格反复核对；**不提供对失联目标的追踪**。本图 117 个原点各分配 2 个 64 位字，整张查找表只占 1872 字节（不含其他结构）；直接推广到大地图会按格数平方增长，动态墙也会使预处理失效。

### 复验

在 Edit 模式运行 **Demo Lab → Volume III → 02 - Check grid sight in Play Mode**，在 Console 筛选 `[III02`。验证器独立用线段对闭墙方格裁剪，与上面逐格跨线的算法逐对比较，再在真实场景走完接力路线，查看观察者、渲染器开关，并从相机图像取样检查地面、信标中心与墙后区域。验证结束后恢复原 Play 入口；正常游戏不运行探针。

**实测结果：** Unity 2022.3.62f2 Editor Play 与 Windows x64/D3D11 Development Player 均返回 `[III02 PLAY] PASS`。13,689 对起终格全部与独立判据一致；`(8,4)` 的观察人数依次为 **0 → 1 → 2 → 1 → 0**，最后一次退回后，相机读到记忆地面、没有菱形；按 `R` 后再次读到未探索地面。Player 在 1280×720 和 1024×768 都通过了相机像素检查。Intel UHD Graphics 770、1280×720、关闭垂直同步，逐帧移动 A 的 120 帧中，帧间隔中位数为 1.41 ms，P95 为 6.35 ms；这是本机小棋盘测量，不是大地图预算。

以下命令在未被其他 Editor 占用的工程或完整源文件副本运行。Windows 单场景构建不改 Build Settings 列表，`-iii02Shots` 可选，用来保存重叠、接力和撤回三张同机位图片。

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f2-x86_64\Editor\Unity.exe'
$checks = 'TXYDome.VolumeIII.GridSight.Editor.GridSightChecks'
$exe = "$env:TEMP\III02Player\GridSight.exe"
& $unity -batchmode -force-d3d11 -projectPath "$PWD" -executeMethod "$checks.Play" -logFile "$env:TEMP\III02-play.log" | Out-Host
& $unity -batchmode -quit -projectPath "$PWD" -executeMethod "$checks.Build" -iii02Build "$exe" -logFile "$env:TEMP\III02-build.log" | Out-Host
& $exe -iii02Check -iii02Shots "$env:TEMP\III02Shots" -force-d3d11 -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$env:TEMP\III02-player.log" | Out-Host
```
