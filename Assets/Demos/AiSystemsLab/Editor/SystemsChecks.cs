using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using TXYDome.Courier;
using TXYDome.JumpGrid;
using TXYDome.JumpGrid.Editor;
using TXYDome.Realm;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace TXYDome.AiSystems.Editor
{
    public static class SystemsChecks
    {
        const string Courier = "Assets/Demos/08_CourierTree/CourierTree.unity";
        const string Grid = "Assets/Demos/09_JumpGrid/JumpGrid.unity";
        const string Realm = "Assets/Demos/10_RealmTicks/RealmTicks.unity";
        static void Require(bool yes, string why) { if (!yes) throw new InvalidDataException(why); }
        static void InScene<T>(string path, Action<T> test) where T : MonoBehaviour
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var lab = scene.GetRootGameObjects().Select(r => r.GetComponent<T>()).Single(r => r);
                Require(lab.isActiveAndEnabled && lab.GetComponent<Camera>().enabled, "Missing lab/camera: " + path);
                test(lab);
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Demo Lab/08 Courier tree/Run scene checks")]
        public static void CheckCourier() => InScene<CourierLab>(Courier, lab =>
        {
            var tree = lab.CreateTree(); var state = tree.State;
            int Node(string name) => Enumerable.Range(0, tree.Count).Single(i => tree.Spec(i).name == name);
            void Expect(string action, Result status)
            {
                Require(tree.Tick() == status && tree.Active == Node(action) && tree.Status(tree.Active) == status, "Unexpected action: " + action);
            }
            Expect("Patrol", Result.Running);
            state.Parcel = true; Expect("Deliver", Result.Running);
            int p = state.Position; Expect("Deliver", Result.Running);
            Require(state.Position == p + 1 && tree.Status(Node("Patrol")) == Result.Unvisited, "Running lost position or visited fallback");
            state.LowBattery(); p = state.Position; Expect("GoToDock", Result.Running);
            Require(state.Position == p - 1 && state.Parcel && tree.Status(Node("Deliver")) == Result.Unvisited, "Priority did not preempt");
            while (state.Position > 1) Expect("GoToDock", Result.Running);
            Expect("Charge", Result.Running);
            Require(state.Position == 0 && tree.Status(Node("GoToDock")) == Result.Success, "Sequence skipped dock");
            while (state.Battery < 75) Expect("Charge", Result.Running);
            Expect("Charge", Result.Success);
            Require(state.Battery == 100 && !state.Returning && state.Parcel, "Charge released too early");
            for (int i = 0; i < 9; i++) Expect("Deliver", Result.Running);
            Expect("Deliver", Result.Success);
            Require(state.Delivered == 1 && !state.Parcel, "Parcel not committed once");
            Expect("Patrol", Result.Running);
            Debug.Log($"[COURIER] PASS | patrol > deliver > dock > charge > deliver > patrol; ticks={tree.Ticks}, delivered={state.Delivered}");
        });

        [MenuItem("Demo Lab/09 Jump grid/Run scene checks")]
        public static void CheckGrid() => InScene<JumpGridLab>(Grid, GridOracle.Verify);

        [MenuItem("Demo Lab/10 Realm ticks/Run scene checks")]
        public static void CheckRealm() => InScene<RealmLab>(Realm, lab =>
        {
            uint end = 0;
            foreach (int cap in new[] { 1, 2, 4 })
            {
                var a = new MarketWorld(lab.Population, lab.Seed);
                var b = new MarketWorld(lab.Population, lab.Seed);
                long serial = 0, workers = 0; var pool = new TickWorkers(cap);
                using (pool)
                {
                    // 用不能整除 2/4 的大小，入口计数证明每个真实工作线程各覆盖一次独立区间。
                    var writes = new int[67]; var ids = new int[cap];
                    int caller = Thread.CurrentThread.ManagedThreadId;
                    pool.Run(writes.Length, (lo, hi) =>
                    {
                        int id = Thread.CurrentThread.ManagedThreadId;
                        Require(id != caller, "Range executed on owner");
                        ids[(lo * cap + writes.Length - 1) / writes.Length] = id;
                        for (int i = lo; i < hi; i++) Interlocked.Increment(ref writes[i]);
                    });
                    Require(ids.Distinct().Count() == cap && writes.All(v => v == 1), "Overlap or missing worker partition");
                    int grants = 0;
                    for (int t = 0; t < 128; t++)
                    {
                        long t0 = Stopwatch.GetTimestamp(); a.Step(); long t1 = Stopwatch.GetTimestamp();
                        b.Step(pool); long t2 = Stopwatch.GetTimestamp();
                        Require(pool.Peak >= 1 && pool.Peak <= cap && a.SameState(b), $"World mismatch at tick {t + 1}, cap {cap}");
                        grants += a.Grants;
                        if (t >= 8) { serial += t1 - t0; workers += t2 - t1; }
                    }
                    Require(grants > 0 && grants < 128 * a.Population && grants == Enumerable.Range(0, a.Population).Sum(a.Goods), "Invalid grant accounting");
                    uint hash = b.Fingerprint();
                    Require(cap == 1 || hash == end, "Seed replay changed with cap"); end = hash;
                    double ms = 1000.0 / (120 * Stopwatch.Frequency);
                    Debug.Log($"[REALM] cap={cap} tick={a.Tick} grants={grants} state={hash:X8} mean serial/pool={serial * ms:F3}/{workers * ms:F3} ms");
                }
                Require(pool.Stopped, "Pool was not joined");
            }
            Debug.Log("[REALM] PASS | 128 ticks x 3 caps; all NPCs and all markets equal at every barrier");
        });
        public static void RunAll() { CheckCourier(); CheckGrid(); CheckRealm(); }

        public static void BuildPlayProbe()
        {
            RunAll();
            string[] args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-systemsBuild");
            if (i < 0 || i + 1 >= args.Length) throw new ArgumentException("Supply -systemsBuild <output.exe>");
            var group = UnityEditor.Build.NamedBuildTarget.Standalone;
            var previous = PlayerSettings.GetScriptingBackend(group);
            try
            {
                PlayerSettings.SetScriptingBackend(group, ScriptingImplementation.Mono2x);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { Courier, Grid, Realm }, target = BuildTarget.StandaloneWindows64, locationPathName = args[i + 1],
                    extraScriptingDefines = new[] { "AI_SYSTEMS_PROBE" }, options = BuildOptions.Development
                });
                Require(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded, "Player build: " + report.summary.result);
            }
            finally { PlayerSettings.SetScriptingBackend(group, previous); }
        }
    }
}
