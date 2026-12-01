# 第 7 章 · 按字节长出来的火山口

**实验问题：只收到文件开头，能否先看到整个模型的轮廓；再收到细节时，能否复用已有点，最终还原正确的三角形？** 场景中的火山口是原创非对称山脊与洼地，不使用下载的模型或预先创建的 LOD。

## 入口与操作

打开 `CalderaStream.unity`，按 **Play**。一个空 `Mesh` 从本地 `Caldera.bytes` 以默认 **1,200 B/s** 接收数据。注意 `Bytes in` 会持续前进，但 `Committed` 字节、可见顶点数和山脊轮廓只在完整块到达时变化。

| 操作 | 复现实验 |
| --- | --- |
| **R** | 丢弃接收状态和可见几何，从字节 0 重播，保留所选速率和视角。 |
| **Space**、**N** | 暂停/继续；N 补齐到下一档并停住。想逐档看：重播后马上按 N，从粗糙环山一路补到细山脊。 |
| **B**、**←/→** | 在 1、2、4 倍带宽间切换，或绕山观察轮廓。也可用底部按钮。带宽不影响最终结果。 |

## 从原始模型到可显示的前缀

1. **离线取样与焊接。** `Editor/CalderaSource.cs` 在 8 m × 8 m 区域生成 64 × 64 个四边形，拆成 8,192 个三角形。编码的输入是展开的 24,576 个 `float3` 角点。用 XZ 格坐标焊接重复顶点，保留 4,225 个不同位置；拒绝同格不同高度、非法范围或非约定绕序。生成函数只编入编辑器，不在 Player 中“猜”未收到的山形。
2. **编码。** `CAL1` 小端头为 14 B：四字节标识、粗格边长和层数各一字节、水平跨度和高度满量程各一个 float。格点 X/Z 和格内对角线可推导，不传索引。高度在 0～4 m 内量化为无符号 16 位，舍入误差至多半个量化步长。基础块后每层边长加倍，只存**不是偶行偶列**的新点，全部按行序写入。
3. **交付与解码。** `CalderaLab.cs` 只按时间预算交付字节；`CalderaStream.cs` 只持有已交付的头或当前块，不持有完整文件。收到半块时上一层网格保持原样；收齐后继承偶行偶列的顶点、解码新高度、生成索引并重算法线，更新**同一个** Unity Mesh。16/32/64 格的完整网格并未预建。收流早于最后块结束会报截断，最后块之后还有字节也会报错。

## 复现与验收

退出 Play 后选 **Demo Lab → 07 Caldera stream → Run scene checks**。验收独立重编码并与场景实际引用的 `.bytes` 逐字节比对；每块都先故意少给 1 B，确认可见层不变，再补齐。下表的最大高度误差是在**全部原始格点**上比较源高度与当前可见三角面上的重心插值，不是平均误差。终态另对全部 24,576 个三角角点按顺序展开索引，比对原始位置，覆盖对角线、绕序与索引范围。

| 可见阶段（单边格数） | 已提交累计字节，含头 | 顶点 / 三角形 | 本机 Unity 最大高度误差 |
| --- | ---: | ---: | ---: |
| 1 · 8 | 176 B | 81 / 128 | 1.5883260 m |
| 2 · 16 | 592 B | 289 / 512 | 0.8797433 m |
| 3 · 32 | 2,192 B | 1,089 / 2,048 | 0.3823822 m |
| 4 · 64 | 8,464 B | 4,225 / 8,192 | 0.0000305 m |

**字节口径：** 原始位置三角形汤为 294,912 B（角点数 × 12）；常规索引基线为 99,852 B（唯一位置数 × 12 + 索引数 × 2）。这两项是按数组元素计算的有效载荷。交付的二进制文件实长 **8,464 B**，相对两者分别少 97.13% 和 91.52%；包含头和全部细化块，不含 Unity 导入/包封装。首个可见阶段只需文件的 2.08%，但此时相对原始格点仍有米级误差。若改了源地形，用 **Rebake packet** 重新生成后再验收。

**播放实测：** Windows Mono Player、D3D11、1080 × 640，默认模拟带宽下，一次从重播到观察到粗模为 **0.162 s**，到终态为 **7.063 s**；受预算累计和帧边界影响，不是网络基准。相同机位的首末帧中央区域有 137,307 个像素发生变化。

**边界：** 格坐标和单值高度是假设，不是对任意扫描网格都能达到的压缩率。悬垂、洞穴、任意拓扑、UV/硬法线接缝、材质和纹理都不在载荷内；法线由几何重建。源字节整体驻留在本地发送端，模拟的是可见数据前缀，不是 HTTP、磁盘延迟、丢包或实际低内存网络客户端。每层仍需重建索引和上传网格；没有测移动设备帧率或 GPU 显存。

### 两章共用的批处理与播放验收

在仓库根目录的 PowerShell 运行；若工程已在 Unity 中打开，改用上述菜单，不要关闭占用它的实例。

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f2-x86_64\Editor\Unity.exe'
$checks = 'TXYDome.GraphicsLab.Editor.GraphicsSceneChecks'
& $unity -batchmode -nographics -quit -projectPath "$PWD" -executeMethod "$checks.RunAll" -logFile - | Out-Host
```

可选 Windows 播放探针需要 Windows Build Support 和可用图形桌面。它仅为此构建临时选用 Mono，恢复原脚本后端，不更改 Build Settings 的场景列表。普通 Play 不会自动切章或退出。

```powershell
$out = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ("graphics-" + [guid]::NewGuid()))
$exe = Join-Path $out.FullName 'GraphicsLab.exe'
& $unity -batchmode -nographics -quit -projectPath "$PWD" -executeMethod "$checks.BuildPlayProbe" -graphicsBuild "$exe" -logFile - | Out-Host
if ($LASTEXITCODE -eq 0) { & $exe -screen-fullscreen 0 -screen-width 1080 -screen-height 640 -graphicsImages "$($out.FullName)" -logFile - | Out-Host }
```

两条 `[GRAPHICS PLAY] PASS` 分别要求 A/B 中央画面非空，逐像素差异不超过前景像素的万分之一，以及首层、末层都按模拟带宽播放、三角面可见且画面发生变化。几何与材质数值另要求完全相同；相交部件边缘的光栅采样可能随绘制次序变化。PNG 保存了含 HUD 的完整帧；比较时不含顶部和底部的文字。
