using System;
using System.Collections.Generic;
using UnityEngine;

namespace TXYDome.VolumeIII.MovePreview
{
    internal sealed class Passage
    {
        internal const int Units = 10, Radius = 2;
        internal static readonly Vector2Int Spawn = new Vector2Int(20, 30), Gate = new Vector2Int(6, 4);
        readonly string[] rows;
        internal int Width => rows[0].Length;
        internal int Height => rows.Length;

        internal Passage(string text)
        {
            rows = text.TrimEnd('\r', '\n').Replace("\r", "").Split('\n');
            foreach (var row in rows)
                if (row.Length != Width) throw new ArgumentException("Passage has unequal row widths.");
            if (Wall(Gate.x, Gate.y) || !Wall(Gate.x, Gate.y + 1) || !Wall(Gate.x, Gate.y - 1))
                throw new ArgumentException("Expected the north/south wall with a gap at (6,4).");
        }

        internal bool Wall(int x, int y) => x < 0 || y < 0 || x >= Width || y >= Height || rows[Height - 1 - y][x] == '#';

        // 格心为整数格坐标。逻辑只用十分之一格的整数，含半径检测；每步仅沿一轴走 2 单位，不能跳过一堵墙。
        static int Cell(int p) => p < -Units / 2 ? -1 : (p + Units / 2) / Units;
        internal bool InGate(Vector2Int p) =>
            Cell(p.x - Radius) <= Gate.x && Cell(p.x + Radius) >= Gate.x &&
            Cell(p.y - Radius) <= Gate.y && Cell(p.y + Radius) >= Gate.y;

        internal Vector2Int Step(Vector2Int p, Vector2Int direction, bool closed)
        {
            var n = p + direction * 2;
            for (int y = Cell(n.y - Radius); y <= Cell(n.y + Radius); y++)
            for (int x = Cell(n.x - Radius); x <= Cell(n.x + Radius); x++)
                if (Wall(x, y) || (closed && x == Gate.x && y == Gate.y)) return p;
            return n;
        }
    }

    internal readonly struct Command
    {
        internal readonly int Id;
        internal readonly Vector2Int Direction;
        internal Command(int id, Vector2Int direction) { Id = id; Direction = direction; }
    }

    // 下行帧只有输入与环境裁决，没有坐标快照。两种表现各自消费同一个有序帧。
    internal readonly struct SealedMove
    {
        internal readonly Command Input;
        internal readonly bool Closed;
        internal SealedMove(Command input, bool closed) { Input = input; Closed = closed; }
    }

    internal sealed class MoveClient
    {
        readonly Passage map;
        readonly bool preview;
        readonly Queue<Command> pending = new Queue<Command>(16);
        internal Vector2Int Logic { get; private set; } = Passage.Spawn;
        internal Vector2Int Display { get; private set; } = Passage.Spawn;
        internal bool Closed { get; private set; }
        internal int Confirmed { get; private set; }
        internal int Pending => pending.Count;
        internal MoveClient(Passage map, bool preview) { this.map = map; this.preview = preview; }

        internal void Confirm(SealedMove frame)
        {
            if (frame.Input.Id != Confirmed + 1) throw new InvalidOperationException("Non-contiguous confirmation.");
            Confirmed = frame.Input.Id;
            Closed = frame.Closed;
            Logic = map.Step(Logic, frame.Input.Direction, Closed);
            Display = Logic;
            if (pending.Count == 0) return; // 等确认模式，或本地命令在零延迟下当帧已确认。
            if (pending.Dequeue().Id != Confirmed) throw new InvalidOperationException("Prediction/confirmation sequence mismatch.");
            // 回到确认锚点，只重算尚未确认的后缀，包括转向和零输入；绝不把 Display 写回 Logic。
            foreach (var later in pending) Display = map.Step(Display, later.Direction, Closed);
        }

        internal void Sample(Command input)
        {
            if (!preview || input.Id <= Confirmed) return;
            pending.Enqueue(input);
            Display = map.Step(Display, input.Direction, Closed);
        }
    }

    internal sealed class MoveFrames
    {
        internal const double TickSeconds = .05;
        internal const int ReplayClose = 32, LastInput = 39;
        readonly Passage map;
        readonly Queue<Command> upstream = new Queue<Command>(8);
        readonly Queue<SealedMove> downstream = new Queue<SealedMove>(8);
        bool closeRequested;
        internal readonly int Delay;
        internal readonly MoveClient Wait, Local;
        internal int Tick { get; private set; }
        internal int Sealed { get; private set; }
        internal Vector2Int Authority { get; private set; } = Passage.Spawn;
        internal bool ServerClosed { get; private set; }
        internal bool Drained => upstream.Count == 0 && downstream.Count == 0 && Local.Pending == 0;
        internal MoveFrames(Passage map, int delay)
        {
            this.map = map; Delay = delay;
            Wait = new MoveClient(map, false); Local = new MoveClient(map, true);
        }

        internal static Vector2Int Recording(int id)
        {
            if (id >= 11 && id <= 20 || id >= 26 && id <= 35) return Vector2Int.right;
            if (id >= 21 && id <= 25 || id >= 36 && id <= 38) return Vector2Int.up;
            return Vector2Int.zero;
        }

        internal void RequestClose() => closeRequested = true;

        // 先处理到期消息，再让调用方观测纠正，最后才加本拍采样：不把正常迈步算成纠正距离。
        internal void Deliver(bool hasInput, Command input, bool replay)
        {
            Tick++;
            if (hasInput) upstream.Enqueue(input);
            if (upstream.Count != 0 && upstream.Peek().Id + Delay <= Tick)
            {
                var cmd = upstream.Dequeue();
                if (replay && cmd.Id == ReplayClose) RequestClose();
                // 手动关门若正夹着权威角色，则等它走出缺口；预表现角色不参与这个裁决。
                if (closeRequested && !map.InGate(Authority)) ServerClosed = true;
                Authority = map.Step(Authority, cmd.Direction, ServerClosed);
                Sealed = cmd.Id;
                downstream.Enqueue(new SealedMove(cmd, ServerClosed));
            }
            if (downstream.Count != 0 && downstream.Peek().Input.Id + Delay * 2 <= Tick)
            {
                var frame = downstream.Dequeue();
                Wait.Confirm(frame); Local.Confirm(frame);
            }
        }
    }
}
