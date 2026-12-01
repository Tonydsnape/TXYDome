using System;
using System.Buffers.Binary;

namespace Txy.FixedMath
{
    /// <summary>无符号二进制角：2^32 个刻度为一圈，与定点标量不同，角度加减故意回绕。</summary>
    public readonly struct Turn32 : IEquatable<Turn32>
    {
        public const int ByteSize = sizeof(uint);
        public const uint Quarter = 1u << 30, Half = 1u << 31;
        public uint Raw { get; }
        private Turn32(uint raw) { Raw = raw; }
        public static Turn32 FromRaw(uint raw) => new Turn32(raw);
        public static Turn32 FromTurns(Fix64 turns) => FromRaw(unchecked((uint)turns.Raw));
        public static Turn32 FromDegrees(Fix64 degrees) => FromRaw(unchecked((uint)(degrees.Raw / 360)));
        public Fix64 ToTurns() => Fix64.FromRaw(Raw);
        public Fix64 ToDegrees() => Fix64.FromRaw(360L * Raw);
        /// <summary>从当前角走向目标的最短有符号圈数；恰好半圈时固定选负半圈。</summary>
        public Fix64 DeltaTurnsTo(Turn32 target) => Fix64.FromRaw(unchecked((int)(target.Raw - Raw)));
        public static Turn32 operator +(Turn32 a, Turn32 b) => FromRaw(unchecked(a.Raw + b.Raw));
        public static Turn32 operator -(Turn32 a, Turn32 b) => FromRaw(unchecked(a.Raw - b.Raw));
        public bool Equals(Turn32 other) => Raw == other.Raw;
        public override bool Equals(object obj) => obj is Turn32 other && Equals(other);
        public override int GetHashCode() => unchecked((int)Raw);
        public static bool operator ==(Turn32 a, Turn32 b) => a.Equals(b);
        public static bool operator !=(Turn32 a, Turn32 b) => !a.Equals(b);
        public void WriteLittleEndian(Span<byte> dst) => BinaryPrimitives.WriteUInt32LittleEndian(dst, Raw);
        public static Turn32 ReadLittleEndian(ReadOnlySpan<byte> src) => FromRaw(BinaryPrimitives.ReadUInt32LittleEndian(src));

        // 冻结的协议常量：round(atan(2^-i) / (2*pi) * 2^48)。运行时绝不调用平台 libm 生成表。
        private static readonly long[] Angles = {
            35184372088832,20770547670515,10974586953444,5570871696862,2796246208089,1399486241028,
            699913886760,349978300884,174991820497,87496244017,43748163730,21874087080,10937044192,
            5468522177,2734261099,1367130551,683565276,341782638,170891319,85445659,42722830,21361415,
            10680707,5340354,2670177,1335088,667544,333772,166886,83443,41722,20861,10430,5215,2608,
            1304,652,326,163,81
        };

        public void SinCos(out Fix64 sin, out Fix64 cos)
        {
            long z = (long)(Raw & (Quarter - 1)) << 16;
            long x = Fix64.Scale, y = 0;
            if (z != 0)
            {
                // Q48 增益倒数；额外 16 个保护位使最后才量化到 Q32.32。
                x = 170926505739102L;
                for (int i = 0; i < Angles.Length; i++)
                {
                    long dx = y >> i, dy = x >> i;
                    if (z >= 0) { x -= dx; y += dy; z -= Angles[i]; }
                    else { x += dx; y -= dy; z += Angles[i]; }
                }
                x = (x + 32768) >> 16;
                y = (y + 32768) >> 16;
            }
            switch (Raw >> 30)
            {
                case 0: cos = Fix64.FromRaw(x); sin = Fix64.FromRaw(y); break;
                case 1: cos = Fix64.FromRaw(-y); sin = Fix64.FromRaw(x); break;
                case 2: cos = Fix64.FromRaw(-x); sin = Fix64.FromRaw(-y); break;
                default: cos = Fix64.FromRaw(y); sin = Fix64.FromRaw(-x); break;
            }
        }
        public Fix64 Sin() { SinCos(out Fix64 s, out _); return s; }
        public Fix64 Cos() { SinCos(out _, out Fix64 c); return c; }
        public Fix64 Tan() { SinCos(out Fix64 s, out Fix64 c); return s / c; }

        private static Fix64 UnitComplement(Fix64 value)
        {
            if (value < -Fix64.One || value > Fix64.One) throw new ArgumentOutOfRangeException(nameof(value));
            ulong magnitude = Wide.Mag(value.Raw);
            if (magnitude == 0) return Fix64.One;
            if (magnitude == Fix64.Scale) return Fix64.Zero;
            // 1 的平方对应 raw 的 2^64。用无符号减法精确得到 2^64 - raw^2，再开方；
            // 若先做 Q32.32 乘法，接近端点时少量截断会被反三角函数放大。
            return Fix64.FromRaw((long)new Wide(0, unchecked(0UL - magnitude * magnitude)).Root());
        }
        public static Turn32 Asin(Fix64 value) => Atan2(value, UnitComplement(value));
        public static Turn32 Acos(Fix64 value) => Atan2(UnitComplement(value), value);

        public static Turn32 Atan2(Fix64 y, Fix64 x)
        {
            if (x.Raw == 0 && y.Raw == 0) throw new ArgumentException("A zero vector has no direction.");
            if (x.Raw == 0) return FromRaw(y.Raw > 0 ? Quarter : Half + Quarter);
            if (y.Raw == 0) return FromRaw(x.Raw > 0 ? 0u : Half);
            ulong ax = Wide.Mag(x.Raw), ay = Wide.Mag(y.Raw), peak = Math.Max(ax, ay);
            // 共同缩放不改变方向。为最小非零向量补足有效位，也给最大向量的旋转留出余量。
            while (peak >= (1UL << 60)) { ax >>= 1; ay >>= 1; peak >>= 1; }
            while (peak < (1UL << 59)) { ax <<= 1; ay <<= 1; peak <<= 1; }
            long vx = (long)ax, vy = (long)ay, z = 0;
            for (int i = 0; i < Angles.Length && vy != 0; i++)
            {
                long dx = vy >> i, dy = vx >> i;
                if (vy > 0) { vx += dx; vy -= dy; z += Angles[i]; }
                else { vx -= dx; vy += dy; z -= Angles[i]; }
            }
            long angle = (z + 32768) >> 16;
            if (x.Raw < 0) angle = Half - angle;
            return FromRaw(unchecked((uint)(y.Raw < 0 ? -angle : angle)));
        }
    }
}
