using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.Profiling;
using Debug = UnityEngine.Debug;

namespace TXYDome.FixedLockstep.Editor
{
    public static class FixedLockstepChecks
    {
        private const string Chapter = "Assets/Demos/02_FixedLockstep/";

        // 单独打包本章，且只对这个验收 Player 开启探针；退出后恢复项目原有脚本后端。
        public static void BuildProbe()
        {
            string[] args = Environment.GetCommandLineArgs();
            int opt = Array.IndexOf(args, "-fxBuild");
            if (opt < 0 || opt + 1 == args.Length) throw new ArgumentException("Supply -fxBuild <output.exe>.");
            var group = UnityEditor.Build.NamedBuildTarget.Standalone;
            var previous = PlayerSettings.GetScriptingBackend(group);
            try
            {
                PlayerSettings.SetScriptingBackend(group,
                    Array.IndexOf(args, "-fxIl2cpp") >= 0 ? ScriptingImplementation.IL2CPP : ScriptingImplementation.Mono2x);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { Chapter + "FixedLockstep.unity" }, target = BuildTarget.StandaloneWindows64,
                    locationPathName = args[opt + 1], extraScriptingDefines = new[] { "FX_PLAYER_CHECK" }
                });
                if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                    throw new InvalidOperationException("Conformance player build: " + report.summary.result);
            }
            finally { PlayerSettings.SetScriptingBackend(group, previous); }
        }

        [MenuItem("Demo Lab/02 Fixed point/Verify replay")]
        public static void Run()
        {
            string path = Chapter + "FixedLockstep.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                bool found = false;
                foreach (var root in scene.GetRootGameObjects())
                    found |= root.TryGetComponent(out FixedLockstepLab lab) && lab.isActiveAndEnabled && root.GetComponent<UnityEngine.Camera>().enabled;
                if (!found) throw new InvalidDataException("Scene must contain an enabled flight recorder and camera.");
                VerifyTrace();
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void VerifyTrace()
        {
            using (var stream = new MemoryStream())
            using (var sha = SHA256.Create())
            {
                FlightState.WriteTrace(stream);
                byte[] data = stream.ToArray();
                string hash = BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
                string golden = File.ReadAllText(Chapter + "Golden.sha256.txt").Trim();
                string[] args = Environment.GetCommandLineArgs();
                int opt = Array.IndexOf(args, "-fxReference");
                if (opt >= 0)
                {
                    if (opt + 1 == args.Length) throw new ArgumentException("Expected a file after -fxReference.");
                    byte[] expected = File.ReadAllBytes(args[opt + 1]);
                    if (expected.Length != data.Length) throw new InvalidDataException($"Trace length {expected.Length}, expected {data.Length}.");
                    for (int i = 0; i < data.Length; i++)
                        if (data[i] != expected[i])
                        {
                            string where = i < 12 ? "header" : $"tick {(i - 12) / FlightState.ByteSize + 1}, state byte {(i - 12) % FlightState.ByteSize}";
                            throw new InvalidDataException($"First mismatch: {where}; Unity={data[i]:X2}, reference={expected[i]:X2}.");
                        }
                }
                if (hash != golden) throw new InvalidDataException($"Golden trace mismatch: {hash} (expected {golden}).");
                Debug.Log($"[FXR1] PASS {FlightState.FrameCount} ticks, {data.Length} bytes, SHA-256 {hash}; " +
                    (opt >= 0 ? "all server bytes matched." : "golden checked; no external server trace supplied."));
            }

            FlightState control = default, altered = default;
            int first = 0;
            for (int i = 0; i < FlightState.FrameCount; i++)
            {
                byte command = FlightState.CommandAt(i);
                control = control.Step(command);
                altered = altered.Step(i == 23 ? (byte)(command ^ 4) : command);
                if (first == 0 && !control.SameState(altered)) first = control.Frame;
            }
            if (first != 24) throw new InvalidDataException($"Expected first altered tick 24, got {first}.");

            var timer = new Stopwatch();
            FlightState sample = default;
            Profiler.BeginSample("FXR1 / 6000 simulation ticks");
            try
            {
                timer.Start();
                for (int run = 0; run < 10; run++)
                {
                    sample = default;
                    for (int i = 0; i < FlightState.FrameCount; i++) sample = sample.Step(FlightState.CommandAt(i));
                }
                timer.Stop();
            }
            finally { Profiler.EndSample(); }
            if (!control.SameState(sample)) throw new InvalidDataException("Replay restart mismatch.");
            Debug.Log($"[FXR1] altered input detected at tick 24; simulation only: {timer.Elapsed.TotalMilliseconds:F2} ms / 6000 ticks.");
        }
    }
}
