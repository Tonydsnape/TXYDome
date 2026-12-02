using System;

namespace TXYDome.Realm
{
    // 简化的 MMORPG 集市：商贩每个 tick 都会去附近一处集市领取一份补给。
    // 此文件与线程池都是纯 C#，不知道场景、GameObject 或 Unity 随机数的存在。
    public sealed class MarketWorld
    {
        public const int Markets = 12, Candidates = 3, Samples = 12;
        readonly int seed;
        readonly int[] location, goods, stock = new int[Markets];
        readonly int[] intent;
        readonly Action<int, int> plan;
        public int Population => location.Length;
        public int Tick { get; private set; }
        public int Grants { get; private set; }
        public int Supply(int zone) => stock[zone];
        public int Zone(int id) => location[id];
        public int Goods(int id) => goods[id];

        public MarketWorld(int population, int seed)
        {
            if (population < 1 || population > 8192) throw new ArgumentOutOfRangeException(nameof(population));
            this.seed = seed;
            location = new int[population]; goods = new int[population]; intent = new int[population];
            for (int i = 0; i < population; i++) location[i] = (int)(Mix((uint)(i + seed)) % Markets);
            for (int z = 0; z < Markets; z++) stock[z] = Restock(z);
            plan = PlanRange;
        }
        static uint Mix(uint v)
        {
            unchecked { v ^= v >> 16; v *= 0x7feb352du; v ^= v >> 15; v *= 0x846ca68bu; return v ^ (v >> 16); }
        }
        int Restock(int z) => 1 + (int)(Mix(unchecked((uint)(seed + Tick * 701 + z * 167))) % (uint)(1 + Population / (Markets * 2)));
        void PlanRange(int begin, int end)
        {
            for (int id = begin; id < end; id++)
            {
                int best = int.MinValue;
                for (int offset = -1; offset <= 1; offset++)
                {
                    int zone = (location[id] + offset + Markets) % Markets;
                    // 为这个候选市场抽样估计拥挤程度。样本只依赖种子、tick、NPC 和候选项，
                    // 与线程编号和执行先后无关；不是多个线程争用一个可变 Random。
                    uint roll = Mix(unchecked((uint)(seed + Tick * 997 + id * 109 + zone)));
                    int crowd = 0;
                    for (int j = 0; j < Samples; j++)
                    {
                        roll = unchecked(roll * 1664525u + 1013904223u);
                        if (location[roll % (uint)Population] == zone) crowd++;
                    }
                    int score = stock[zone] * 4 - crowd * 3 - Math.Abs(offset);
                    if (score > best) { best = score; intent[id] = zone; }
                }
            }
        }
        public void Step(TickWorkers pool = null)
        {
            // 阶段 1：当前 location/goods/stock 原地只读（逻辑冻结，无须复制世界）。
            // 阶段 2：每个分区只写专属 intent[id]；所有分区完成之后才能动真实世界。
            if (pool == null) plan(0, Population); else pool.Run(Population, plan);
            // 阶段 3：多个 NPC 可能看中最后一份补给。永远按 ID 结算，不按线程到达次序结算。
            Grants = 0;
            for (int i = 0; i < Population; i++)
            {
                int z = location[i] = intent[i];
                if (stock[z] == 0) continue;
                stock[z]--; goods[i]++; Grants++;
            }
            Tick++;
            for (int z = 0; z < Markets; z++) stock[z] += Restock(z);
        }
        public bool SameState(MarketWorld b)
        {
            if (Population != b.Population || seed != b.seed || Tick != b.Tick || Grants != b.Grants) return false;
            for (int i = 0; i < Population; i++) if (location[i] != b.location[i] || goods[i] != b.goods[i]) return false;
            for (int z = 0; z < Markets; z++) if (stock[z] != b.stock[z]) return false;
            return true;
        }
        public uint Fingerprint()
        {
            uint hash = 2166136261u;
            void Fold(int x) { hash = unchecked((hash ^ (uint)x) * 16777619u); }
            Fold(seed); Fold(Tick); Fold(Grants);
            for (int i = 0; i < Population; i++) { Fold(location[i]); Fold(goods[i]); }
            foreach (int v in stock) Fold(v);
            return hash;
        }
    }
}
