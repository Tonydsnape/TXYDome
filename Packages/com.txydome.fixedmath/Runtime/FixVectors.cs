using System;

namespace Txy.FixedMath
{
    internal static class VectorMath
    {
        internal static ulong Length(ulong x, ulong y, ulong z) =>
            Wide.Product(x, x).Add(Wide.Product(y, y)).Add(Wide.Product(z, z)).Root();

        internal static bool Unit(Fix64 x, Fix64 y, Fix64 z, out FixVec3 result)
        {
            ulong ax = Wide.Mag(x.Raw), ay = Wide.Mag(y.Raw), az = Wide.Mag(z.Raw);
            ulong peak = Math.Max(ax, Math.Max(ay, az));
            if (peak == 0) { result = default; return false; }
            // 即使原始分量只有 1 ULP，也不能先把长度舍入成 1 ULP 再除：那会把 (1,1) 变成 (1,1) 而非单位向量。
            while (peak < (1UL << 60)) { ax <<= 1; ay <<= 1; az <<= 1; peak <<= 1; }
            ulong length = Length(ax, ay, az);
            result = new FixVec3(Component(ax, length, x.Raw), Component(ay, length, y.Raw), Component(az, length, z.Raw));
            return true;
        }

        private static Fix64 Component(ulong value, ulong length, long signed) =>
            Fix64.FromRaw(Wide.Signed(Wide.Ratio(value, length), signed < 0));
    }

    public readonly struct FixVec2 : IEquatable<FixVec2>
    {
        public const int ByteSize = Fix64.ByteSize * 2;
        public readonly Fix64 X, Y;
        public FixVec2(Fix64 x, Fix64 y) { X = x; Y = y; }
        public static FixVec2 operator +(FixVec2 a, FixVec2 b) => new FixVec2(a.X + b.X, a.Y + b.Y);
        public static FixVec2 operator -(FixVec2 a, FixVec2 b) => new FixVec2(a.X - b.X, a.Y - b.Y);
        public static FixVec2 operator *(FixVec2 v, Fix64 s) => new FixVec2(v.X * s, v.Y * s);
        public static Fix64 Dot(FixVec2 a, FixVec2 b) => a.X * b.X + a.Y * b.Y;
        public Fix64 Length() => Fix64.FromRaw(checked((long)VectorMath.Length(Wide.Mag(X.Raw), Wide.Mag(Y.Raw), 0)));
        public bool TryNormalize(out FixVec2 unit)
        {
            bool ok = VectorMath.Unit(X, Y, default, out FixVec3 v);
            unit = new FixVec2(v.X, v.Y);
            return ok;
        }
        public FixVec2 Rotate(Turn32 angle)
        {
            angle.SinCos(out Fix64 sin, out Fix64 cos);
            return new FixVec2(X * cos - Y * sin, X * sin + Y * cos);
        }
        public bool Equals(FixVec2 other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is FixVec2 other && Equals(other);
        public override int GetHashCode() => unchecked(X.GetHashCode() * 397 ^ Y.GetHashCode());
        public static bool operator ==(FixVec2 a, FixVec2 b) => a.Equals(b);
        public static bool operator !=(FixVec2 a, FixVec2 b) => !a.Equals(b);
        public void WriteLittleEndian(Span<byte> destination)
        {
            if (destination.Length < ByteSize) throw new ArgumentOutOfRangeException(nameof(destination));
            X.WriteLittleEndian(destination);
            Y.WriteLittleEndian(destination.Slice(Fix64.ByteSize));
        }
        public static FixVec2 ReadLittleEndian(ReadOnlySpan<byte> source) =>
            new FixVec2(Fix64.ReadLittleEndian(source), Fix64.ReadLittleEndian(source.Slice(Fix64.ByteSize)));
    }

    public readonly struct FixVec3 : IEquatable<FixVec3>
    {
        public const int ByteSize = Fix64.ByteSize * 3;
        public readonly Fix64 X, Y, Z;
        public FixVec3(Fix64 x, Fix64 y, Fix64 z) { X = x; Y = y; Z = z; }
        public static FixVec3 operator +(FixVec3 a, FixVec3 b) => new FixVec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static FixVec3 operator -(FixVec3 a, FixVec3 b) => new FixVec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static FixVec3 operator *(FixVec3 v, Fix64 s) => new FixVec3(v.X * s, v.Y * s, v.Z * s);
        public static Fix64 Dot(FixVec3 a, FixVec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static FixVec3 Cross(FixVec3 a, FixVec3 b) => new FixVec3(
            a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public Fix64 Length() => Fix64.FromRaw(checked((long)VectorMath.Length(Wide.Mag(X.Raw), Wide.Mag(Y.Raw), Wide.Mag(Z.Raw))));
        public bool TryNormalize(out FixVec3 unit) => VectorMath.Unit(X, Y, Z, out unit);
        public bool Equals(FixVec3 other) => X == other.X && Y == other.Y && Z == other.Z;
        public override bool Equals(object obj) => obj is FixVec3 other && Equals(other);
        public override int GetHashCode() => unchecked((X.GetHashCode() * 397 ^ Y.GetHashCode()) * 397 ^ Z.GetHashCode());
        public static bool operator ==(FixVec3 a, FixVec3 b) => a.Equals(b);
        public static bool operator !=(FixVec3 a, FixVec3 b) => !a.Equals(b);
        public void WriteLittleEndian(Span<byte> destination)
        {
            if (destination.Length < ByteSize) throw new ArgumentOutOfRangeException(nameof(destination));
            X.WriteLittleEndian(destination);
            Y.WriteLittleEndian(destination.Slice(Fix64.ByteSize));
            Z.WriteLittleEndian(destination.Slice(2 * Fix64.ByteSize));
        }
        public static FixVec3 ReadLittleEndian(ReadOnlySpan<byte> source) => new FixVec3(
            Fix64.ReadLittleEndian(source), Fix64.ReadLittleEndian(source.Slice(Fix64.ByteSize)),
            Fix64.ReadLittleEndian(source.Slice(2 * Fix64.ByteSize)));
    }
}
