using UnityEngine;

namespace TXYDome.VolumeII
{
    // 一行是中心线的一个横断面；所有带状表面使用同一组行，不各自拟合曲线。
    internal sealed class RiverChannel
    {
        internal static readonly Vector2[] Initial = {
            new Vector2(0,22), new Vector2(13,27), new Vector2(26,25), new Vector2(40,14),
            new Vector2(54,16), new Vector2(68,27), new Vector2(80,23)
        };
        internal const int Steps = 16, Count = 6 * Steps + 1;
        internal const float Repeat = 4, Shore = 1.35f, MinWidth = 3, MaxWidth = 10;
        internal const float Depth = 46;
        internal struct Section
        {
            public Vector2 center, left;
            public float width, distance;
            public Vector2 At(float offset) => center + left * offset;
            public Vector2 Rim(int side) => At(side * (.5f * width + Shore));
        }

        internal readonly Vector2[] points = (Vector2[])Initial.Clone();
        internal readonly float[] widths = { 4, 5, 5.5f, 4.5f, 5, 5.5f, 6 };
        internal Section[] rows = new Section[Count];
        Section[] draft = new Section[Count];
        internal static float WaterY(float x) => .8f - .025f*x;
        internal static Vector3 World(Vector2 p, float height) => new Vector3(p.x, height, p.y);

        float Slope(int k)
        {
            if (k == 0 || k == points.Length-1) return 0;
            var d = points[k+1] - points[k-1];
            return d.y/d.x;
        }

        internal bool TrySample(out string reason)
        {
            for (int i = 0; i < points.Length; i++)
            {
                if (points[i].y < 7 || points[i].y > Depth-7 ||
                    (i > 0 && points[i].x-points[i-1].x < 7))
                { reason = "Keep stations 7 m apart in X and inside the valley."; return false; }
                if (widths[i] < MinWidth || widths[i] > MaxWidth)
                { reason = "Full width must stay between 3 and 10 m."; return false; }
            }
            for (int i = 0; i < Count; i++)
            {
                int k = Mathf.Min(i/Steps, points.Length-2);
                float t = (i-k*Steps)/(float)Steps, u = 1-t;
                Vector2 p = points[k], q = points[k+1];
                float dx = q.x-p.x, a = Slope(k)*dx, b = Slope(k+1)*dx;
                // x 单调；z 取分段 Hermite。相邻段共享 dz/dx，因此控制点处切向连续。
                float z = Mathf.Lerp(p.y,q.y,t*t*(3-2*t)) + t*u*(u*a-t*b);
                float dz = (6*t*u*(q.y-p.y) + u*(1-3*t)*a + t*(3*t-2)*b)/dx;
                ref var r = ref draft[i];
                r.center = new Vector2(p.x+t*dx,z);
                r.left = new Vector2(-dz,1).normalized;
                r.width = Mathf.Lerp(widths[k], widths[k+1], t*t*(3-2*t));
                r.distance = i == 0 ? 0 : draft[i-1].distance + Vector2.Distance(draft[i-1].center,r.center);
                var l = r.Rim(1); var h = r.Rim(-1);
                if (l.y >= Depth-.5f || h.y <= .5f)
                { reason = "The outer bank would leave the terrain."; return false; }
                if (i == 0) continue;
                var prev = draft[i-1];
                // 外岸保持 x 单调才能无缝接回矩形山地；四边形的四个转角均须同向。
                // 凸横条内再按宽度插值，水 / 岸的子条不能翻面。
                var pl = prev.Rim(1); var ph = prev.Rim(-1);
                if (l.x-pl.x <= .01f || h.x-ph.x <= .01f ||
                    !Clockwise(pl,l,h) || !Clockwise(l,h,ph) ||
                    !Clockwise(h,ph,pl) || !Clockwise(ph,pl,l))
                { reason = "Bank folds at this bend. Narrow it or soften the turn."; return false; }
            }
            // 两条外岸都是 x 的分段线性函数；差值最小值必在某条折线的节点处。
            // 用双指针检查同一 x 的净距，防止远处河段相交，而不只检查局部三角形。
            for (int side = -1; side <= 1; side += 2)
            {
                int j = 0;
                for (int i = 0; i < Count; i++)
                {
                    Vector2 p = draft[i].Rim(side);
                    while (j+1 < Count-1 && draft[j+1].Rim(-side).x < p.x) j++;
                    var a = draft[j].Rim(-side); var b = draft[j+1].Rim(-side);
                    float other = Mathf.Lerp(a.y,b.y,(p.x-a.x)/(b.x-a.x));
                    if (side*(p.y-other) <= .05f)
                    { reason = "Opposite banks intersect. Separate the bends."; return false; }
                }
            }
            (rows,draft) = (draft,rows);
            reason = null; return true;
        }

        static bool Clockwise(Vector2 a, Vector2 b, Vector2 c) =>
            (b.x-a.x)*(c.y-a.y) - (b.y-a.y)*(c.x-a.x) < -.001f;
    }
}
