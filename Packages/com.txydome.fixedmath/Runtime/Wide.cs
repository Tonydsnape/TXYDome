using System;

namespace Txy.FixedMath
{
    // Unity 2022 没有 UInt128。只实现这里需要的宽乘积、累加和开方；不依赖 BigInteger 或 unsafe。
    internal readonly struct Wide
    {
        internal readonly ulong Hi, Lo;
        internal Wide(ulong hi, ulong lo) { Hi = hi; Lo = lo; }

        internal static ulong Mag(long x) => x < 0 ? unchecked(0UL - (ulong)x) : (ulong)x;

        internal static long Signed(ulong magnitude, bool negative)
        {
            if (magnitude > (negative ? 1UL << 63 : (ulong)long.MaxValue)) throw new OverflowException();
            return negative ? unchecked(-(long)magnitude) : (long)magnitude;
        }

        internal static Wide Product(ulong a, ulong b)
        {
            unchecked
            {
                ulong al = (uint)a, ah = a >> 32, bl = (uint)b, bh = b >> 32;
                ulong low = al * bl, cross1 = ah * bl, cross2 = al * bh;
                ulong middle = (low >> 32) + (uint)cross1 + (uint)cross2;
                return new Wide(ah * bh + (cross1 >> 32) + (cross2 >> 32) + (middle >> 32),
                    (middle << 32) | (uint)low);
            }
        }

        internal Wide Add(Wide other)
        {
            ulong low = unchecked(Lo + other.Lo);
            return new Wide(checked(Hi + other.Hi + (low < Lo ? 1UL : 0UL)), low);
        }

        // 逐位生成 32 个小数位。余数倍增可能需要第 65 位；单独保留这一个进位。
        internal static ulong Ratio(ulong a, ulong b)
        {
            if (b == 0) throw new DivideByZeroException();
            ulong whole = a / b;
            if (whole > uint.MaxValue) throw new OverflowException();
            ulong rem = a % b, q = whole;
            for (int i = 0; i < 32; i++)
            {
                bool carry = (rem >> 63) != 0;
                rem <<= 1;
                q <<= 1;
                if (carry || rem >= b) { rem = unchecked(rem - b); q |= 1; }
            }
            return q;
        }

        // 按根的二进制位从高到低试探。比较完整的 128 位平方，返回严格向下取整的根。
        internal ulong Root()
        {
            ulong result = 0;
            for (ulong bit = Hi == 0 ? 1UL << 31 : 1UL << 63; bit != 0; bit >>= 1)
            {
                ulong candidate = result | bit;
                Wide square = Product(candidate, candidate);
                if (square.Hi < Hi || (square.Hi == Hi && square.Lo <= Lo)) result = candidate;
            }
            return result;
        }
    }
}
