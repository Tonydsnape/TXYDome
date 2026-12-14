#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TXYDome.VolumeII
{
    // 仅由本章菜单或开发版命令行显式启动。普通游玩不附加探针，也不强制退出。
    public sealed class SceneComplexityProbe : MonoBehaviour
    {
        public const string ScenePath = "Assets/Demos/VolumeII/13_SceneComplexity/SceneComplexity.unity";
        public const string Key = "TXYDome.II13.Check";
        double deadline;
        bool stopping;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
#if UNITY_EDITOR
            if (!UnityEditor.SessionState.GetBool(Key, false)) return;
#else
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ii13Check") < 0) return;
#endif
            new GameObject("II13 Play checks").AddComponent<SceneComplexityProbe>();
        }

        void OnEnable()
        {
            deadline = Time.realtimeSinceStartupAsDouble + 180;
            Application.logMessageReceived += OnLog;
        }
        void OnDisable() => Application.logMessageReceived -= OnLog;
        void Update()
        {
            if (!stopping && Time.realtimeSinceStartupAsDouble > deadline)
                Debug.LogError("[II13] Real Scene check timed out.");
        }
        void OnLog(string message, string trace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) Stop(1);
        }
        void Stop(int code)
        {
            if (stopping) return;
            stopping = true;
#if UNITY_EDITOR
            UnityEditor.SessionState.SetInt(Key+".exit", code);
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit(code);
#endif
        }
        static void Require(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException("[II13] "+detail);
        }

        static void Synthetic()
        {
            var b = new FrameBudget(); b.Reset();
            for (int i = 0; i < 180; i++) b.Observe(i % 2 == 0 ? 14 : 19, true);
            Require(b.Level == FrameBudget.MaxLevel, "Chattered under alternating noise");
            b.Observe(40, true);
            for (int i = 0; i < 30; i++) b.Observe(FrameBudget.TargetMs, true);
            Require(b.Level == FrameBudget.MaxLevel, "Isolated spike changed budget");
            for (int i = 0; i < 240; i++) b.Observe(30, true);
            Require(b.Level == 0 && b.Radius == 3, "Sustained pressure did not stop at safety floor");
            for (int i = 0; i < 240; i++) b.Observe(11, true);
            Require(b.Level == FrameBudget.MaxLevel && b.Radius == 15, "Recovery did not regain ceiling");
            b.Reset();
            for (int i = 0; i < 240; i++) b.Observe(30, false);
            Require(b.Level == FrameBudget.MaxLevel && b.FilteredMs > FrameBudget.HighMs, "Baseline reacted or ignored timing");
            Debug.Log("[II13 SYNTHETIC] Alternating noise, isolated spike, sustained pressure, recovery and fixed baseline passed. NOT measured frame times.");
        }

        static void CheckBindings(SurveyTerrain terrain)
        {
            // 独立盘点活跃 Collider 对应的实际 Renderer/Mesh；不把预建但未显示的 Mesh 算进来。
            int fine = 0, coarse = 0, triangles = 0;
            foreach (var floor in FindObjectsOfType<MeshCollider>())
            {
                var mf = floor.GetComponent<MeshFilter>();
                Require(floor.enabled && mf && mf.GetComponent<MeshRenderer>().enabled, "Inactive renderer/floor pair");
                var mesh = mf.sharedMesh;
                int n = (int)mesh.GetIndexCount(0) / 3;
                if (n == 512 && mesh == floor.sharedMesh) fine++;
                else if (n == 104 && mesh != floor.sharedMesh) coarse++;
                else Require(false, "Unexpected terrain topology: "+n);
                triangles += n;
            }
            Require(fine == terrain.FineTiles && coarse == terrain.CoarseTiles && triangles == terrain.Triangles,
                "HUD does not match bound meshes");
        }

        IEnumerator Start()
        {
            Require(SceneManager.GetActiveScene().path == ScenePath, "Wrong Play scene");
            var lab = Camera.main.GetComponent<SceneComplexityLab>();
            Require(lab && lab.Terrain != null, "Missing lab");
            Synthetic();
            // 在同一世界位置独立检查两端预算对同一批地块的作用，不将此段计入两趟实测。
            var p = MeshResidencyLab.Route(160);
            lab.Terrain.SetRadius(p, 15); CheckBindings(lab.Terrain);
            int maxTris = lab.Terrain.Triangles, active = lab.Terrain.FineTiles + lab.Terrain.CoarseTiles;
            lab.Terrain.SetRadius(p, 3); CheckBindings(lab.Terrain);
            Require(lab.Terrain.Triangles < maxTris && lab.Terrain.FineTiles + lab.Terrain.CoarseTiles == active,
                "Radius did not exchange real geometry within the fixed outer ring");
            var path = new Vector3[MeshResidencyLab.LastStep+1];
            for (int pass = 0; pass < 2; pass++)
            {
                bool adaptive = pass == 1;
                lab.Replay(adaptive);
                int previous = -1, scanFrames = 0, minLevel = FrameBudget.MaxLevel;
                long scanNs = 0; int recorded = 0;
                using var marker = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "II13.SampleTerrainReturns");
                while (!lab.Finished)
                {
                    yield return null;
                    if (lab.Sample < 0 || lab.Finished) continue;
                    Require(lab.Sample == ++previous, "Repeated or skipped submitted frame");
                    bool scan = lab.Step >= 84 && lab.Step < 224;
                    if (scan) scanFrames++;
                    if (scan && marker.Valid && marker.LastValue > 0) { scanNs += marker.LastValue; recorded++; }
                    int expected = scan ? lab.Terrain.FineTiles * SurveyTerrain.Dense * SurveyTerrain.Dense +
                        lab.Terrain.CoarseTiles * SurveyTerrain.Sparse * SurveyTerrain.Sparse : 0;
                    Require(lab.Terrain.ReturnCount == expected, "Load schedule / real ray count mismatch");
                    if (!adaptive) Require(lab.Budget.Level == FrameBudget.MaxLevel, "Fixed radius changed");
                    if (scan) minLevel = Mathf.Min(minLevel, lab.Budget.Level);
                    if (lab.Sample % SceneComplexityLab.FramesPerStep != 0) continue;
                    if (adaptive) Require((lab.Chassis-path[lab.Step]).sqrMagnitude < 1e-6f, "Different physical patrol");
                    else path[lab.Step] = lab.Chassis;
                    for (int foot = 0; foot < 4; foot++)
                    {
                        var contact = lab.Contact(foot);
                        Require(Physics.Raycast(contact+Vector3.up, Vector3.down, out var hit, 2, TraversalCourse.Solid) &&
                            Mathf.Abs(hit.point.y-contact.y) < .002f, "Unsupported skid");
                        var floor = hit.collider as MeshCollider;
                        Require(floor && floor.sharedMesh == floor.GetComponent<MeshFilter>().sharedMesh, "Coarse ground under skid");
                    }
                }
                Require(previous == SceneComplexityLab.Frames-1 && scanFrames == 420, "Incomplete patrol or scan");
                Debug.Log($"[II13 CHECK] {(adaptive ? "AUTO" : "FIXED")} 337 supported waypoints, {scanFrames} scan frames; scan min level={minLevel+1}, end level={lab.Budget.Level+1}");
                if (recorded > 0) Debug.Log($"[II13 PROFILE] Real scan CPU marker mean {scanNs/(1e6*recorded):F2} ms ({recorded} nonempty recorder samples)");
            }
            Debug.Log("[II13 PLAY] PASS | synthetic checks separate; both measured patrols complete.");
            Stop(0);
        }
    }
}
#endif
