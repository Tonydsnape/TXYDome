# 第二册 · 第 5 章｜实时面光源渲染

打开 **`AreaLight.unity`**，按 **Play**。先看中间的 B 球：按 `1` 获得点光源基线，按 `2` 切回矩形灯，再按两次 `+`。原来集中的亮点会沿灯的长边展开，峰值降低。保持这个尺寸，来回按 `1` / `2` 看哑光台面：灯板下方不是简单叠加一层发白贴图，台面的受光也随之改变。

| 操作 | 实验中改变的量 |
| --- | --- |
| `1` / `2` | 点基线 / 单面矩形灯。切换不动机位、样球、灯心、朝向、总功率或曝光；回到矩形时保留上次尺寸。 |
| `-` / `+`（也可用 `=` 或小键盘） | 矩形全宽在 0.8–4.8 m 之间每次变化 0.8 m，全高始终为宽的四分之一。点模式下不可调。 |
| `R` | 一步回到启动状态：3.2 × 0.8 m 矩形灯。底栏有等效按钮。 |

三颗样球使用同一种蓝灰色材料，只改镜面瓣粗糙度：左 A 为 0.38，中 B 为 0.24，右 C 为 0.62。先盯住同一颗球切灯，才能把**光源尺寸**与**材质粗糙度**的影响分开；再看相邻样球。右球本身的高光较宽，灯的长边不如中球清楚。前方台面只有漫反射，没有镜面瓣。

## 光从哪里来

`AreaLightLab.cs` 创建实验台，给所有受光物体绑定 `BenchLight.shader`；每个物体有独立的漫反射率与镜面参数。`Select` 和 `Resize` 改变同一材质上的光源参数。可见的暖色灯牌只是位置和尺寸标记，不使用 Unity 的烘焙 Area Light，也不向场景发射 GI。

着色器在**受光片元**处计算直接光。矩形由两条世界空间轴张成，在长短边各分 20、5 格，取 100 个格子的中心。每个面元使用自己的入射方向、距离平方反比衰减、发光法线余弦和受光法线余弦；反射由 Lambert 漫反射和归一化的 Blinn–Phong 近似镜面瓣组成。先在线性空间相加，再作固定色调映射和显示转换。除一个恒定的暗底色外，没有额外环境照明。

**能量约定是固定总功率，不是固定单位面积亮度。** 单面 Lambert 灯的总功率与“辐亮度 × 面积”成正比。灯越大，辐亮度按面积反比降低；每格代表总量的 1/100。因此实现中取 100 项的**平均**，不会因为多算了 100 项而把功率放大 100 倍。点基线把同样的功率集中到灯心，保留相同的单面余弦角分布，只算 1 项；它不是向所有方向等强发光的 Unity Point Light。缩小矩形时应逐渐接近这条基线。

这是规则面元求积，**不是 LTC，也不是路径追踪**。没有遮挡测试，所以物体不会投射阴影或软阴影；没有反弹光、菲涅耳或完整微表面 BRDF。镜面瓣非常窄或离灯非常近时可能看见有限采样痕迹。它只照亮使用本章材质的物体，不会自动影响场景里的 Standard 材质。点和面分别需要 1、100 次光照求值，适用于解释一盏矩形灯，不是大量灯光的生产方案。

## 复验

退出 Play，在 **Demo Lab → Volume II → 05 - Check area light receiver pixels in Play Mode** 运行，查看 Console 的 `[II05 PIXELS]` 和 `[II05 PLAY]`。菜单临时指定本 Scene 为 Play 入口，结束后恢复旧入口。`AreaLightProbe.cs` 用同一相机姿态把实际网格和材质渲染到 960 × 480 的目标，不含 IMGUI；在中球轮廓内测峰值和达到各自峰值 90% 的像素包围盒，在台面前方 `(0, 0, -2.16)` 的投影处测 7 × 7 像素均值。亮度为最终 8 位 RGB 的加权显示值（0–255），不是辐照度或勒克斯。探针还检查粗糙球、尺寸变化和复位后的整张图逐像素一致。

Unity 2022.3.62f2 的 **Editor Play** 与 **Windows x64 / D3D11 Development Player** 在相同测量分辨率下均得到 `[II05 PLAY] PASS`，本机两端读数如下：

| 光源 | B 亮面球高光（宽 × 高，px） | B 峰值 | C 粗糙球高光（px） | 台面亮度 |
| --- | ---: | ---: | ---: | ---: |
| 点基线 | 10 × 7 | 251.93 | 24 × 22 | 75.01 |
| 矩形 0.8 × 0.2 m | 20 × 6 | 245.14 | 25 × 22 | 74.87 |
| 矩形 4.8 × 1.2 m | 74 × 20 | 179.99 | 42 × 25 | 70.27 |

宽灯使 B 球的高光横向展开，但峰值降低；台面的取样点也变暗，不只是灯牌换了形状。定义高光时使用**各自**的峰值，所以表里的宽高不是同一绝对亮度阈值下的面积。不同 GPU 的像素量化可能稍有不同。Intel UHD 770 上以 1280 × 720 显示最大面光、临时关闭垂直同步，预热后 90 帧的整帧间隔 P50 为 **5.22 ms**，P95 为 **8.71 ms**；这是该场景的一次实测，不是着色器单独的 GPU 耗时。

在**未被编辑器占用的工程或完整副本**根目录可运行以下命令。Editor Play 需要真实图形设备，不要加 `-nographics`，也不要加会提前退出的 `-quit`。构建仅包含本场景的开发版，不改项目的 Build Settings 列表。

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f2-x86_64\Editor\Unity.exe'
$exe = "$env:TEMP\II05Player\AreaLight.exe"
& $unity -batchmode -force-d3d11 -projectPath "$PWD" -executeMethod TXYDome.VolumeII.Editor.AreaLightChecks.Play -logFile "$env:TEMP\II05-editor.log" | Out-Host
& $unity -batchmode -quit -projectPath "$PWD" -executeMethod TXYDome.VolumeII.Editor.AreaLightChecks.Build -ii05Build "$exe" -logFile "$env:TEMP\II05-build.log" | Out-Host
& $exe -ii05Check -ii05Shots "$env:TEMP\II05Shots" -force-d3d11 -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$env:TEMP\II05-player.log" | Out-Host
```

`-ii05Shots` 是可选的，会保存含底栏的点光 / 最大面光同机位截图。正常打开场景或不带 `-ii05Check` 启动 Player，不会进行测量或自动退出。
