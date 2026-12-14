using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace TXYDome.VolumeIII.LightmapSeams
{
    static class SeamTopology
    {
        internal const int Band = 7;
        [StructLayout(LayoutKind.Sequential)]
        internal struct Pair
        {
            public Vector2Int a, b, stepA, stepB;
        }

        static Vector2Int Inward(Vector2Int p, Vector2Int q, Vector2Int third)
        {
            var d = q - p;
            if ((d.x == 0) == (d.y == 0)) throw new InvalidOperationException("Expected an axis-aligned chart border.");
            return d.x == 0 ? new Vector2Int(Math.Sign(third.x-p.x), 0) : new Vector2Int(0, Math.Sign(third.y-p.y));
        }

        internal static Pair[] FromMesh(Mesh mesh, int size)
        {
            var pos = mesh.vertices; var uv = mesh.uv2; var tri = mesh.triangles;
            var edges = new Dictionary<(Vector3, Vector3), (int a, int b, int third)>();
            var pairs = new List<Pair>();
            Vector2Int Texel(int i) => Vector2Int.RoundToInt(uv[i]*size - Vector2.one*.5f);
            for (int t = 0; t < tri.Length; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = tri[t+e], b = tri[t+(e+1)%3], k = tri[t+(e+2)%3];
                    // 跨 UV 岛的顶点索引不同；按反向的几何端点找邻面，而非在贴图中找相邻像素。
                    if (!edges.TryGetValue((pos[b], pos[a]), out var other))
                    {
                        edges.Add((pos[a], pos[b]), (a,b,k));
                        continue;
                    }
                    edges.Remove((pos[b], pos[a]));
                    var p = Texel(a); var q = Texel(b);
                    var r = Texel(other.b); var s = Texel(other.a);
                    if (p == r && q == s) continue; // 岛内三角形的对角线不需要修。
                    var dp = Inward(p,q,Texel(k)); var dr = Inward(r,s,Texel(other.third));
                    int n = (q-p).sqrMagnitude;
                    if (n != (s-r).sqrMagnitude) throw new InvalidOperationException("Unequal seam densities.");
                    int steps = Mathf.RoundToInt(Mathf.Sqrt(n));
                    // 两边按同一个物理方向遍历，旋转过的岛也能配到同一点。
                    for (int i = 0; i <= steps; i++)
                        pairs.Add(new Pair { a = p+(q-p)*i/steps, b = r+(s-r)*i/steps, stepA = dp, stepB = dr });
                }
            if (pairs.Count == 0) throw new InvalidOperationException("No split UV2 edge found.");
            return pairs.ToArray();
        }
    }
}
