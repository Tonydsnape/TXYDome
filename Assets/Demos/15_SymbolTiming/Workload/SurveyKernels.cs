namespace TXYDome.SurveyWorkload
{
    public readonly struct SurveyPing
    {
        public readonly uint Seed;
        public readonly int RidgeCells, BeaconBits;
        public SurveyPing(uint seed, int cells, int bits) { Seed = seed; RidgeCells = cells; BeaconBits = bits; }
    }

    // 此类型是编译时写死的生成边界。每个公共静态方法只做实际计算，无日志、计时或 Unity 依赖。
    public static class SurveyKernels
    {
        // 沿一列地形采样，累计上坡高度；切换测绘任务只改变采样距离，不改变算法。
        public static uint ScanRidges(SurveyPing ping)
        {
            uint x = ping.Seed, previous = x >> 24, ascent = 0;
            for (int i = 0; i < ping.RidgeCells; i++)
            {
                x = unchecked(x * 1664525u + 1013904223u);
                uint height = x >> 24;
                if (height > previous) ascent += height - previous;
                previous = height;
            }
            return ascent;
        }

        // 同一批种子也代表信标的移位寄存器状态。累计两次翻转之间的连续亮码长度。
        public static uint DecodeBeacons(SurveyPing ping)
        {
            uint x = ping.Seed, run = 0, score = 0;
            for (int i = 0; i < ping.BeaconBits; i++)
            {
                x ^= x << 13; x ^= x >> 17; x ^= x << 5;
                run = (x & 1u) != 0 ? run + 1 : 0;
                score += run;
            }
            return score;
        }
    }
}
