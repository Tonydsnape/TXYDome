using System;
using System.Collections.Generic;
using UnityEngine;

namespace TXYDome.JumpGrid
{
    [Serializable]
    public struct Layout { public string title; public string[] rows; }

    public sealed class GridMap
    {
        readonly string[] rows;
        public int Width { get; }
        public int Height => rows.Length;
        public Vector2Int Start { get; }
        public Vector2Int Goal { get; }
        public GridMap(string[] source)
        {
            if (source == null || source.Length == 0 || string.IsNullOrEmpty(source[0])) throw new ArgumentException("Empty map");
            rows = (string[])source.Clone(); Width = rows[0].Length;
            int starts = 0, goals = 0;
            for (int y = 0; y < Height; y++)
            {
                if (rows[y] == null || rows[y].Length != Width) throw new ArgumentException($"Map row {y} has wrong width");
                for (int x = 0; x < Width; x++)
                    switch (rows[y][x])
                    {
                        case 'S': Start = new Vector2Int(x, y); starts++; break;
                        case 'G': Goal = new Vector2Int(x, y); goals++; break;
                        case '.': case '#': break;
                        default: throw new ArgumentException("Unknown map tile: " + rows[y][x]);
                    }
            }
            if (starts != 1 || goals != 1) throw new ArgumentException("Map requires one S and one G");
        }
        public bool Open(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height && rows[y][x] != '#';
        // 单侧贴角可过，两侧同时受阻不可挤穿。JPS 的强迫邻居公式只适用于这里约定的走法。
        public bool CanStep(int x, int y, int dx, int dy) =>
            Open(x + dx, y + dy) && (dx == 0 || dy == 0 || Open(x + dx, y) || Open(x, y + dy));
    }

    public sealed class SearchResult
    {
        public int Cost { get; internal set; } = -1;
        public int Probes { get; internal set; }
        public readonly List<Vector2Int> Expanded = new List<Vector2Int>();
        public readonly List<Vector2Int> Path = new List<Vector2Int>();
        public readonly List<Vector2Int> Waypoints = new List<Vector2Int>();
    }

    public static class GridSearch
    {
        struct Entry
        {
            public int id, g, f;
            public bool Before(Entry other) => f != other.f ? f < other.f : g != other.g ? g > other.g : id < other.id;
        }
        // 两种算法共用同一个最小堆和 tie-break，差别只在“生成哪些后继”。
        sealed class Frontier : List<Entry>
        {
            public void Push(Entry e)
            {
                int i = Count; Add(e);
                while (i > 0)
                {
                    int parent = (i - 1) / 2;
                    if (!e.Before(this[parent])) break;
                    this[i] = this[parent]; i = parent;
                }
                this[i] = e;
            }
            public Entry Pop()
            {
                Entry first = this[0], e = this[Count - 1];
                RemoveAt(Count - 1);
                if (Count == 0) return first;
                int i = 0;
                while (i * 2 + 1 < Count)
                {
                    int j = i * 2 + 1;
                    if (j + 1 < Count && this[j + 1].Before(this[j])) j++;
                    if (!this[j].Before(e)) break;
                    this[i] = this[j]; i = j;
                }
                this[i] = e; return first;
            }
        }
        static int Distance(int x, int y, int u, int v)
        {
            int a = Math.Abs(x - u), b = Math.Abs(y - v);
            return 10 * Math.Max(a, b) + 4 * Math.Min(a, b);
        }

        public static SearchResult Find(GridMap map, Vector2Int start, Vector2Int goal, bool jump)
        {
            if (!map.Open(start.x, start.y) || !map.Open(goal.x, goal.y)) throw new ArgumentException("Blocked or out-of-bounds endpoint");
            var result = new SearchResult();
            int w = map.Width, n = w * map.Height, begin = start.y * w + start.x, end = goal.y * w + goal.x;
            var best = new int[n]; var parent = new int[n];
            for (int i = 0; i < n; i++) best[i] = int.MaxValue;
            var queue = new Frontier();
            best[begin] = 0;
            queue.Push(new Entry { id = begin, f = Distance(start.x, start.y, goal.x, goal.y) });

            // 计数的是尝试前进到的候选格（含失败、重复和直线探针），不是去重后的格子；
            // 侧方障碍查询不另计。两边均用 Probe 检查真实步进，和出堆展开数分开显示。
            bool Probe(int x, int y, int dx, int dy) { result.Probes++; return map.CanStep(x, y, dx, dy); }
            bool Forced(int x, int y, int dx, int dy)
            {
                if (dx != 0 && dy != 0)
                    return (!map.Open(x - dx, y) && map.CanStep(x, y, -dx, dy))
                        || (!map.Open(x, y - dy) && map.CanStep(x, y, dx, -dy));
                if (dx != 0)
                    return (!map.Open(x, y - 1) && map.CanStep(x, y, dx, -1))
                        || (!map.Open(x, y + 1) && map.CanStep(x, y, dx, 1));
                return (!map.Open(x - 1, y) && map.CanStep(x, y, -1, dy))
                    || (!map.Open(x + 1, y) && map.CanStep(x, y, 1, dy));
            }
            int Ray(int x, int y, int dx, int dy)
            {
                while (Probe(x, y, dx, dy))
                {
                    x += dx; y += dy;
                    int id = y * w + x;
                    if (id == end || Forced(x, y, dx, dy)) return id;
                    // 斜向上的当前格若能沿某一轴到达跳点，它自身就是可转向的跳点。
                    // 轴向探针不会再派生射线，长直廊不递归占栈。
                    if (dx != 0 && dy != 0 && (Ray(x, y, dx, 0) >= 0 || Ray(x, y, 0, dy) >= 0)) return id;
                }
                return -1;
            }
            bool Keep(int x, int y, int ax, int ay, int dx, int dy)
            {
                // 入射方向决定自然邻居：直线继续向前；斜线还可沿两个分量前进。
                // 被障碍打破对称性时，保留原本会被剪掉的前侧对角。
                if (dx == ax && dy == ay) return true;
                if (ax == 0) return dy == ay && dx != 0 && !map.Open(x + dx, y);
                if (ay == 0) return dx == ax && dy != 0 && !map.Open(x, y + dy);
                return (dx == ax && dy == 0) || (dx == 0 && dy == ay)
                    || (dx == -ax && dy == ay && !map.Open(x - ax, y))
                    || (dx == ax && dy == -ay && !map.Open(x, y - ay));
            }
            while (queue.Count != 0)
            {
                Entry cur = queue.Pop();
                if (cur.g != best[cur.id]) continue;
                int x = cur.id % w, y = cur.id / w;
                result.Expanded.Add(new Vector2Int(x, y));
                if (cur.id == end)
                {
                    result.Cost = cur.g;
                    for (int id = end; ; id = parent[id])
                    {
                        result.Waypoints.Add(new Vector2Int(id % w, id / w));
                        if (id == begin) break;
                    }
                    result.Waypoints.Reverse(); result.Path.Add(start);
                    Vector2Int p = start;
                    for (int i = 1; i < result.Waypoints.Count; i++)
                    {
                        Vector2Int q = result.Waypoints[i];
                        var dir = new Vector2Int(Math.Sign(q.x - p.x), Math.Sign(q.y - p.y));
                        while (p != q) { p += dir; result.Path.Add(p); }
                    }
                    break;
                }
                int prior = parent[cur.id], ax = Math.Sign(x - prior % w), ay = Math.Sign(y - prior / w);
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    if (jump && cur.id != begin && !Keep(x, y, ax, ay, dx, dy)) continue;
                    int next = jump ? Ray(x, y, dx, dy) : Probe(x, y, dx, dy) ? (y + dy) * w + x + dx : -1;
                    if (next < 0) continue;
                    int u = next % w, v = next / w, g = cur.g + Distance(x, y, u, v);
                    if (g >= best[next]) continue;
                    parent[next] = cur.id; best[next] = g;
                    queue.Push(new Entry { id = next, g = g, f = g + Distance(u, v, goal.x, goal.y) });
                }
            }
            return result;
        }
    }
}
