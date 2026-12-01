using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TXYDome.AthleteKit;
using TXYDome.Caldera;
using TXYDome.Caldera.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TXYDome.GraphicsLab.Editor
{
    public static class GraphicsSceneChecks
    {
        const string Kit = "Assets/Demos/06_AthleteKit/AthleteKit.unity", Relief = "Assets/Demos/07_CalderaStream/CalderaStream.unity";

        static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException("[Graphics Lab] " + message);
        }
        static void InScene<T>(string path, Action<T> test) where T : MonoBehaviour
        {
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try
            {
                var lab = scene.GetRootGameObjects().Select(r => r.GetComponent<T>()).Single(r => r);
                Check(lab.isActiveAndEnabled && lab.GetComponent<Camera>().enabled,"Missing active lab/camera: "+path);
                test(lab);
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene,true); }
        }

        [MenuItem("Demo Lab/06 Athlete kit/Run scene checks")]
        public static void CheckKit() => InScene<AthleteKitLab>(Kit,lab =>
        {
            Check(lab.ExhibitShader,"Missing exhibit shader.");
            // 读真实场景配置，但把临时资源建在预览场景，不向用户的已打开场景添加对象。
            var scratch = EditorSceneManager.NewPreviewScene();
            try
            {
                using (var a = new AthleteRoster(scratch,lab.ExhibitShader,false))
                using (var b = new AthleteRoster(scratch,lab.ExhibitShader,true))
                {
                    var sa = a.Measure(); var sb = b.Measure();
                    var signatures = new HashSet<(Vector3,Mesh,Color)>();
                    var faces = new HashSet<Mesh>();
                    var kits = new HashSet<Material>();
                    var priorMeshes = new HashSet<Mesh>();
                    var priorMats = new HashSet<Material>();
                    for (int i = 0; i < AthleteRoster.Count; i++)
                    {
                        Transform pa = a.Root.transform.GetChild(i), pb = b.Root.transform.GetChild(i);
                        var aa = pa.GetComponentsInChildren<MeshFilter>(); var bb = pb.GetComponentsInChildren<MeshFilter>();
                        Check(aa.Length == bb.Length && aa.Length > 0,"Part count");
                        foreach (var f in aa)
                            Check(!priorMeshes.Contains(f.sharedMesh) && !priorMats.Contains(f.GetComponent<Renderer>().sharedMaterial),"Baseline shared across athletes");
                        for (int j = 0; j < aa.Length; j++)
                        {
                            Mesh ma = aa[j].sharedMesh, mb = bb[j].sharedMesh;
                            Material ca = aa[j].GetComponent<Renderer>().sharedMaterial, cb = bb[j].GetComponent<Renderer>().sharedMaterial;
                            priorMeshes.Add(ma); priorMats.Add(ca);
                            Check(aa[j].name == bb[j].name && aa[j].transform.localToWorldMatrix == bb[j].transform.localToWorldMatrix,
                                "Part placement: "+aa[j].name);
                            Check(ma.vertices.SequenceEqual(mb.vertices) && ma.normals.SequenceEqual(mb.normals) &&
                                ma.triangles.SequenceEqual(mb.triangles) && ca.color == cb.color && ca.shader == cb.shader, "Part appearance: "+aa[j].name);
                        }
                        Mesh face = pb.Find("Face").GetComponent<MeshFilter>().sharedMesh;
                        var jersey = pb.Find("Jersey");
                        var uniform = jersey.GetComponent<Renderer>().sharedMaterial;
                        faces.Add(face); kits.Add(uniform);
                        signatures.Add((pb.localScale,face,uniform.color));
                        Check(jersey.GetComponent<MeshFilter>().sharedMesh == b.Root.transform.GetChild(0).Find("Jersey").GetComponent<MeshFilter>().sharedMesh,"Jersey not pooled");
                    }
                    Check(faces.Count == 2 && kits.Count == 2 && signatures.Count == AthleteRoster.Count && sa.Meshes > sb.Meshes && sa.Materials > sb.Materials &&
                        sa.Bytes > sb.Bytes && sa.Parts == sb.Parts && sa.Triangles == sb.Triangles, "Pooling/identity invariant");
                    Debug.Log($"[KIT] PASS | athletes={signatures.Count} parts={sb.Parts} tris={sb.Triangles} | meshes={sa.Meshes}/{sb.Meshes} materials={sa.Materials}/{sb.Materials} geometry={sa.Bytes}/{sb.Bytes} B");
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scratch); }
        });

        [MenuItem("Demo Lab/07 Caldera stream/Run scene checks")]
        public static void CheckCaldera() => InScene<CalderaLab>(Relief,lab =>
        {
            Check(lab.Packet,"Missing baked packet.");
            var soup = CalderaSource.TriangleSoup();
            byte[] data = lab.Packet.bytes;
            Check(CalderaSource.Encode(soup,out int unique).SequenceEqual(data),"Rebake differs from scene asset");
            var mesh = new Mesh();
            try
            {
                var rx = new CalderaStream(mesh);
                rx.Push(data,0,CalderaStream.HeaderSize);
                var rows = new List<string>();
                float previous = float.PositiveInfinity;
                while (!rx.Complete)
                {
                    int oldVertices = mesh.vertexCount, oldStage = rx.Stage;
                    rx.Push(data,rx.Received,rx.BytesNeeded-1);
                    Check(mesh.vertexCount == oldVertices && rx.Stage == oldStage,"Partial block changed visible mesh");
                    if (oldStage == 0)
                    {
                        bool truncated = false;
                        try { rx.Finish(); } catch (EndOfStreamException) { truncated = true; }
                        Check(truncated,"Truncated stream reported complete");
                    }
                    rx.Push(data,rx.Received,1);
                    int cells = rx.Cells;
                    Vector3[] v = mesh.vertices; int[] indices = mesh.triangles;
                    Check(indices.Length == 6*cells*cells && v.Length == (cells+1)*(cells+1),"Stage size");
                    // 在原始所有采样点上评价当前可见的三角形面（不是双线性曲面）。
                    // 对两半三角形按重心权重插值；细网格终态再逐角检查源绕序与位置。
                    float error = 0;
                    foreach (var p in soup)
                    {
                        float x = (p.x/CalderaSource.Width+.5f)*cells, z = (p.z/CalderaSource.Width+.5f)*cells;
                        int ix = Mathf.Min((int)x,cells-1), iz = Mathf.Min((int)z,cells-1);
                        float u = x-ix, t = z-iz;
                        int k = (iz*cells+ix)*6 + (u+t <= 1 ? 0 : 3);
                        float h = u+t <= 1 ? v[indices[k]].y*(1-u-t)+v[indices[k+1]].y*t+v[indices[k+2]].y*u :
                            v[indices[k]].y*(1-t)+v[indices[k+1]].y*(1-u)+v[indices[k+2]].y*(u+t-1);
                        error = Mathf.Max(error,Mathf.Abs(h-p.y));
                    }
                    Check(error < previous,"This fixture should improve with each complete block");
                    previous = error;
                    rows.Add($"{rx.Received} B:{indices.Length/3} tris:{error:F7} m");
                }
                rx.Finish();
                var final = mesh.vertices; var topology = mesh.triangles;
                float limit = CalderaSource.Ceiling/(2*65535)+1e-6f;
                Check(unique == final.Length && rx.Received == data.Length && topology.Length == soup.Length, "Final counts");
                for (int i = 0; i < soup.Length; i++)
                    Check((final[topology[i]]-soup[i]).magnitude <= limit, "Final triangle corner " + i);
                Debug.Log($"[CAL1] PASS | soup={soup.Length*12} B indexed(float3/u16)={unique*12+topology.Length*2} B packet={data.Length} B unique={unique} corners={soup.Length} | "+string.Join(" -> ",rows));
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        });

        public static void RunAll() { CheckKit(); CheckCaldera(); }

        public static void BuildPlayProbe()
        {
            RunAll();
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args,"-graphicsBuild");
            if (i < 0 || i+1 >= args.Length) throw new ArgumentException("Supply -graphicsBuild <output.exe>.");
            var group = UnityEditor.Build.NamedBuildTarget.Standalone;
            var previous = PlayerSettings.GetScriptingBackend(group);
            try
            {
                PlayerSettings.SetScriptingBackend(group,ScriptingImplementation.Mono2x);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] {Kit,Relief}, target = BuildTarget.StandaloneWindows64, locationPathName = args[i+1],
                    extraScriptingDefines = new[] {"GRAPHICS_LAB_PROBE"}
                });
                Check(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded,"Player build: "+report.summary.result);
            }
            finally { PlayerSettings.SetScriptingBackend(group,previous); }
        }
    }
}
