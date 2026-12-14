using System;
using UnityEngine;

namespace TXYDome.VolumeIII.GridSight
{
    internal enum Fog { Unknown, Memory, Live }

    internal sealed class SightGrid
    {
        internal readonly int Width, Height, Radius;
        internal readonly Vector2Int Target;
        readonly bool[] walls;
        readonly Vector2Int[] starts = new Vector2Int[2], scouts = new Vector2Int[2];
        readonly int words;
        readonly ulong[] baked, current, explored;

        internal SightGrid(string map, int radius)
        {
            string[] rows = map.TrimEnd('\r', '\n').Replace("\r", "").Split('\n');
            Width = rows[0].Length;
            Height = rows.Length;
            Radius = radius;
            if (Width == 0 || Radius < 1) throw new ArgumentException("Expected a map and positive sight radius.");
            walls = new bool[Width * Height];
            int actors = 0;
            for (int row = 0; row < Height; row++)
            {
                if (rows[row].Length != Width) throw new ArgumentException("Unequal map row widths.");
                for (int x = 0; x < Width; x++)
                {
                    // 地图文件从上往下读；棋盘左下角是 (0,0)，向北为 y 正方向。
                    var p = new Vector2Int(x, Height - row - 1);
                    char c = rows[row][x];
                    if (c == '#') walls[Id(p)] = true;
                    else if (c != '.')
                    {
                        int actor = "ABT".IndexOf(c);
                        if (actor < 0 || (actors & (1 << actor)) != 0) throw new ArgumentException("Invalid or duplicate map marker: " + c);
                        actors |= 1 << actor;
                        if (actor == 2) Target = p;
                        else starts[actor] = p;
                    }
                }
            }
            if (actors != 7) throw new ArgumentException("Map requires A, B and T.");
            words = (walls.Length + 63) / 64;
            baked = new ulong[walls.Length * words];
            current = new ulong[words];
            explored = new ulong[words];
            // 每个可站立格占一行 bitset；静态遮挡只在入场时计算，不随侦察员移动重投射。
            for (int i = 0; i < walls.Length; i++)
            {
                if (walls[i]) continue;
                var from = new Vector2Int(i % Width, i / Width);
                for (int y = Math.Max(0, from.y - Radius); y <= Math.Min(Height - 1, from.y + Radius); y++)
                for (int x = Math.Max(0, from.x - Radius); x <= Math.Min(Width - 1, from.x + Radius); x++)
                {
                    var to = new Vector2Int(x, y);
                    if ((to - from).sqrMagnitude <= Radius * Radius && HasLine(from, to))
                        baked[i * words + (Id(to) >> 6)] |= Bit(Id(to));
                }
            }
            Reset();
        }

        int Id(Vector2Int p) => p.y * Width + p.x;
        static ulong Bit(int i) => 1UL << (i & 63);
        bool Inside(Vector2Int p) => p.x >= 0 && p.y >= 0 && p.x < Width && p.y < Height;
        internal bool Blocked(Vector2Int p) => !Inside(p) || walls[Id(p)];
        internal Vector2Int Scout(int i) => scouts[i];

        bool HasLine(Vector2Int p, Vector2Int end)
        {
            int dx = Math.Abs(end.x - p.x), dy = Math.Abs(end.y - p.y);
            int sx = Math.Sign(end.x - p.x), sy = Math.Sign(end.y - p.y);
            int crossedX = 0, crossedY = 0;
            while (p != end)
            {
                // 比较到下一条竖、横格线的时刻；交叉相乘保留精确的平局，不用浮点 epsilon。
                int xTime = (2 * crossedX + 1) * dy, yTime = (2 * crossedY + 1) * dx;
                if (xTime == yTime && (Blocked(p + new Vector2Int(sx, 0)) || Blocked(p + new Vector2Int(0, sy))))
                    return false;
                if (xTime <= yTime) { p.x += sx; crossedX++; }
                if (yTime <= xTime) { p.y += sy; crossedY++; }
                // 射线首次迎面碰到的墙本身可见，但不能穿过它看到后方。
                if (p != end && Blocked(p)) return false;
            }
            return true;
        }

        internal bool SeesFrom(Vector2Int from, Vector2Int to) =>
            !Blocked(from) && Inside(to) && (baked[Id(from) * words + (Id(to) >> 6)] & Bit(Id(to))) != 0;

        internal Fog State(Vector2Int p)
        {
            if (!Inside(p)) return Fog.Unknown;
            int i = Id(p);
            if ((current[i >> 6] & Bit(i)) != 0) return Fog.Live;
            return (explored[i >> 6] & Bit(i)) != 0 ? Fog.Memory : Fog.Unknown;
        }

        void ShareSight()
        {
            int a = Id(scouts[0]) * words, b = Id(scouts[1]) * words;
            for (int w = 0; w < words; w++)
            {
                // 当前并集必须重新覆盖；只有探索记忆单调累积。记忆中没有目标对象。
                current[w] = baked[a + w] | baked[b + w];
                explored[w] |= current[w];
            }
        }

        internal bool Move(int who, Vector2Int step)
        {
            if (Math.Abs(step.x) + Math.Abs(step.y) != 1) return false;
            var next = scouts[who] + step;
            if (Blocked(next) || next == scouts[1 - who]) return false;
            scouts[who] = next;
            ShareSight();
            return true;
        }

        internal void Reset()
        {
            Array.Copy(starts, scouts, 2);
            Array.Clear(explored, 0, words);
            ShareSight();
        }
    }
}
