using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TXYDome.VolumeII.Editor
{
    [InitializeOnLoad]
    public static class MeshResidencyChecks
    {
        const string Path = "Assets/Demos/VolumeII/14_MeshResidency/MeshResidency.unity";
        const string Key = "TXYDome.II14.Check";
        static double deadline;

        static MeshResidencyChecks() => EditorApplication.playModeStateChanged += State;

        [MenuItem("Demo Lab/Volume II/14 - Check mesh residency in Play Mode")]
        public static void Play()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Start outside Play Mode");
            Require(EditorBuildSettings.scenes.Count(s => s.enabled && s.path == Path) == 1, "Enabled scene entry");
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Path);
            Require(scene, "Missing patrol scene");
            SessionState.SetString(Key+".previous", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(Key,true);
            SessionState.SetInt(Key+".exit",1);
            EditorSceneManager.playModeStartScene = scene;
            EditorApplication.EnterPlaymode();
        }

        static void State(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Key,false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                deadline = EditorApplication.timeSinceStartup + 120;
                EditorApplication.update += Watchdog;
                Application.logMessageReceived += OnLog;
                Require(SceneManager.GetActiveScene().path == Path, "Wrong Play scene");
                var lab = Camera.main.GetComponent<MeshResidencyLab>();
                lab.StartCoroutine(Check(lab));
            }
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.update -= Watchdog;
                Application.logMessageReceived -= OnLog;
                var previous = SessionState.GetString(Key+".previous","");
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(previous) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
                SessionState.EraseBool(Key);
                if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(Key+".exit",1));
            }
        }

        static void Watchdog()
        {
            if (EditorApplication.timeSinceStartup > deadline)
            {
                EditorApplication.update -= Watchdog;
                Debug.LogError("[II14] Play verification timed out.");
            }
        }

        static void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Assert && type != LogType.Exception) return;
            SessionState.SetInt(Key+".exit",1);
            EditorApplication.delayCall += EditorApplication.ExitPlaymode;
        }

        static void Require(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException("[II14] "+detail);
        }

        static RaycastHit Floor(float x, float z)
        {
            Require(Physics.Raycast(new Vector3(x,25,z), Vector3.down, out var hit, 45, 1),
                $"Hole at {x:F4},{z:F4}");
            var collider = hit.collider as MeshCollider;
            Require(collider && collider.sharedMesh && collider.sharedMesh == collider.GetComponent<MeshFilter>().sharedMesh
                && collider.GetComponent<MeshRenderer>().enabled, "Support is not the displayed tile");
            return hit;
        }

        // 在真实渲染帧内枚举所有本章 Mesh，包括没有 Filter 引用、已调用 Destroy 但仍活着的实例。
        static PatrolTerrain.Counts Census(out int meshes)
        {
            var result = new PatrolTerrain.Counts();
            meshes = 0;
            foreach (var mesh in Resources.FindObjectsOfTypeAll<Mesh>())
            {
                if (!mesh.name.StartsWith(PatrolTerrain.MeshPrefix, StringComparison.Ordinal)) continue;
                meshes++;
                result.vertices += mesh.vertexCount;
                result.indices += (int)mesh.GetIndexCount(0);
                // 直接读底层缓冲的字节长度，不复用运行时的 stride × count 计算。
                using (var snapshot = Mesh.AcquireReadOnlyMeshData(mesh))
                {
                    var data = snapshot[0];
                    for (int stream = 0; stream < data.vertexBufferCount; stream++)
                        result.bytes += data.GetVertexData<byte>(stream).Length;
                    result.bytes += data.GetIndexData<byte>().Length;
                }
            }
            return result;
        }

        static IEnumerator Check(MeshResidencyLab lab)
        {
            Time.captureDeltaTime = 1f/24;
            var reference = new Vector3[MeshResidencyLab.LastStep+1];
            var streamPeak = new PatrolTerrain.Counts();
            // 第三趟特意从全图基线切回流式；若没有等待销毁屏障，独立枚举会看到基线遗留资源。
            for (int pass = 0; pass < 3; pass++)
            {
                bool baseline = pass == 1;
                lab.Replay(baseline);
                do { yield return null; } while (lab.Draining);
                var peak = new PatrolTerrain.Counts();
                int crossings = 0, uphill = 0, maxOverlap = 0;
                var previous = Vector3.zero;
                for (int step = 0; step < reference.Length; step++)
                {
                    if (step > 0) { do { yield return null; } while (lab.Step < step); }
                    Require(lab.Step == step && lab.AllFine == baseline, "Skipped route sample or wrong mode");
                    var actual = Census(out int resources);
                    var bound = UnityEngine.Object.FindObjectsOfType<MeshCollider>();
                    int fineCount = 0, coarseCount = 0;
                    foreach (var tile in bound)
                    {
                        var m = tile.sharedMesh;
                        Require(m && tile.GetComponent<MeshFilter>().sharedMesh == m, "Collider/filter disagreement");
                        if (m.vertexCount == 289 && m.GetIndexCount(0) == 1536) fineCount++;
                        else if (m.vertexCount == 85 && m.GetIndexCount(0) == 312) coarseCount++;
                        else Require(false, "Unexpected tile topology: "+m.name);
                    }
                    Require(baseline ? fineCount == 96 && coarseCount == 0 : fineCount > 0 && coarseCount > 0 && bound.Length < 96,
                        "Strategy must change real tile residency");
                    maxOverlap = Mathf.Max(maxOverlap, resources-bound.Length);
                    Require(actual.vertices == lab.Terrain.Live.vertices && actual.indices == lab.Terrain.Live.indices &&
                        actual.bytes == lab.Terrain.Live.bytes,
                        $"Live census mismatch at {step}: measured {actual}, ledger {lab.Terrain.Live}");
                    peak.vertices = Mathf.Max(peak.vertices, actual.vertices);
                    peak.indices = Mathf.Max(peak.indices, actual.indices);
                    peak.bytes = Math.Max(peak.bytes, actual.bytes);

                    var p = lab.Body;
                    var floor = Floor(p.x,p.z);
                    Require(Mathf.Abs(p.y-floor.point.y-.95f) < .002f, "Chassis left supporting surface");
                    int planted = 0;
                    for (int i = 0; i < 6; i++)
                    {
                        var foot = lab.Sole(i);
                        float lift = foot.y-Floor(foot.x,foot.z).point.y;
                        Require(lift > -.002f && lift < .223f, "Foot penetration or unsupported lift");
                        if (lift < .002f) planted++;
                    }
                    Require(planted >= 3, "Missing tripod support");
                    if (pass == 0) reference[step] = p;
                    else Require(Vector3.Distance(reference[step],p) < .001f,"Route or support height changed across strategies");
                    if (step > 0)
                    {
                        void Crossing(float a, float b, bool xAxis)
                        {
                            int i0 = Mathf.FloorToInt(a/8), i1 = Mathf.FloorToInt(b/8);
                            if (i0 == i1) return;
                            float edge = Mathf.Max(i0,i1)*8;
                            var mid = Vector3.Lerp(previous,p,(edge-a)/(b-a));
                            CheckEdge(xAxis,edge,xAxis ? mid.z : mid.x);
                            crossings++;
                            if (p.y-previous.y > .012f) uphill++;
                        }
                        Crossing(previous.x,p.x,true); Crossing(previous.z,p.z,false);
                    }
                    previous = p;
                    if (pass == 0 && step == 120) CheckMixedSeams(bound);
                }
                Require(crossings > 12 && uphill > 0, "Patrol did not cross uphill seams");
                Require(baseline ? maxOverlap == 0 : maxOverlap > 0, "Deferred retirement not exercised");
                Require(peak.vertices == lab.Terrain.Peak.vertices && peak.indices == lab.Terrain.Peak.indices &&
                    peak.bytes == lab.Terrain.Peak.bytes, "Peak census mismatch");
                if (pass == 0) streamPeak = peak;
                if (pass == 1) Require(streamPeak.vertices < peak.vertices && streamPeak.indices < peak.indices &&
                    streamPeak.bytes < peak.bytes, "No residency reduction");
                if (pass == 2) Require(streamPeak.vertices == peak.vertices && streamPeak.indices == peak.indices &&
                    streamPeak.bytes == peak.bytes, "Baseline contaminated replay");
                Debug.Log($"[II14] {(baseline ? "All fine" : "Stream")} pass {pass+1}: {reference.Length} samples, {crossings} seams ({uphill} uphill), peak {peak}, max detached-but-live {maxOverlap}.");
            }
            yield return Hysteresis(lab.Terrain);
            Debug.Log("[II14 PLAY] PASS | actual meshes, support, mixed-LOD seams, both hysteresis bands and isolated peaks.");
            SessionState.SetInt(Key+".exit",0);
            EditorApplication.ExitPlaymode();
        }

        static void CheckEdge(bool xAxis, float edge, float along)
        {
            RaycastHit Sample(float d) => xAxis ? Floor(edge+d,along) : Floor(along,edge+d);
            var a = Sample(-.002f); var b = Sample(.002f);
            Require(a.collider != b.collider && Mathf.Abs(a.point.y-b.point.y) < .005f, "Discontinuous adjacent slopes");
        }

        // 在行进途中挑选异级相邻块；每一小段的中点都从两侧投射，而非只测平地或两个角。
        static void CheckMixedSeams(MeshCollider[] colliders)
        {
            var grid = new MeshCollider[PatrolTerrain.Columns,PatrolTerrain.Rows];
            foreach (var c in colliders) grid[Mathf.RoundToInt(c.transform.position.x/8),Mathf.RoundToInt(c.transform.position.z/8)] = c;
            int xs = 0, zs = 0;
            for (int z = 0; z < grid.GetLength(1); z++)
            for (int x = 0; x < grid.GetLength(0); x++)
            {
                var c = grid[x,z];
                if (!c) continue;
                void Pair(MeshCollider other, bool xAxis)
                {
                    if (!other || other.sharedMesh.vertexCount == c.sharedMesh.vertexCount) return;
                    if (xAxis) xs++; else zs++;
                    for (int k = 0; k < 16; k++)
                        CheckEdge(xAxis, ((xAxis ? x : z)+1)*8, (xAxis ? z : x)*8+(k+.5f)*.5f);
                }
                if (x+1 < grid.GetLength(0)) Pair(grid[x+1,z],true);
                if (z+1 < grid.GetLength(1)) Pair(grid[x,z+1],false);
            }
            Require(xs > 0 && zs > 0, "Both orientations of mixed seam required");
            Debug.Log($"[II14] Mixed fine/coarse: {xs} X and {zs} Z seams; {(xs+zs)*16} paired samples.");
        }

        static IEnumerator Hysteresis(PatrolTerrain terrain)
        {
            // 指定 (4,4) 的东边界 x=40，在 z=36 保持不动。读实际 Mesh 身份，而不是策略的枚举值。
            Mesh Probe(float d)
            {
                terrain.Apply(new Vector2(40+d,36),false);
                if (!Physics.Raycast(new Vector3(36,25,36),Vector3.down,out var hit,45,1)) return null;
                return ((MeshCollider)hit.collider).sharedMesh;
            }
            IEnumerator Oscillate(float threshold, Mesh expected)
            {
                int id = expected ? expected.GetInstanceID() : 0;
                for (int i = 0; i < 16; i++)
                {
                    yield return null;
                    var actual = Probe(threshold+(i%2 == 0 ? -.15f : .15f));
                    Require(id == 0 ? !actual : actual && actual.GetInstanceID() == id, "Thrash at "+threshold);
                }
            }
            Require(!Probe(20) && !Probe(15.2f),"Premature load");
            var coarse = Probe(14.8f); Require(coarse && coarse.vertexCount == 85,"No coarse load");
            yield return Oscillate(15,coarse);
            Require(Probe(5.2f) == coarse,"Premature promotion");
            var fine = Probe(4.8f); Require(fine && fine.vertexCount == 289,"No promotion");
            yield return Oscillate(5,fine);
            Require(Probe(6.8f) == fine,"Premature downgrade");
            coarse = Probe(7.2f); Require(coarse && coarse.vertexCount == 85,"No downgrade");
            yield return Oscillate(7,coarse);
            Require(Probe(17.8f) == coarse && !Probe(18.2f),"No unload");
            yield return Oscillate(18,null);
            yield return null;
            Require(!coarse && !fine,"Unbound native meshes survived frame end");
            Debug.Log("[II14] Tile (4,4): off -> coarse -> fine -> coarse -> off; stable identity across 16 oscillation samples per threshold.");
        }
    }
}
