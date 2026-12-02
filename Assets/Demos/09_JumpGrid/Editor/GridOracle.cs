using System;
using System.IO;
using UnityEngine;

namespace TXYDome.JumpGrid.Editor
{
    public static class GridOracle
    {
        // 独立裁判只共享地图占用值，不调用 Find、CanStep、启发函数或 JPS 的方向规则。
        static int Edge(GridMap m, Vector2Int a, Vector2Int b)
        {
            int dx = Math.Abs(a.x - b.x), dy = Math.Abs(a.y - b.y);
            if (dx > 1 || dy > 1 || dx + dy == 0 || !m.Open(b.x, b.y)) return -1;
            if (dx + dy == 1) return 10;
            return m.Open(a.x, b.y) || m.Open(b.x, a.y) ? 14 : -1;
        }
        static int[] Dijkstra(GridMap m, Vector2Int start)
        {
            int n = m.Width * m.Height;
            var dist = new int[n]; var done = new bool[n];
            for (int i = 0; i < n; i++) dist[i] = int.MaxValue;
            dist[start.y * m.Width + start.x] = 0;
            while (true)
            {
                int k = -1;
                for (int i = 0; i < n; i++)
                    if (!done[i] && dist[i] != int.MaxValue && (k < 0 || dist[i] < dist[k])) k = i;
                if (k < 0) return dist;
                done[k] = true;
                var p = new Vector2Int(k % m.Width, k / m.Width);
                for (int y = p.y - 1; y <= p.y + 1; y++)
                for (int x = p.x - 1; x <= p.x + 1; x++)
                {
                    int e = Edge(m, p, new Vector2Int(x, y));
                    if (e >= 0) { int j = y * m.Width + x; dist[j] = Math.Min(dist[j], dist[k] + e); }
                }
            }
        }
        static SearchResult Check(GridMap m, Vector2Int start, Vector2Int goal, int[] dist, bool jps)
        {
            int expected = dist[goal.y * m.Width + goal.x];
            if (expected == int.MaxValue) expected = -1;
            var r = GridSearch.Find(m, start, goal, jps);
            void Expect(bool ok)
            {
                if (!ok) throw new InvalidDataException($"Grid {m.Width}x{m.Height}, {start}->{goal}, JPS={jps}: expected {expected}, reported {r.Cost}");
            }
            Expect(r.Cost == expected);
            if (expected < 0) Expect(r.Path.Count == 0 && r.Waypoints.Count == 0);
            else
            {
                Expect(r.Path.Count > 0 && r.Path[0] == start && r.Path[r.Path.Count - 1] == goal);
                int cost = 0;
                for (int i = 1; i < r.Path.Count; i++)
                {
                    int e = Edge(m, r.Path[i - 1], r.Path[i]); Expect(e > 0); cost += e;
                }
                Expect(cost == expected);
            }
            return r;
        }
        static void Pair(GridMap m, Vector2Int start, Vector2Int goal, int[] dist)
        {
            Check(m, start, goal, dist, false); Check(m, start, goal, dist, true);
        }
        public static void Verify(JumpGridLab lab)
        {
            for (int i = 0; i < lab.MapCount; i++)
            {
                GridMap m = lab.CreateMap(i);
                var dist = Dijkstra(m, m.Start);
                var a = Check(m, m.Start, m.Goal, dist, false); var j = Check(m, m.Start, m.Goal, dist, true);
                Debug.Log($"[JUMP GRID] map {i + 1}: cost={j.Cost} A*/JPS expanded={a.Expanded.Count}/{j.Expanded.Count} scanned={a.Probes}/{j.Probes}");
                if (i == 1 && (j.Waypoints.Count >= j.Path.Count || j.Expanded.Count >= a.Expanded.Count))
                    throw new InvalidDataException("Open field did not jump over intermediate cells");
            }
            int pairs = 0;
            // 穷举 3x3 的障碍与所有有序空地端点（含起终点相同），覆盖四角、
            // 单侧/双侧被挡和边界外视为墙。至少两格可走才能放地图标记 S/G。
            for (int mask = 0; mask < 512; mask++)
            {
                int free = 0; var rows = new string[3];
                for (int y = 0; y < 3; y++)
                {
                    var row = new char[3];
                    for (int x = 0; x < 3; x++)
                        row[x] = (mask & (1 << (y * 3 + x))) != 0 ? '#' : ++free == 1 ? 'S' : free == 2 ? 'G' : '.';
                    rows[y] = new string(row);
                }
                if (free < 2) continue;
                var m = new GridMap(rows);
                for (int i = 0; i < 9; i++)
                {
                    var s = new Vector2Int(i % 3, i / 3); if (!m.Open(s.x, s.y)) continue;
                    var dist = Dijkstra(m, s);
                    for (int k = 0; k < 9; k++)
                    {
                        var g = new Vector2Int(k % 3, k / 3); if (!m.Open(g.x, g.y)) continue;
                        Pair(m, s, g, dist); pairs++;
                    }
                }
            }
            var rng = new System.Random(2019);
            for (int trial = 0; trial < 240; trial++)
            {
                var rows = new string[9];
                for (int y = 0; y < 9; y++)
                {
                    var row = new char[13];
                    for (int x = 0; x < 13; x++) row[x] = rng.Next(100) < 30 ? '#' : '.';
                    if (y == 0) row[0] = 'S';
                    if (y == 8) row[12] = 'G';
                    rows[y] = new string(row);
                }
                var m = new GridMap(rows); Pair(m, m.Start, m.Goal, Dijkstra(m, m.Start));
            }
            Debug.Log($"[JUMP GRID] PASS | {lab.MapCount} scene maps + {pairs} exhaustive endpoint pairs + 240 seeded maps");
        }
    }
}
