using UnityEngine;

namespace TXYDome.VolumeII.Racing
{
    internal struct Driver
    {
        // 前视转向距离 (m)、规划用横向加速度 (m/s²)、规划时可用的制动比例。
        public float look, corner, brake;
        public Driver(float look, float corner, float brake)
        { this.look = look; this.corner = corner; this.brake = brake; }
        public static Driver Manual => new Driver(7.5f, 7.8f, .72f);
        public override string ToString() => $"{look:F3} m / {corner:F3} m/s² / {brake:F3}";
    }

    internal sealed class Circuit
    {
        public const float HalfWidth = 3.2f;
        public readonly Vector2[] center, tangent, left;
        public readonly float[] curvature;
        public readonly float spacing;
        public int Count => center.Length;
        public static float Cross(Vector2 a, Vector2 b) => a.x*b.y - a.y*b.x;
        public int Wrap(int i) => i % Count;

        public static Circuit Training() => new Circuit(new[] {
            new Vector2(-14,-26), new Vector2(32,-26), new Vector2(52,-21),
            new Vector2(56,-8), new Vector2(44,3), new Vector2(22,8),
            new Vector2(11,24), new Vector2(-7,25), new Vector2(-20,11),
            new Vector2(-46,15), new Vector2(-57,4), new Vector2(-54,-16),
            new Vector2(-40,-25)
        });
        public static Circuit Holdout() => new Circuit(new[] {
            new Vector2(-16,-23), new Vector2(27,-24), new Vector2(49,-16),
            new Vector2(56,1), new Vector2(46,17), new Vector2(20,23),
            new Vector2(7,15), new Vector2(-1,1), new Vector2(-15,3),
            new Vector2(-27,20), new Vector2(-49,22), new Vector2(-56,9),
            new Vector2(-42,-1), new Vector2(-47,-17)
        });

        Circuit(Vector2[] p)
        {
            // 先密采周期 Catmull-Rom，再按弧长重采样；过门、预瞄和画路都读同一张表。
            const int detail = 32;
            int n = p.Length;
            var dense = new Vector2[n*detail+1];
            var metres = new float[dense.Length];
            for (int i=0; i<dense.Length; i++)
            {
                int k = i/detail % n;
                float t = (i%detail)/(float)detail;
                Vector2 a=p[(k+n-1)%n], b=p[k], c=p[(k+1)%n], d=p[(k+2)%n];
                dense[i]=.5f*(2*b+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t);
                if (i>0) metres[i]=metres[i-1]+Vector2.Distance(dense[i-1],dense[i]);
            }
            float length = metres[metres.Length-1];
            int count = Mathf.RoundToInt(length/2.5f);
            spacing=length/count;
            center=new Vector2[count]; tangent=new Vector2[count]; left=new Vector2[count];
            curvature=new float[count];
            int j=1;
            for (int i=0; i<count; i++)
            {
                float s=i*spacing;
                while (metres[j]<s) j++;
                center[i]=Vector2.Lerp(dense[j-1],dense[j],Mathf.InverseLerp(metres[j-1],metres[j],s));
            }
            for (int i=0; i<count; i++)
            {
                Vector2 prev=center[(i+count-1)%count], next=center[Wrap(i+1)];
                tangent[i]=(next-prev).normalized;
                left[i]=new Vector2(-tangent[i].y,tangent[i].x);
                curvature[i]=Mathf.Abs(2*Cross(center[i]-prev,next-center[i])/
                    ((center[i]-prev).magnitude*(next-center[i]).magnitude*(next-prev).magnitude));
            }
        }

        public Vector2 Ahead(int gate, float metres)
        {
            float f=metres/spacing;
            int i=(int)f;
            return Vector2.Lerp(center[Wrap(gate+i)],center[Wrap(gate+i+1)],f-i);
        }

        internal enum Passage { Inside, Crossed, Outside }
        bool InStrip(int a, int b, Vector2 pos)
        {
            Vector2 la=center[a]+left[a]*HalfWidth, lb=center[b]+left[b]*HalfWidth;
            Vector2 ra=center[a]-left[a]*HalfWidth, rb=center[b]-left[b]*HalfWidth;
            return Cross(lb-la,pos-la)<=.0001f && Cross(rb-ra,pos-ra)>=-.0001f;
        }
        public Passage Inspect(int gate, Vector2 from, Vector2 to)
        {
            int a=Wrap(gate), b=Wrap(gate+1);
            if (Vector2.Dot(to-center[a],tangent[a]) < -.001f) return Passage.Outside;
            float end=Vector2.Dot(to-center[b],tangent[b]);
            if (end<0) return InStrip(a,b,to) ? Passage.Inside : Passage.Outside;
            // 只接受穿过紧邻有限宽门的正向运动；过门后的余步也必须在下一个四边形内。
            float start=Vector2.Dot(from-center[b],tangent[b]);
            if (start>=0 || end<=start) return Passage.Outside;
            Vector2 hit=Vector2.Lerp(from,to,-start/(end-start));
            int c=Wrap(gate+2);
            return Mathf.Abs(Vector2.Dot(hit-center[b],left[b]))<=HalfWidth &&
                Vector2.Dot(to-center[c],tangent[c])<0 && InStrip(b,c,to)
                ? Passage.Crossed : Passage.Outside;
        }
    }

    internal struct LapResult
    {
        public bool finished;
        public int ticks, outs, gates;
        public float Seconds => ticks*Lap.Dt;
        public float Score => Seconds+outs*Lap.Penalty;
        // 完赛是硬条件，不可用少跑的秒数抵销；未完赛只按有效门数、再按罚后时间排序。
        public int Compare(LapResult other)
        {
            if (finished!=other.finished) return finished ? -1 : 1;
            if (!finished && gates!=other.gates) return other.gates.CompareTo(gates);
            return Score.CompareTo(other.Score);
        }
        public bool Same(LapResult o) => finished==o.finished && ticks==o.ticks && outs==o.outs && gates==o.gates;
        public override string ToString() => $"{(finished?"FIN":"DNF")} {Seconds:F2}s + {outs} out = {Score:F2}s ({gates} gates)";
    }

    internal sealed class Lap
    {
        public const float Dt=.04f, Penalty=2.5f, MaxSpeed=28f;
        const float Accel=6.5f, Brake=11f, Lateral=11.5f;
        const int TimeLimit=1500;
        public readonly Circuit track;
        readonly Driver driver;
        public Vector2 Position { get; private set; }
        public Vector2 Forward { get; private set; }
        public float Speed { get; private set; }
        public bool Braking { get; private set; }
        public LapResult result;
        public bool Done => result.finished || result.ticks>=TimeLimit;
        public Lap(Circuit track, Driver driver)
        {
            this.track=track;
            this.driver=driver;
            Recover(0);
        }
        void Recover(int index)
        {
            Position=track.center[index]; Forward=track.tangent[index]; Speed=0; Braking=false;
        }
        public void Step()
        {
            if (Done) return;
            int gate=result.gates, index=track.Wrap(gate);
            float offset=Mathf.Clamp(Vector2.Dot(Position-track.center[index],track.tangent[index]),0,track.spacing);
            Vector2 aim=track.Ahead(gate,offset+driver.look)-Position;
            float turn=2*Circuit.Cross(Forward,aim)/Mathf.Max(.01f,aim.sqrMagnitude);
            // 各前方路段给出弯速上限，再用剩余刹车距离反推当前速度上限；取其中最严的。
            float limit2=MaxSpeed*MaxSpeed;
            for (int j=0; j<=18; j++)
            {
                float k=track.curvature[track.Wrap(gate+j)];
                float d=Mathf.Max(0,j*track.spacing-offset);
                float bound=driver.corner/Mathf.Max(.001f,k)+2*Brake*driver.brake*d;
                limit2=Mathf.Min(limit2,bound);
            }
            float target=Mathf.Sqrt(limit2);
            Braking=Speed>target+.15f;
            Speed=Mathf.MoveTowards(Speed,target,(Speed>target ? Brake : Accel)*Dt);
            float maxTurn=Mathf.Min(.21f,Lateral/Mathf.Max(1f,Speed*Speed));
            float angle=Mathf.Clamp(turn,-maxTurn,maxTurn)*Speed*Dt;
            float cs=Mathf.Cos(angle), sn=Mathf.Sin(angle);
            Forward=new Vector2(Forward.x*cs-Forward.y*sn,Forward.x*sn+Forward.y*cs).normalized;
            Vector2 next=Position+Forward*(Speed*Dt);
            var passage=track.Inspect(gate,Position,next);
            result.ticks++;
            if (passage==Circuit.Passage.Outside)
            {
                // 回到最后一个合法门并从静止重新起步；不能用越界复位抄近道。
                result.outs++; Recover(index); return;
            }
            Position=next;
            if (passage==Circuit.Passage.Crossed)
                result.finished=++result.gates==track.Count;
        }
        public static LapResult Evaluate(Circuit track, Driver driver)
        {
            var lap=new Lap(track,driver);
            while (!lap.Done) lap.Step();
            return lap.result;
        }
    }
}
