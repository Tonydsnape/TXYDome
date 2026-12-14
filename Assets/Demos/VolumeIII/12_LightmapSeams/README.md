# 第三册 · 第 12 章｜光照烘焙中基于 GPU 实现的接缝修复方案

打开同目录 `LightmapSeams.unity`，按 **Play**。先看左图中间一亮一暗的竖缝，再看右图同一位置：斜窗影应该能跨过两块地板连续延伸。两幅图靠右还有一条真正的投影边界，**它应该留下**。两边使用同一网格、同一机位、同一地材与曝光，没有用两张截图模拟对比。

![Windows Player：相同地板与光照输入，左侧原图、右侧修复](12-compare.png)

[同机位原图和两个 UV2 岛](12-before.png) · [同机位修复结果和两个 UV2 岛](12-after.png)

| 按键或底部按钮 | 观察方式 |
|---|---|
| `1` Compare | 左边采样原图，右边采样 GPU 修复结果。 |
| `2` Original / `3` Repaired | 左边保持地板位置不动，切换修复前后；右边显示该地板实际采样的图集。两个 UV2 岛在图上不相连，第二个还旋转了 90°。 |
| `M` Guides | 在地板上下缘标出共边（薄荷绿）与真阴影边（琥珀色），不盖住采样区。检查图集时，还能看到两条配对边；两端的白点是地板上的同一个端点。 |

### 输入与局部修复

1. `FloorFixture.cs` 从固定的窗影、间接光梯度和遮挡边生成一张 **128 × 128 的教学合成静态光照图**。另在两块板的拼接处加入一侧衰减增亮、一侧衰减变暗的误差。不开启 Unity Lightmapper，不下载素材，不依赖外部烘焙缓存。
2. `SeamTopology.cs` 从四个三角形的真实几何位置找反向重合边。岛内对角线的 UV2 连续，不修；跨岛边的顶点位置相同但 UV2 断开，按同一几何端点到端点的次序栅格化，并用第三个顶点确定各岛内部的方向。本例配出 65 对边界 texel，不使用屏幕坐标判边。
3. 把原图逐 texel 复制到可写贴图，再运行 `Repair.compute`。每个 GPU 线程处理一对边界：读原图上两侧的 RGB，把半差以相反符号加回，使边界趋于双方均值；校正量向岛内平滑衰减，仅写每侧含边界在内的 7 个 texel。**衰减的是偏差，不是拿邻域做模糊**；写入期间不回读输出。`Floor.shader` 用网格的第二套 UV 直接采样选中的图，再乘相同的地砖底色。正常演示只在启动时调度和回读一次；切换模式不重新烘焙。

### 如何复验

在 **Edit 模式 → Demo Lab → Volume III → 12 - Check lightmap seams in Play Mode** 运行，Console 筛选 `[III12`。检查临时以本章为 Play 入口、结束后恢复原入口。正常 Play 不启动验收。面板三项数值来自本次 GPU 回读：

- **Shared edge**：对同一组配对 texel，比较修复前后两侧亮度的平均绝对差。亮度在归一化线性 RGB 上按 Rec.709 加权。
- **Real shadow**：在右板真实明暗边的相邻两列逐行测同样的亮度差；该对比度应当保持不变。
- **Outside the band**：逐个比较条带外所有 texel 的 RGBA，包括岛内和岛间空白；允许改变数为零。验收还从相机沿地板共边和真实阴影边各取 31 组世界位置，检查并排视图，以及同一块可见面切换贴图后的表现。相机值是显示像素的归一化亮度差，不与线性光照图数值直接比较。

**代表性实测**（Unity 2022.3.62f2，Direct3D 11）：

| 读数位置 | 假接缝：原图 → 修复 | 真阴影：原图 → 修复 |
|---|---:|---:|
| 光照图，Editor / Player，65 对 texel | 0.29912 → 0.00000 | 0.26186 → 0.26186 |
| Editor Play 相机，640 × 480 | 0.17238 → 0.00178 | 0.23321 → 0.23321 |
| Windows x64 Player 相机，1280 × 720 | 0.17121 → 0.00234 | 0.23114 → 0.23114 |

条带内 910 个 texel 发生变化，条带外 **0 / 15,474**。相机的两侧采样点隔着一小段地板，双线性过滤、底色和窗影本身仍有梯度，故修复后的相机读数不是严格的零。

在项目或完整源码副本根目录可复现单场景 Windows 验收（需带图形设备，不加 `-nographics`）：

```powershell
$u = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f2-x86_64\Editor\Unity.exe'
$checks = 'TXYDome.VolumeIII.LightmapSeams.Editor.LightmapSeamChecks'
$exe = "$env:TEMP\III12Player\LightmapSeams.exe"
& $u -batchmode -force-d3d11 -projectPath "$PWD" -executeMethod "$checks.Play" -logFile "$env:TEMP\III12-play.log" | Out-Host
& $u -batchmode -quit -projectPath "$PWD" -executeMethod "$checks.Build" -iii12Build "$exe" -logFile "$env:TEMP\III12-build.log" | Out-Host
& $exe -iii12Check -iii12Shots "$env:TEMP\III12Shots" -force-d3d11 -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$env:TEMP\III12-player.log" | Out-Host
```

`-iii12Shots` 可省略；给出目录会保存并排、原始、修复三张实际 Player 画面。成功标记为 `[III12 PLAY] PASS`。

**适用边界：** 这是同材质、共面、应当连续的漫反射光照接缝，演示拓扑配对和局部 GPU 修正，不是原章或 Unity 烘焙管线的完整复刻。夹具限定等密度、轴对齐、边界落在 texel 中心的矩形岛，条带不重叠；不处理不等密度重采样、非流形边、交汇角、硬法线或材质边的自动剔除。只使用线性 RGBA8、双线性过滤、无 mip，不解决 HDR 编解码、远处 mip 渗色或图集 padding。真实遮挡若恰落在几何共边上，不能单靠位置判断应该修还是应该保留。
