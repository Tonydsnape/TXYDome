namespace TXYDome.VolumeII
{
    // 控制器故意不知道当前路点、扫描事件或地块数。现场和离线检查走同一个入口。
    internal sealed class FrameBudget
    {
        public const int MaxLevel = 4;
        public const float TargetMs = 1000f / 60, HighMs = TargetMs + 1.5f, LowMs = TargetMs - 1.5f;
        public int Level { get; private set; }
        public int Radius => 3 + Level * 3;
        public float FilteredMs { get; private set; }
        int highFrames, lowFrames;

        public void Reset()
        {
            Level = MaxLevel;
            FilteredMs = TargetMs;
            highFrames = lowFrames = 0;
        }

        public void Observe(float intervalMs, bool adaptive)
        {
            FilteredMs += .1f * (intervalMs - FilteredMs);
            if (!adaptive) return; // 基线仍显示同样的滤波读数，但保持最高固定预算。
            highFrames = FilteredMs > HighMs ? highFrames + 1 : 0;
            lowFrames = FilteredMs < LowMs ? lowFrames + 1 : 0;
            // 超过上水位持续 8 帧才降一档；连续 30 帧有余量才试探恢复一档。
            if (highFrames >= 8)
            {
                if (Level > 0) Level--;
                highFrames = 0;
            }
            if (lowFrames >= 30)
            {
                if (Level < MaxLevel) Level++;
                lowFrames = 0;
            }
        }
    }
}
