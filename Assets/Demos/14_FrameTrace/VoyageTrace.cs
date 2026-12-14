using System;

namespace TXYDome.FrameTrace
{
    public enum Drift { None, Trim, Flash }
    public enum Stage { ReadHelm, TrimSail, Advance, Flash, Quench }
    public enum Signal { Input, Helm, Thrust, Distance, Lamp }

    // 一次航行只有整数状态。快照按值复制；下一阶段改写工作状态时，旧证据不会跟着变。
    public struct Ship
    {
        public int Helm, Thrust, Distance, Lamp;
    }

    public readonly struct Observation
    {
        public readonly int Input;
        public readonly Ship Ship;
        public Observation(int input, Ship ship) { Input = input; Ship = ship; }
        public int Read(Signal field)
        {
            switch (field)
            {
                case Signal.Input: return Input;
                case Signal.Helm: return Ship.Helm;
                case Signal.Thrust: return Ship.Thrust;
                case Signal.Distance: return Ship.Distance;
                case Signal.Lamp: return Ship.Lamp;
                default: throw new ArgumentOutOfRangeException(nameof(field));
            }
        }
    }

    public sealed class VoyageTrace
    {
        delegate void Operation(ref Ship ship, int input, bool miscalibrated);
        // 表的次序就是模拟的执行次序；业务函数不接触记录器，也无需手写日志。
        static readonly Operation[] Route = { ReadHelm, TrimSail, Advance, Flash, Quench };
        public static int StageCount => Route.Length;
        readonly Observation[,] rows;
        public int Frames => rows.GetLength(0);
        public Observation this[int frame, Stage stage] => rows[frame - 1, (int)stage];

        public static int[] MakeTape(int seed, int count)
        {
            var tape = new int[count];
            uint rng = unchecked((uint)seed);
            for (int i = 0; i < count; i++)
            {
                rng = unchecked(rng * 1664525u + 1013904223u);
                tape[i] = (int)((rng >> 16) % 7) - 3;
            }
            return tape;
        }

        public VoyageTrace(int seed, int[] tape, Drift drift, int faultFrame)
        {
            if (faultFrame < 1 || faultFrame > tape.Length) throw new ArgumentOutOfRangeException(nameof(faultFrame));
            rows = new Observation[tape.Length, StageCount];
            var ship = new Ship { Distance = seed & 15 };
            for (int f = 1; f <= tape.Length; f++)
            for (int s = 0; s < StageCount; s++)
            {
                bool fault = f == faultFrame && ((drift == Drift.Trim && s == (int)Stage.TrimSail) ||
                                                 (drift == Drift.Flash && s == (int)Stage.Flash));
                Route[s](ref ship, tape[f - 1], fault);
                rows[f - 1, s] = new Observation(tape[f - 1], ship);
            }
        }

        static void ReadHelm(ref Ship ship, int input, bool _) => ship.Helm = input;
        static void TrimSail(ref Ship ship, int _, bool fault) => ship.Thrust = 4 + ship.Helm + (fault ? 1 : 0);
        static void Advance(ref Ship ship, int _, bool __) => ship.Distance += ship.Thrust;
        static void Flash(ref Ship ship, int _, bool fault) => ship.Lamp = (ship.Distance & 3) ^ (fault ? 1 : 0);
        static void Quench(ref Ship ship, int _, bool __) => ship.Lamp = 0;
    }

    public readonly struct Difference
    {
        public readonly int Frame, A, B;
        public readonly Stage Stage;
        public readonly Signal Field;
        public Difference(int frame, Stage stage, Signal field, int a, int b)
        { Frame = frame; Stage = stage; Field = field; A = a; B = b; }
    }

    public sealed class TraceDiff
    {
        public Difference? First { get; }
        public int DifferentRows { get; }
        readonly bool[,] changed;
        public bool Changed(int frame, Stage stage) => changed[frame - 1, (int)stage];
        public bool FrameChanged(int frame)
        {
            for (int s = 0; s < VoyageTrace.StageCount; s++) if (changed[frame - 1, s]) return true;
            return false;
        }

        // 只接受已经录完的两份轨迹。不能根据故障预设、终态或哈希推断第一次不同的位置。
        public TraceDiff(VoyageTrace a, VoyageTrace b)
        {
            if (a.Frames != b.Frames) throw new ArgumentException("Trace lengths differ.");
            changed = new bool[a.Frames, VoyageTrace.StageCount];
            for (int f = 1; f <= a.Frames; f++)
            for (int s = 0; s < VoyageTrace.StageCount; s++)
            {
                var stage = (Stage)s;
                var left = a[f, stage]; var right = b[f, stage];
                for (Signal field = Signal.Input; field <= Signal.Lamp; field++)
                {
                    int x = left.Read(field), y = right.Read(field);
                    if (x == y) continue;
                    if (!First.HasValue) First = new Difference(f, stage, field, x, y);
                    changed[f - 1, s] = true;
                    DifferentRows++;
                    break; // 行只计一次；面板仍可逐字段查看这一行的所有不同值。
                }
            }
        }
    }
}
