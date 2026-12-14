using System;
using System.Collections.Generic;
using System.Diagnostics;
using TXYDome.SurveyWorkload;

namespace TXYDome.SymbolTiming
{
    public sealed class MethodMeter
    {
        public readonly string Name;
        public readonly Func<SurveyPing, uint> Plain;
        readonly Func<SurveyPing, MethodMeter, uint> measured;
        public long Ticks { get; private set; }
        public int Calls { get; private set; }
        public double Milliseconds => Ticks * 1000.0 / Stopwatch.Frequency;
        internal MethodMeter(string name, Func<SurveyPing, uint> plain, Func<SurveyPing, MethodMeter, uint> measured)
        { Name = name; Plain = plain; this.measured = measured; }
        public uint Invoke(SurveyPing ping) => measured(ping, this);
        internal void Add(long ticks) { Ticks += ticks; Calls++; }
        internal void Reset() { Ticks = 0; Calls = 0; }
    }

    public static partial class SurveyBindings
    {
        // 生成文件实现此分部方法；即使首次导入时还没有生成物，也能先编译编辑器生成器。
        static partial void AddSymbols(List<MethodMeter> rows);
        public static MethodMeter[] Create()
        {
            var rows = new List<MethodMeter>();
            AddSymbols(rows);
            if (rows.Count == 0) throw new InvalidOperationException("No survey bindings. Run Demo Lab > 15 Symbol timing > Regenerate wrappers.");
            return rows.ToArray();
        }
    }

    public sealed class SurveyBatch
    {
        public const int Pings = 64;
        public const int Detailed = 4096, Short = 16;
        readonly MethodMeter[] methods = SurveyBindings.Create();
        public MethodMeter[] Ranking { get; }
        public bool Terrain { get; private set; }
        public uint Digest { get; private set; }
        public uint PlainDigest { get; private set; }
        public SurveyBatch() => Ranking = (MethodMeter[])methods.Clone();

        static SurveyPing Ping(int i, bool terrain) => new SurveyPing(unchecked(901u + (uint)i * 2654435761u),
            terrain ? Detailed : Short, terrain ? Short : Detailed);
        static uint Fold(uint digest, uint value) => unchecked((digest ^ value) * 16777619u);

        public void Run(bool terrain)
        {
            Terrain = terrain;
            foreach (var m in methods)
            {
                m.Invoke(Ping(0, terrain)); // 先经过同一包装器预热，再清零；预热不算正式调用。
                m.Reset();
            }
            uint measured = 2166136261u, plain = measured;
            for (int i = 0; i < Pings; i++)
            {
                var ping = Ping(i, terrain);
                foreach (var m in methods) measured = Fold(measured, m.Invoke(ping));
            }
            // 独立重放，不把核对、排序、GUI 或两次调用之间的调度算进方法耗时。
            for (int i = 0; i < Pings; i++)
            {
                var ping = Ping(i, terrain);
                foreach (var m in methods) plain = Fold(plain, m.Plain(ping));
            }
            Digest = measured; PlainDigest = plain;
            if (measured != plain) throw new InvalidOperationException("Instrumented survey changed its output.");
            Array.Sort(Ranking, (a, b) => {
                int time = b.Ticks.CompareTo(a.Ticks);
                return time != 0 ? time : string.CompareOrdinal(a.Name, b.Name);
            });
        }
    }
}
