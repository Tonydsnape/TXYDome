# 第三册 · 第 15 章｜基于 UE4 的开放世界地形渲染：权重图与材质 ID

用 Unity 打开同目录 `TerrainBlend.unity`，按 **Play**。开场停在草、石、泥交界，按 `1`、`2` 来回切换，看正中偏下的泥色是否还能平滑过渡到草地。按 `3` 找误差集中的区域。再按 `B` 看草泥交界，重复同样的比较：这次画面中心几乎不变。

![第 168 步 Windows Player 同机位等大裁切：左为完整权重，中为材质 ID，右为最大权重误差](15-compare.png)

左：完整权重。中：材质 ID，岩石边上出现更明显的折线和色块。右：误差热图，橙色表示该位置至少一层的权重偏差较大。中心附近有小片暗区，因为相邻纹素丢弃的层不同，插值后部分偏差会抵消。

| 按键或底部按钮 | 操作 |
|---|---|
| `1` Weights / `2` Material ID | 只换解码方式。先暂停可锁定同一机位。 |
| `3` Error | 同一世界位置分别解码，取草、石、泥三个绝对权重差的最大值。深蓝为 0，橙色为 1/3，超过则饱和。不是 RGB 色差。 |
| `B` / `T` | 跳到第 72 步的两层交界 / 第 168 步的三层交界并暂停，保留当前模式。两处均对准地块共边。 |
| `R` / 空格 | 回起点并暂停 / 播放或暂停。走到终点自动停，再按空格从头播放。 |

## 控制变量与编码

`TerrainBlendLab.cs` 直接复用第二册 `PatrolTerrain.MakeMesh` 的 12 × 8 个精细块和 `MeshResidencyLab.Route` 的第 0～336 步。相机沿实测地面高度插值，每秒走 24 步。全部地块常驻，不切 LOD、不统计加载。两种方案共用同一套几何、法线、固定光向、相机与三张程序生成的地表贴图。

`SurfaceMaps.cs` 从同一片世界空间泥带与岩脊生成控制数据，每米 4 个纹素。`TerrainBlend.shader` 用世界 XZ 而非每块局部 UV 采样，块边两侧读取同一邻域。

- **完整权重**：三层和为 1，只需存草、石两个 8 位通道，泥由余量还原。先量化草，再限制石不超过余量。硬件双线性过滤一次即可，不用四通道贴图填充基线。
- **材质 ID**：从上面已量化的三层中舍去最小层，将剩下两层重新归一化。高 2 位是材质对编号（0 草石、1 草泥、2 石泥，3 未用），低 6 位是第二层占比，取值 0～63。**编号不能直接插值**：先在相邻四个纹素中心做点采样，分别解成草石泥三维权重，再按位置插值。每个纹素只留两层，不代表每个像素最多出现两层。
- **代价**：两层区域主要损失比例精度。三层接近等权时，抛掉的贡献可达约三分之一，保留的材质对也可能在邻近纹素突变。ID 模式每像素要做四次控制图点采样与解包；两种模式仍都采样三张地表贴图。少存字节不等于更快。

## 实际绑定纹理

Unity 2022.3.62f2，Direct3D 11。面板与检查读取运行时纹理的 `graphicsFormat`、`mipmapCount` 和 `GetRawTextureData<byte>().Length`，包含已生成的所有 mip，1 级表示仅基础层。

| 数据 | 尺寸与格式 | mip 级数 | 有效字节 |
|---|---|---:|---:|
| A 完整控制图 | 384 × 256，R8G8_UNorm（Unity `RG16`） | 1 | 196,608 B |
| B 材质对与比例 | 384 × 256，R8_UNorm | 1 | 98,304 B |
| 草、石、泥共享贴图 | 各 256 × 256，R8G8B8A8_UNorm | 各 9 | 各 349,524 B，共 1,048,572 B |

本例 B 的**控制图**比 A 小 50%。若只保留一种方案，连共享贴图分别为 1,245,180 B、1,146,876 B。为了即时切换与画热图，演示始终同时绑定 A 和 B，控制图合计 **294,912 B**，加共享贴图合计 1,343,484 B。切换不会释放其中一张。这里计的是纹理数据长度，不是驱动实际显存，没有加行对齐、可读 CPU 副本、网格或帧缓冲等开销。

## 复验

在 Edit 模式选 **Demo Lab → Volume III → 15 - Check terrain blend in Play Mode**。检查临时更换 Play 入口，退出时恢复；Console 筛选 `[III15`，成功标记 `[III15 PLAY] PASS`。普通 Play 不跑检查。

`TerrainBlendProbe.cs` 从绑定的两张控制图逐个检查全部 98,304 个纹素的材质对与比例，本次其中 3,612 个纹素三层都非零。然后在同一机位将三个模式实际渲染到相机目标，回读不含 HUD 的画面。在画面中心左右、上下各延伸屏高的 7.5%，按 25 × 25 个位置取像素，计算两种着色结果的 RGB 平均绝对差（按 0～255 码值，越低越接近）。另从像素中心投射到真实网格，在共边两侧对照原始字节插值与热图红通道。最后锁定验收时间步，检查整条路线、终点、重播与暂停。

| 同机位 625 点 | 第 72 步，两层 | 第 168 步，三层 |
|---|---:|---:|
| Editor Play，640 × 480 | 0.0747 / 255 | 8.9744 / 255 |
| Windows x64 Player，1280 × 720 | 0.0720 / 255 | 9.0864 / 255 |

Player 两处热图红通道与独立重算的最大绝对差分别为 0.00262、0.00258（0～1）。这组结果只反映两个局部窗口，不是全图平均误差。

在未被编辑器占用的项目或完整源码副本根目录执行以下 PowerShell。需要图形设备，不加 `-nographics`。构建只包含本场景，临时选 Mono，结束后恢复原后端。`-iii15Shots` 可省略，指定后保存两处机位各三张 Player 原图。

```powershell
$u = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f2-x86_64\Editor\Unity.exe'
$check = 'TXYDome.VolumeIII.TerrainBlend.Editor.TerrainBlendChecks'
$exe = "$env:TEMP\III15Player\TerrainBlend.exe"
New-Item -ItemType Directory -Force (Split-Path $exe) | Out-Null
& $u -batchmode -force-d3d11 -projectPath "$PWD" -executeMethod "$check.Play" -logFile "$env:TEMP\III15-play.log" | Out-Host
& $u -batchmode -quit -force-d3d11 -projectPath "$PWD" -executeMethod "$check.Build" -iii15Build "$exe" -logFile "$env:TEMP\III15-build.log" | Out-Host
& $exe -iii15Check -iii15Shots "$env:TEMP\III15Shots" -force-d3d11 -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$env:TEMP\III15-player.log" | Out-Host
```

**边界**：这是 Unity 原创教学实验，不是 UE4 管线移植。只覆盖三种固定材质、单张全域控制图与近距离观察；更多材质可能需要更宽的编号，控制图也可以用别的压缩方式。控制图不建 mip，远景可能闪烁；不能直接对打包 ID 求平均生成 mip。这里不处理分块控制图的边界扩展、虚拟纹理、流式加载或 GPU 驱动绘制。
