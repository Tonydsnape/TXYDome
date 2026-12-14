using System;
using UnityEngine;

namespace TXYDome.VolumeII.Racing
{
    internal sealed class RacingSearch
    {
        public const int Seed=2303, Generations=8, Population=24, Elite=6;
        readonly System.Random rng;
        readonly Circuit training;
        readonly Entry[] entries=new Entry[Population];
        Driver mean=Driver.Manual, spread=new Driver(2.4f,3.2f,.25f);
        int cursor;
        public int Generation { get; private set; }
        public int Trials => Generation*Population+cursor;
        public Driver Winner { get; private set; }
        public LapResult Best { get; private set; }
        public readonly LapResult baseline;
        public readonly LapResult[] history=new LapResult[Generations];
        public bool Done => Generation==Generations;
        struct Entry : IComparable<Entry>
        {
            public Driver driver;
            public LapResult result;
            public int ordinal;
            public int CompareTo(Entry o)
            {
                int c=result.Compare(o.result);
                return c!=0 ? c : ordinal.CompareTo(o.ordinal);
            }
        }
        // 搜索器只接收训练赛道；保留赛道既不能参与精英统计，也不能用于挑选赢家。
        public RacingSearch(Circuit training)
        {
            this.training=training; rng=new System.Random(Seed);
            Winner=Driver.Manual; Best=baseline=Lap.Evaluate(training,Winner);
        }
        float Draw(float m,float sd,float lo,float hi)
        {
            double z=Math.Sqrt(-2*Math.Log(1-rng.NextDouble()))*Math.Cos(2*Math.PI*rng.NextDouble());
            return Mathf.Clamp(m+sd*(float)z,lo,hi);
        }
        public void Trial()
        {
            if (Done) return;
            var driver=new Driver(Draw(mean.look,spread.look,3,13),Draw(mean.corner,spread.corner,4,16),
                Draw(mean.brake,spread.brake,.40f,1.35f));
            LapResult r=Lap.Evaluate(training,driver);
            entries[cursor]=new Entry { driver=driver,result=r,ordinal=cursor };
            if (r.Compare(Best)<0) { Winner=driver; Best=r; }
            if (++cursor<Population) return;
            Array.Sort(entries);
            // 截断选择后，用本代精英的均值和标准差更新三个独立高斯，保留探索下限。
            Vector3 sum=Vector3.zero, sums2=Vector3.zero;
            for (int i=0; i<Elite; i++)
            {
                var p=entries[i].driver; var v=new Vector3(p.look,p.corner,p.brake);
                sum+=v; sums2+=Vector3.Scale(v,v);
            }
            Vector3 m=sum/Elite, variance=sums2/Elite-Vector3.Scale(m,m);
            mean=new Driver(m.x,m.y,m.z);
            spread=new Driver(Mathf.Max(.35f,Mathf.Sqrt(Mathf.Max(0,variance.x))),
                Mathf.Max(.42f,Mathf.Sqrt(Mathf.Max(0,variance.y))),
                Mathf.Max(.045f,Mathf.Sqrt(Mathf.Max(0,variance.z))));
            history[Generation++]=Best;
            cursor=0;
            Debug.Log($"[II03 CEM] gen={Generation} bestSample={entries[0].result} medianSample={entries[Population/2].result} eliteMean={mean} incumbent={Best}");
        }
    }
}
