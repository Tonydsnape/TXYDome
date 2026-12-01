# Txy.FixedMath · 确定性定点数学

为 Unity 客户端和 C# 服务端共享帧同步逻辑设计。两端**编译同一目录 `Runtime/`**：没有两份移植代码，没有 UnityEngine、平台数学库、原生插件、第三方包或可变全局模拟状态。库的职责是数值一致，不是网络传输、物理引擎或反作弊。

## 接入

| 使用方 | 接入方法 |
| --- | --- |
| 当前 Unity 项目 | 已嵌入 `Packages/com.txydome.fixedmath`；普通脚本直接 `using Txy.FixedMath;`。自定义 asmdef 请添加对 `Txy.FixedMath` 的引用。 |
| 其他 Unity 项目 | 在 Package Manager 选择 **Add package from disk**，选本目录的 `package.json`；或将整个包作为 embedded package 纳入项目版本控制。已验证的编辑器基线为 2022.3.62f2。 |
| .NET 服务端 | 引用仓库中的 `DotNet/Txy.FixedMath/Txy.FixedMath.csproj`。目标为 **.NET Standard 2.1**；支持该规范的运行时才能使用，不支持经典 .NET Framework。 |
| 私有 NuGet 源 | 仓库根目录运行 `dotnet pack DotNet/Txy.FixedMath -c Release -o <输出目录>`。得到 `Txy.FixedMath.1.0.0.nupkg`，可从本地目录或自己的源引用；本项目没有发布到公共源。 |

```csharp
using Txy.FixedMath;

var speed = Fix64.FromRatio(15, 2);        // 7.5 个世界单位/秒，避免先写成 float
var distance = speed / Fix64.FromInt(30);  // 本 tick 行进 0.25 单位
var yaw = Turn32.FromDegrees(Fix64.FromInt(90));
yaw.SinCos(out var sin, out var cos);
var step = new FixVec3(cos, Fix64.Zero, sin) * distance;
// step.Z.Raw == 1073741824；仅渲染层用 step.Z.ToDouble()。
```

## v1 数值契约

| 项目 | 约定 |
| --- | --- |
| `Fix64` | 有符号 Q32.32，以 `long Raw` 存储。范围 `[-2147483648, 2147483648)`（最大值比右端点小 1 ULP）；最小步长约 `2.3283064365e-10`。`default` 是零。 |
| 构造、加减乘除 | `FromInt` 精确；`FromRatio`、乘、除向零截断。乘法先保留完整 128 位积，再缩放；不会因暂时超出 `long` 而误报溢出。超出结果范围抛 `OverflowException`，**不回绕、不饱和**；除零抛 `DivideByZeroException`。 |
| 取整与平方根 | `FloorToInt(-1.5) == -2`，`TruncateToInt(-1.5) == -1`。`Sqrt` 返回不超过真值的最大可表示数；负数抛 `ArgumentOutOfRangeException`。`Abs(MinValue)` 和 `-MinValue` 溢出。 |
| `Turn32` | 使用 `uint` 圈角，`0x40000000` 是四分之一圈；正方向为逆时针。加减按一圈回绕。`FromDegrees` 向零量化；`ToDegrees` 返回 `[0,360)`。`DeltaTurnsTo` 表示最短有符号圈数，半圈平局选择负方向。 |
| 三角函数 | `SinCos` 共用一次 40 次迭代的整数 CORDIC；`Sin`、`Cos`、`Tan` 和 `Atan2(y,x)`、`Asin`、`Acos` 均可独立调用。四个轴向的正余弦精确。`Tan` 在奇数个四分之一圈除零，邻近极点可能溢出；`Atan2(0,0)` 抛 `ArgumentException`；`Asin/Acos` 输入必须在 `[-1,1]`，结果为回绕的 `Turn32`（例如 `asin(-1)` 为 270°）。 |
| `FixVec2` / `FixVec3` | 加减、标量乘、点积、长度、归一化；二维可按圈角旋转，三维叉积为右手系。点积／叉积按标量运算顺序计算：**中间项**溢出也会报错，不承诺靠后续相消恢复。长度用宽整数累加各分量的原始平方并向下开方。 |
| 归一化 | `TryNormalize` 对零向量返回 `false` 并输出零；非零值先保留足够精度再求单位向量。即使输入长度超出标量范围（单独调用 `Length()` 会溢出），归一化仍可使用。 |

所有作用于模拟状态的计算都是整数运算。`ToDouble()` 和十进制 `ToString()` 是**展示出口**，不用于存档、网络比较或重建状态。热路径不使用 `BigInteger`、反射或逐 tick 堆分配；三角表在类型初始化时建立一次。`BigInteger` 只存在于独立测试程序中。

## 协议与升级

- `Fix64` 固定 **8 字节小端有符号补码**；`Turn32` 固定 **4 字节小端无符号**。使用 `WriteLittleEndian` / `ReadLittleEndian`，缓冲区过短会抛异常。二维和三维向量按 `X,Y[,Z]` 依次写标量，不复制结构体内存。例：标量 raw `-2` 编码为 `FE FF FF FF FF FF FF FF`，这不是数值 `-2.0`。
- 锁步房间与回放必须记录**数值协议版本、业务逻辑版本、固定 tick 率和输入顺序**。更换舍入方式、三角表、运算顺序或溢出策略都可能造成失步，即使 API 签名不变。不要在同一对局混用不同构建，也不要只比较最终坐标或 `.GetHashCode()`。
- 状态越界是配置或逻辑错误：在输入边界验证玩法允许的速度、坐标、持续帧数和分母。不要一端吞掉异常、另一端继续推进。定点数也不能自动修复不同的实体迭代顺序、随机种子、丢失输入或非确定性物理。
- 冻结样本的 SHA-256 位于第二章 `Golden.sha256.txt`。改变协议时建立新版本与新样本，并保留旧回放的解释方式；不要仅为了让测试通过而覆盖旧摘要。

## 验证与上线边界

仓库根目录执行 `dotnet run --project DotNet/FixedMath.Checks -c Release`。套件用独立 `BigInteger` 结果核对整数边界、随机乘除、溢出和开方；以双精度数学作**测试侧**参考，采样角度与方向，核对线格式、极小／极大向量和回放。正余弦与 `Atan2` 的采样门槛分别是 1.1 个标量 ULP 和 1.1 个圈角刻度，**不是对全域误差的数学证明**。

第二章的 README 给出了 .NET 与 Unity 逐字节对账命令。上线前应在实际目标架构、脚本后端及编译选项重跑一致性套件，为本项目的实体数与 tick 预算做性能压测，并用业务真实输入补充回放。不承诺与 Unity Physics、浮点物理或不同协议版本逐位相同。
