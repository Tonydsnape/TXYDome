using System;
using System.Diagnostics;
using TXYDome.ArcLength;
using TXYDome.BoatSnapshots;
using TXYDome.VoxelColumns;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace TXYDome.PhysicsLab.Editor
{
    public static class PhysicsSceneChecks
    {
        const string Arc = "Assets/Demos/03_ArcLength/ArcLength.unity", Boat = "Assets/Demos/04_BoatSnapshots/BoatSnapshots.unity",
            Voxel = "Assets/Demos/05_VoxelColumns/VoxelColumns.unity";

        static void Check(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException("[Physics Lab] FAIL: " + detail);
        }

        static void InScene<T>(string path, Action<T> test) where T : MonoBehaviour
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                foreach (GameObject root in scene.GetRootGameObjects())
                    if (root.TryGetComponent(out T lab) && lab.isActiveAndEnabled && root.TryGetComponent(out Camera cam) && cam.enabled)
                    { test(lab); return; }
                throw new InvalidOperationException("Missing enabled lab/camera: " + path);
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Demo Lab/03 Arc length/Run scene checks")]
        public static void CheckArc() => InScene<ArcLengthLab>(Arc, lab =>
        {
            ArcPath p = lab.CreatePath();
            lab.SpeedRanges(p, out Vector2 raw, out Vector2 arc);
            float target = p.Length / lab.Duration, join = p.JoinDistance(1);
            Check(raw.y > 4*raw.x && arc.x > .95f*target && arc.y < 1.05f*target, "speed bands");
            Check(p.AtDistance(-1) == p.AtParameter(0) && p.AtDistance(p.Length+1) == p.AtParameter(1), "endpoint clamps");
            Vector2 a = p.AtDistance(join-.01f), b = p.AtDistance(join), c = p.AtDistance(join+.01f);
            Check(Vector2.Distance(b, p.AtParameter(.5f)) < .0001f && Vector2.Dot((b-a).normalized,(c-b).normalized) > .999f, "smooth segment join");
            // 独立以更细的折线当参考，而不是用被测表反证自身正确；同时覆盖两段的弯道。
            const int count = 8192;
            Vector2 previous = p.AtParameter(0);
            float total = 0, maxError = 0;
            for (int i = 1; i <= count; i++)
            {
                Vector2 next = p.AtParameter((float)i/count);
                total += Vector2.Distance(previous, next);
                if (i%32 == 0) maxError = Mathf.Max(maxError, Vector2.Distance(next, p.AtDistance(total)));
                previous = next;
            }
            Check(Mathf.Abs(total-p.Length) < .002f && maxError < .005f, "reference length / inverse map");
            Debug.Log($"[ARC] PASS | length={p.Length:F4} m | raw={raw.x:F3}..{raw.y:F3} m/s | arc={arc.x:F3}..{arc.y:F3} m/s | max inverse error={maxError:F5} m");
        });

        [MenuItem("Demo Lab/04 Boat snapshots/Run scene checks")]
        public static void CheckBoat() => InScene<BoatSnapshotLab>(Boat, lab =>
        {
            BoatTank flat = lab.CreateTank(true);
            float start = flat.Authority.Center.y;
            for (int i = 0; i < 400; i++) flat.Step(0, 0);
            float rest = flat.Authority.Center.y;
            Check(start-rest > .5f && Mathf.Abs(rest-BoatTank.RestHeight) < .001f && Mathf.Abs(flat.Authority.Pitch) < .001f, "calm water equilibrium");
            BoatTank tank = lab.CreateTank();
            float maxGap = 0, maxInterp = 0, maxPitch = 0;
            int interiorSamples = 0;
            var history = new BoatPose[501];
            history[0] = tank.Authority;
            for (int i = 1; i < history.Length; i++)
            {
                tank.Step(1, i > 140 && i < 270 ? .7f : 0);
                history[i] = tank.Authority;
                int received = tank.LatestReceivedTick;
                // 本实验约定每 5 tick 发包，固定 8 tick 后可见；不能提前读取权威船。
                Check(received == Mathf.Max(0, (i-8)/5*5), "packet schedule at " + i);
                int display = Mathf.Max(0, i-13);
                int left = display/5*5;
                BoatPose expected = BoatPose.Between(history[left], history[display == left ? left : left+5], (display-left)/5f);
                Check(Vector3.Distance(tank.Replica.Center, expected.Center) < .0001f
                    && Mathf.Abs(Mathf.DeltaAngle(tank.Replica.Heading, expected.Heading)) < .001f
                    && Mathf.Abs(tank.Replica.Pitch-expected.Pitch) < .0001f, "snapshot bracket at " + i);
                float historicalError = Vector3.Distance(tank.Replica.Center, history[display].Center);
                if (display%5 != 0 && historicalError > .00001f) interiorSamples++;
                maxInterp = Mathf.Max(maxInterp, historicalError);
                maxGap = Mathf.Max(maxGap, tank.CurrentGap);
                maxPitch = Mathf.Max(maxPitch, Mathf.Abs(tank.Authority.Pitch));
            }
            Check(history[140].Center.z > 3 && history[270].Heading > 20 && history[270].Heading < 120, "thrust / rudder");
            Check(maxPitch > .02f && maxPitch < .4f && maxGap > .5f && maxInterp < .05f && interiorSamples > 100, "wave response / live interpolation");
            for (int i = 0; i < 500; i++) tank.Step(0, 0);
            Vector3 delta = tank.Authority.Center-tank.Replica.Center;
            float coastGap = new Vector2(delta.x,delta.z).magnitude;
            Check(coastGap < .002f, "horizontal convergence after coasting");
            Debug.Log($"[BOAT] PASS | restY={rest:F4} m | turn={history[270].Heading:F1} deg | peak current gap={maxGap:F3} m | peak same-time error={maxInterp*1000:F2} mm | coast XZ gap={coastGap:F5} m");
        });

        [MenuItem("Demo Lab/05 Voxel columns/Run scene checks")]
        public static void CheckVoxel() => InScene<VoxelColumnLab>(Voxel, lab =>
        {
            VoxelMap m = lab.CreateMap();
            int[] known = { 9, -1, 6, -1, 15 };
            for (int i = 0; i < known.Length; i++)
            {
                Vector3Int p = lab.Probe(i);
                Check(m.CastDense(p.x,p.y,p.z,out _) == known[i] && m.CastPacked(p.x,p.y,p.z,out _) == known[i], "preset " + i);
            }
            int hits = 0, misses = 0, bytes = 0, words = 0;
            for (int z = -1; z <= m.Depth; z++)
                for (int x = -1; x <= m.Width; x++)
                    for (int y = -1; y <= VoxelMap.Height; y++)
                    {
                        int a = m.CastDense(x,y,z,out int d), b = m.CastPacked(x,y,z,out int w);
                        Check(a == b, $"hit differs at ({x},{y},{z})");
                        if (x >= 0 && x < m.Width && z >= 0 && z < m.Depth && y >= 0 && y < VoxelMap.Height)
                        { if (a < 0) misses++; else hits++; bytes += d; words += w; }
                        else if (y != VoxelMap.Height || x < 0 || x >= m.Width || z < 0 || z >= m.Depth)
                            Check(a == -1 && d == 0 && w == 0, "outside should not read map");
                        else Check(a == m.CastDense(x,VoxelMap.Height-1,z,out _), "start above ceiling");
                    }
            Check(m.DenseBytes == 8*m.PackedBytes && hits > 0 && misses > 0 && bytes > words, "storage or work");
            int Sweep(bool packed)
            {
                int sum = 0;
                for (int z = 0; z < m.Depth; z++)
                    for (int x = 0; x < m.Width; x++)
                        for (int y = 0; y < VoxelMap.Height; y++)
                            sum += packed ? m.CastPacked(x,y,z,out _) : m.CastDense(x,y,z,out _);
                return sum;
            }
            double TimeSweep(bool packed)
            {
                int expected = Sweep(packed), sum = 0;
                Profiler.BeginSample(packed ? "Voxel / packed queries" : "Voxel / dense queries");
                var timer = Stopwatch.StartNew();
                try { for (int r = 0; r < 100; r++) sum += Sweep(packed); }
                finally { timer.Stop(); Profiler.EndSample(); }
                Check(sum == 100*expected, "sweep checksum");
                return timer.Elapsed.TotalMilliseconds;
            }
            double denseMs = TimeSweep(false), packedMs = TimeSweep(true);
            Debug.Log($"[VOXEL] PASS | hits/misses={hits}/{misses} | payload={m.DenseBytes}/{m.PackedBytes} B | reads={bytes} bytes / {words} words | 100 sweeps dense/packed={denseMs:F2}/{packedMs:F2} ms");
        });

        public static void RunAll() { CheckArc(); CheckBoat(); CheckVoxel(); }

        // 仅这个临时 Player 编入探针。正常打开场景不会自动切章或退出。
        public static void BuildPlayProbe()
        {
            RunAll();
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-physicsBuild");
            if (i < 0 || i+1 >= args.Length) throw new ArgumentException("Supply -physicsBuild <output.exe>.");
            var group = UnityEditor.Build.NamedBuildTarget.Standalone;
            var previous = PlayerSettings.GetScriptingBackend(group);
            try
            {
                PlayerSettings.SetScriptingBackend(group, ScriptingImplementation.Mono2x);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { Arc, Boat, Voxel }, target = BuildTarget.StandaloneWindows64,
                    locationPathName = args[i+1], extraScriptingDefines = new[] { "PHYSICS_LAB_PROBE" }
                });
                Check(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded, "probe build: " + report.summary.result);
            }
            finally { PlayerSettings.SetScriptingBackend(group, previous); }
        }
    }
}
