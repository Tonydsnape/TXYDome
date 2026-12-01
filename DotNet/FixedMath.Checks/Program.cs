using System;
using System.Buffers.Binary;
using System.IO;
using System.Numerics;
using System.Security.Cryptography;
using Txy.FixedMath;
using TXYDome.FixedLockstep;

// 可离线运行的协议一致性套件。BigInteger / Math.Sin 等只在测试侧作独立参考。
internal static class Program
{
    private static readonly BigInteger Scale = BigInteger.One << 32;
    private static ulong seed = 0xc13fa9a902a6328f;
    private static int assertions;
    private static double trigError, angleError;
    private static ulong Next() { seed ^= seed << 13; seed ^= seed >> 7; seed ^= seed << 17; return seed; }
    private static void Check(bool ok, string why)
    { assertions++; if (!ok) throw new Exception($"[{assertions}] {why}"); }
    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); } catch (T) { assertions++; return; }
        throw new Exception("Expected " + typeof(T).Name);
    }
    private static void EqualRaw(BigInteger expected, Func<Fix64> op)
    {
        if (expected < long.MinValue || expected > long.MaxValue) Throws<OverflowException>(() => op());
        else Check(op().Raw == expected, "raw result != " + expected);
    }
    private static void Arithmetic(long a, long b)
    {
        Fix64 x = Fix64.FromRaw(a), y = Fix64.FromRaw(b);
        EqualRaw((BigInteger)a + b, () => x + y);
        EqualRaw((BigInteger)a - b, () => x - y);
        EqualRaw((BigInteger)a * b / Scale, () => x * y);
        if (b == 0) Throws<DivideByZeroException>(() => _ = x / y);
        else EqualRaw((BigInteger)a * Scale / b, () => x / y);
        if (a >= 0)
        {
            BigInteger r = Fix64.Sqrt(x).Raw, v = (BigInteger)a << 32;
            Check(r * r <= v && (r + 1) * (r + 1) > v, "sqrt must be exact integer floor");
        }
        Span<byte> bytes = stackalloc byte[8];
        x.WriteLittleEndian(bytes);
        Check(Fix64.ReadLittleEndian(bytes) == x && BinaryPrimitives.ReadInt64LittleEndian(bytes) == a, "wire scalar");
    }
    private static void Direction(long a, long b)
    {
        if (a == 0 && b == 0) return;
        uint angle = Turn32.Atan2(Fix64.FromRaw(b), Fix64.FromRaw(a)).Raw;
        double reference = Math.Atan2(b, a) * (4294967296.0 / Math.Tau);
        double diff = Math.Abs(Math.IEEERemainder(angle - reference, 4294967296.0));
        angleError = Math.Max(angleError, diff);
        Check(diff < 1.1, "atan2 direction error: " + diff);
    }
    private static void Trig(uint raw)
    {
        var angle = Turn32.FromRaw(raw);
        angle.SinCos(out var s, out var c);
        double radians = raw * (Math.Tau / 4294967296.0);
        double diff = Math.Max(Math.Abs(s.Raw - Math.Sin(radians) * Fix64.Scale), Math.Abs(c.Raw - Math.Cos(radians) * Fix64.Scale));
        trigError = Math.Max(trigError, diff);
        Check(diff < 1.1, "SinCos error: " + diff);
        Check(Turn32.FromRaw(unchecked(raw + Turn32.Quarter)).Sin() == c, "quadrant rotation");
    }
    private static void Vectors()
    {
        Fix64 one = Fix64.One, zero = default;
        FixVec3 x = new FixVec3(one, zero, zero), y = new FixVec3(zero, one, zero), z = new FixVec3(zero, zero, one);
        Check(FixVec3.Cross(x, y) == z && FixVec3.Cross(y, x) == z * -one && FixVec3.Dot(x, y) == zero, "right handed axes");
        var basis = new FixVec2(one, zero);
        Check(basis.Rotate(Turn32.FromDegrees(Fix64.FromInt(90))) == new FixVec2(zero, one), "quarter turn");
        Check(!default(FixVec2).TryNormalize(out var empty) && empty == default, "zero unit");
        var huge = new FixVec3(Fix64.MinValue, Fix64.MinValue, Fix64.MinValue);
        Throws<OverflowException>(() => huge.Length());
        Check(huge.TryNormalize(out var unit) && Math.Abs(unit.Length().Raw - Fix64.Scale) <= 3, "full-range unit");
        Check(new FixVec2(Fix64.Epsilon, Fix64.Epsilon).TryNormalize(out var tiny) &&
            Math.Abs(tiny.X.Raw - Fix64.Scale / Math.Sqrt(2)) <= 1, "one-ULP unit");
        var wire = new byte[FixVec3.ByteSize];
        var vector = new FixVec3(Fix64.FromRaw(-2), Fix64.Epsilon, Fix64.MinValue);
        vector.WriteLittleEndian(wire);
        Check(FixVec3.ReadLittleEndian(wire) == vector && Convert.ToHexString(wire) ==
            "FEFFFFFFFFFFFFFF01000000000000000000000000000080", "three component wire order");
        var shortWire = new byte[FixVec2.ByteSize - 1];
        Throws<ArgumentOutOfRangeException>(() => new FixVec2(one, one).WriteLittleEndian(shortWire));
        Check(Array.TrueForAll(shortWire, b => b == 0), "failed write changed buffer");
        var planar = new FixVec2(vector.Y, vector.X);
        planar.WriteLittleEndian(wire);
        Check(FixVec2.ReadLittleEndian(wire) == planar, "two component wire");
        for (int i = 0; i < 1200; i++)
        {
            var a = unchecked((long)Next()) / 2; var b = unchecked((long)Next()) / 2; var c = unchecked((long)Next()) / 2;
            var v = new FixVec3(Fix64.FromRaw(a), Fix64.FromRaw(b), Fix64.FromRaw(c));
            BigInteger square = (BigInteger)a * a + (BigInteger)b * b + (BigInteger)c * c;
            BigInteger root = v.Length().Raw;
            Check(root * root <= square && (root + 1) * (root + 1) > square, "wide vector norm");
            Check(v.TryNormalize(out var n) && Math.Abs(n.Length().Raw - Fix64.Scale) <= 3, "unit length");
        }
    }
    private static void Replay()
    {
        using var stream = new MemoryStream();
        FlightState.WriteTrace(stream);
        byte[] bytes = stream.ToArray();
        Check(bytes.Length == 19212 && Convert.ToHexString(SHA256.HashData(bytes)) ==
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Golden.sha256.txt")).Trim(), "protocol v1 golden");
        Throws<ArgumentOutOfRangeException>(() => default(FlightState).Step(3));
        FlightState last = default;
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < FlightState.FrameCount; i++) last = last.Step(FlightState.CommandAt(i));
        long bytesAllocated = GC.GetAllocatedBytesForCurrentThread() - start;
        Check(last.Frame == 600 && bytesAllocated == 0, "simulation allocated: " + bytesAllocated);
    }
    private static void Main()
    {
        long[] edges = { long.MinValue, long.MinValue + 1, -Fix64.Scale - 1, -Fix64.Scale, -2, -1, 0, 1, 2,
            Fix64.Scale - 1, Fix64.Scale, Fix64.Scale + 1, long.MaxValue - 1, long.MaxValue };
        foreach (long a in edges) foreach (long b in edges) { Arithmetic(a, b); Direction(a, b); }
        for (int i = 0; i < 5000; i++)
        {
            long a = unchecked((long)Next()), b = unchecked((long)Next());
            Arithmetic(a, b); Arithmetic(a >> 27, b >> 26); Direction(a, b);
        }
        for (int i = 0; i < 16384; i++) Trig((uint)i << 18);
        foreach (uint a in new[] { 0u, Turn32.Quarter, Turn32.Half, Turn32.Half + Turn32.Quarter })
        { Trig(unchecked(a - 1)); Trig(a); Trig(unchecked(a + 1)); }
        Check(Turn32.FromDegrees(Fix64.FromInt(-90)).ToDegrees() == Fix64.FromInt(270), "negative degrees wrap");
        Check(Turn32.FromRaw(1).DeltaTurnsTo(Turn32.FromRaw(uint.MaxValue)).Raw == -2 &&
            default(Turn32).DeltaTurnsTo(Turn32.FromRaw(Turn32.Half)).Raw == -2147483648L, "shortest arc tie and wrap");
        for (int i = 0; i <= 4096; i++)
        {
            var value = Fix64.FromRaw(-Fix64.Scale + ((long)i << 21));
            double asin = Math.Asin(value.ToDouble()) * (4294967296.0 / Math.Tau);
            double acos = Math.Acos(value.ToDouble()) * (4294967296.0 / Math.Tau);
            Check(Math.Abs(Math.IEEERemainder(Turn32.Asin(value).Raw - asin, 4294967296.0)) < 1.1 &&
                Math.Abs(Turn32.Acos(value).Raw - acos) < 1.1, "inverse trig");
        }
        Check(Turn32.FromDegrees(Fix64.FromInt(45)).Tan() == Fix64.One, "tan 45");
        Throws<DivideByZeroException>(() => Turn32.FromRaw(Turn32.Quarter).Tan());
        Throws<ArgumentOutOfRangeException>(() => Turn32.Acos(Fix64.One + Fix64.Epsilon));
        Check(Fix64.FromRatio(-3, 2).FloorToInt() == -2 && Fix64.FromRatio(-3, 2).TruncateToInt() == -1, "rounding");
        Throws<OverflowException>(() => Fix64.Abs(Fix64.MinValue));
        Throws<ArgumentOutOfRangeException>(() => Fix64.Sqrt(-Fix64.Epsilon));
        Throws<ArgumentException>(() => Turn32.Atan2(default, default));
        Throws<ArgumentException>(() => Fix64.Clamp(default, Fix64.One, default));
        Throws<ArgumentOutOfRangeException>(() => Fix64.ReadLittleEndian(new byte[7]));
        var wire = new byte[8];
        Fix64.FromRaw(-2).WriteLittleEndian(wire);
        Check(Convert.ToHexString(wire) == "FEFFFFFFFFFFFFFF", "signed little endian");
        Turn32.FromRaw(0xfedcba98).WriteLittleEndian(wire);
        Check(Convert.ToHexString(wire, 0, 4) == "98BADCFE" && Turn32.ReadLittleEndian(wire).Raw == 0xfedcba98, "angle wire");
        Vectors(); Replay();
        Console.WriteLine($"PASS {assertions} checks; sampled peak SinCos={trigError:F4} raw ULP, Atan2={angleError:F4} angle ULP; 600 warm ticks: 0 B allocated.");
    }
}
