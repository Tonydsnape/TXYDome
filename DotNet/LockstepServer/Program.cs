using System;
using System.IO;
using System.Security.Cryptography;
using TXYDome.FixedLockstep;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: LockstepServer <new trace file>");
    return 2;
}
using var trace = new MemoryStream();
FlightState.WriteTrace(trace);
trace.Position = 0;
string digest = Convert.ToHexString(SHA256.HashData(trace));
trace.Position = 0;
using var file = new FileStream(args[0], FileMode.CreateNew, FileAccess.Write);
trace.CopyTo(file);
Console.WriteLine($"{FlightState.FrameCount} ticks | {file.Length} bytes | SHA-256 {digest}");
return 0;
