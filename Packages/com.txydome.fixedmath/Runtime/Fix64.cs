using System;
using System.Buffers.Binary;
using System.Globalization;

namespace Txy.FixedMath
{
    /// <summary>有符号 Q32.32。算术溢出抛异常；乘、除及分数构造向零截断。</summary>
    public readonly struct Fix64 : IEquatable<Fix64>, IComparable<Fix64>
    {
        public const int FractionBits = 32;
        public const long Scale = 1L << FractionBits;
        public const int ByteSize = sizeof(long);
        public static readonly Fix64 Zero = default, One = FromRaw(Scale), Epsilon = FromRaw(1);
        public static readonly Fix64 MinValue = FromRaw(long.MinValue), MaxValue = FromRaw(long.MaxValue);
        public long Raw { get; }
        private Fix64(long raw) { Raw = raw; }
        public static Fix64 FromRaw(long raw) => new Fix64(raw);
        public static Fix64 FromInt(int value) => FromRaw((long)value << FractionBits);
        public static Fix64 FromRatio(long numerator, long denominator) =>
            FromRaw(Wide.Signed(Wide.Ratio(Wide.Mag(numerator), Wide.Mag(denominator)), (numerator < 0) != (denominator < 0)));
        public int TruncateToInt() => (int)(Raw / Scale);
        public int FloorToInt() => (int)(Raw >> FractionBits);

        // 显式展示出口：库不提供从 double 隐式回灌模拟状态的通道。
        public double ToDouble() => (double)Raw / Scale;
        public override string ToString() => ((decimal)Raw / Scale).ToString("0.##########", CultureInfo.InvariantCulture);

        public static Fix64 operator +(Fix64 a, Fix64 b) => FromRaw(checked(a.Raw + b.Raw));
        public static Fix64 operator -(Fix64 a, Fix64 b) => FromRaw(checked(a.Raw - b.Raw));
        public static Fix64 operator -(Fix64 a) => FromRaw(checked(-a.Raw));
        public static Fix64 operator *(Fix64 a, Fix64 b)
        {
            Wide p = Wide.Product(Wide.Mag(a.Raw), Wide.Mag(b.Raw));
            if (p.Hi >> FractionBits != 0) throw new OverflowException();
            return FromRaw(Wide.Signed((p.Hi << FractionBits) | (p.Lo >> FractionBits), (a.Raw < 0) != (b.Raw < 0)));
        }
        public static Fix64 operator /(Fix64 a, Fix64 b) => FromRatio(a.Raw, b.Raw);
        public static Fix64 Abs(Fix64 a) => a.Raw < 0 ? -a : a;
        public static Fix64 Min(Fix64 a, Fix64 b) => a <= b ? a : b;
        public static Fix64 Max(Fix64 a, Fix64 b) => a >= b ? a : b;
        public static Fix64 Clamp(Fix64 value, Fix64 min, Fix64 max)
        {
            if (min > max) throw new ArgumentException("min exceeds max", nameof(min));
            return Max(min, Min(value, max));
        }
        public static Fix64 Sqrt(Fix64 value)
        {
            if (value.Raw < 0) throw new ArgumentOutOfRangeException(nameof(value));
            ulong raw = (ulong)value.Raw;
            return FromRaw((long)new Wide(raw >> 32, raw << 32).Root());
        }

        public int CompareTo(Fix64 other) => Raw.CompareTo(other.Raw);
        public bool Equals(Fix64 other) => Raw == other.Raw;
        public override bool Equals(object obj) => obj is Fix64 other && Equals(other);
        public override int GetHashCode() => Raw.GetHashCode();
        public static bool operator ==(Fix64 a, Fix64 b) => a.Raw == b.Raw;
        public static bool operator !=(Fix64 a, Fix64 b) => a.Raw != b.Raw;
        public static bool operator <(Fix64 a, Fix64 b) => a.Raw < b.Raw;
        public static bool operator >(Fix64 a, Fix64 b) => a.Raw > b.Raw;
        public static bool operator <=(Fix64 a, Fix64 b) => a.Raw <= b.Raw;
        public static bool operator >=(Fix64 a, Fix64 b) => a.Raw >= b.Raw;
        public void WriteLittleEndian(Span<byte> destination) => BinaryPrimitives.WriteInt64LittleEndian(destination, Raw);
        public static Fix64 ReadLittleEndian(ReadOnlySpan<byte> source) => FromRaw(BinaryPrimitives.ReadInt64LittleEndian(source));
    }
}
