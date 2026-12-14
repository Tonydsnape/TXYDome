# 第二册 · 第 10 章｜一条中心线能通过，身体也能吗？

打开 `QueryProbes.unity`，按 **Play**。默认看蓝色起点和金色终点之间的低障。绿色线是一条没有厚度的射线；两侧蓝线标出扫掠半径；红色胶囊停在**首次接触时的胶囊位置**，红短线从真实接触点沿法线伸出。三场景引用同一份 [`TraversalCourse.prefab`](../Shared/TraversalCourse.prefab)，此处使用第一条车道。

| 按键或屏幕按钮 | 观察什么 |
| --- | --- |
| **1 Edge** | 中心线从低障侧面擦过，射线 `clear`，半径 0.38 m 的胶囊却 `HIT`。起点和终点都是 `free`。 |
| **O Remove / Restore** | 不改探针，直接移除／恢复场景中的低障（包括碰撞体）。移除后同一条扫掠也能通过。 |
| **2 Centre** / **3 Free** | 把探针平移到障碍中央／更远的外侧，看两种查询一起命中／一起通过。 |
| **4 Start inside** / **5 Goal inside** | 起点已经占用时显示 `not cast`，而不是把它说成零距离扫中；目标被占用时，途中可以先扫中，目标占用也独立为真。 |

`QueryProbesLab.Sample` 使用同一个起点、方向和路程：`Physics.Raycast` 从胶囊中心出发，`CapsuleCast` 平移整枚胶囊，`CheckCapsule` 分别询问两个静止姿态是否占用。后两种 API 接收的是**端部半球的球心**，不是胶囊外缘。脚底略高于地板，探针不把自己的支撑面当作障碍；可视标记没有有效碰撞体。命中距离是探针从起点平移的距离，不是角色中心到墙面的直线距离。

默认场地实测（Unity 2022.3.62f2 Editor Play、Windows x64 Mono Player）：`Edge` 射线畅通，胶囊推进 **1.314 m** 首次接触；移除低障后两者均畅通。

**复现：** 依次点 `1 → O → O → 2 → 3 → 4 → 5`。也可在 Inspector 修改 `Radius` 并回到 `Edge`，观察中心线不变、扫掠结论却随身体尺寸改变。**边界：** 只查 Default 层、忽略 Trigger，仅测试胶囊的直线平移；两个端点都空不代表中间无阻，反之初始穿透也不能靠 sweep 求解脱离方向。这不是完整角色控制器或动态物体的连续碰撞求解器。

## 三场景联合验收

在编辑器非 Play 状态运行 **Demo Lab → Volume II → Check shared course and scene order**，检查 prefab 引用、场地碰撞体和 Build Settings；**Run three scenes in Play Mode** 会实际进入 Play，依次跑 **10 → 11 → 9**，完成后退出 Play。在 Console 查看 `[VOLUME II]` 和最后的 `[VOLUME II PLAY] PASS`。

也可在**未被编辑器占用的工程或独立副本**根目录使用 PowerShell。验收自行退出，不给 Play 命令加 `-quit`。

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f2-x86_64\Editor\Unity.exe'
$checks = 'TXYDome.VolumeII.Editor.VolumeIIChecks'
& $unity -batchmode -nographics -projectPath "$PWD" -executeMethod "$checks.Play" -logFile - | Out-Host
```

可选的 Windows x64 Mono Development Player 仅打包这三关，额外编入验收脚本。需 Windows Build Support 和可用的图形桌面。正常打包不含自动切关／退出行为。

```powershell
$out = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ("volume-ii-" + [guid]::NewGuid()))
$exe = Join-Path $out.FullName 'Course.exe'
& $unity -batchmode -nographics -quit -projectPath "$PWD" -executeMethod "$checks.BuildPlayProbe" -volumeBuild "$exe" -logFile - | Out-Host
if ($LASTEXITCODE -eq 0) {
    & $exe -screen-fullscreen 0 -screen-width 1080 -screen-height 640 -volumeImages "$($out.FullName)" -logFile - | Out-Host
}
```
