using System;
using System.Buffers.Binary;
using System.IO;
using Txy.FixedMath;

namespace TXYDome.FixedLockstep
{
    /// <summary>示例业务逻辑：Unity 与无头服务端编译同一文件。Tick 的参数没有 dt、系统时间或浮点数。</summary>
    public readonly struct FlightState
    {
        public const int TickRate = 30, FrameCount = 600, ByteSize = 32, HeaderSize = 12;
        public readonly int Frame;
        public readonly FixVec3 Position;
        public readonly Turn32 Heading;
        private static readonly Fix64 DistancePerTick = Fix64.FromRatio(3, TickRate);
        private static readonly Turn32 TurnPerTick = Turn32.FromTurns(Fix64.FromRatio(1, 150));

        private FlightState(int frame, FixVec3 position, Turn32 heading)
        { Frame = frame; Position = position; Heading = heading; }

        // 输入协议：低两位是转向(0直/1左/2右)，第 2 位是爬升，否则下降；非法组合不能静默修复。
        public static byte CommandAt(int zeroBasedFrame)
        {
            if (zeroBasedFrame < 0 || zeroBasedFrame >= FrameCount) throw new ArgumentOutOfRangeException(nameof(zeroBasedFrame));
            return (byte)((zeroBasedFrame / 90 % 2 == 0 ? 1 : 2) | (zeroBasedFrame / 45 % 2 == 0 ? 4 : 0));
        }

        public FlightState Step(byte command)
        {
            int turn = command & 3;
            if (turn == 3 || command > 6) throw new ArgumentOutOfRangeException(nameof(command));
            Turn32 heading = turn == 0 ? Heading : turn == 1 ? Heading + TurnPerTick : Heading - TurnPerTick;
            heading.SinCos(out Fix64 sin, out Fix64 cos);
            Fix64 vertical = Fix64.FromRaw(((command & 4) != 0 ? 1L : -1L) << 30);
            FixVec3 direction = new FixVec3(cos, vertical, sin);
            if (!direction.TryNormalize(out FixVec3 unit)) throw new InvalidOperationException("Invalid heading.");
            return new FlightState(checked(Frame + 1), Position + unit * DistancePerTick, heading);
        }

        public void Write(Span<byte> destination)
        {
            if (destination.Length < ByteSize) throw new ArgumentException("Expected 32 bytes.", nameof(destination));
            BinaryPrimitives.WriteInt32LittleEndian(destination, Frame);
            Position.WriteLittleEndian(destination.Slice(4));
            Heading.WriteLittleEndian(destination.Slice(28));
        }

        public bool SameState(FlightState other) =>
            Frame == other.Frame && Heading == other.Heading && Position == other.Position;

        public static void WriteHeader(Span<byte> buffer)
        {
            if (buffer.Length < HeaderSize) throw new ArgumentOutOfRangeException(nameof(buffer));
            buffer[0] = (byte)'F'; buffer[1] = (byte)'X'; buffer[2] = (byte)'R'; buffer[3] = (byte)'1';
            BinaryPrimitives.WriteInt32LittleEndian(buffer.Slice(4), TickRate);
            BinaryPrimitives.WriteInt32LittleEndian(buffer.Slice(8), FrameCount);
        }
        public static void WriteTrace(Stream output)
        {
            // FXR1 + tick rate + frame count (均小端)，然后按序写 600 个状态；不转储结构体内存。
            byte[] buffer = new byte[ByteSize];
            WriteHeader(buffer);
            output.Write(buffer, 0, HeaderSize);
            FlightState state = default;
            for (int i = 0; i < FrameCount; i++)
            {
                state = state.Step(CommandAt(i));
                state.Write(buffer);
                output.Write(buffer, 0, ByteSize);
            }
        }
    }
}
