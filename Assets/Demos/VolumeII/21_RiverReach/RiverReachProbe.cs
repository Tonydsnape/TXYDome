#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TXYDome.VolumeII
{
    public sealed class RiverReachProbe : MonoBehaviour
    {
        public const string ScenePath = "Assets/Demos/VolumeII/21_RiverReach/RiverReach.unity";
        public const string Key = "TXYDome.II21.Check";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
#if UNITY_EDITOR
            if (!UnityEditor.SessionState.GetBool(Key,false)) return;
#else
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"-ii21Check") < 0) return;
            Application.runInBackground = true;
#endif
            new GameObject("II21 real scene checks").AddComponent<RiverReachProbe>();
        }
        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;
        static void OnLog(string msg, string trace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Assert || type == LogType.Error) Finish(1);
        }
        static void Finish(int code)
        {
#if UNITY_EDITOR
            UnityEditor.SessionState.SetInt(Key+".exit",code); UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit(code);
#endif
        }
        static void Check(bool ok,string detail)
        {
            if (!ok) throw new InvalidOperationException("[II21] "+detail);
        }
        // 从真实场景的 Renderer / MeshFilter 回读，没有用生成器的待提交缓冲来验证自己。
        static Mesh Bound(string name)
        {
            var filter = GameObject.Find("II21 | valley cross sections/"+name).GetComponent<MeshFilter>();
            var renderer = filter.GetComponent<MeshRenderer>();
            Check(renderer.enabled && renderer.sharedMaterial.shader.isSupported,"Missing rendering: "+name);
            return filter.sharedMesh;
        }
        static float Area(Vector3 a,Vector3 b,Vector3 c) => .5f*Vector3.Cross(b-a,c-a).y;
        static Vector2 XZ(Vector3 p) => new Vector2(p.x,p.z);
        static Vector3[] FlattenMeshes() // 水 + 左右岸；用于无效编辑和复位的逐顶点比对。
        {
            var w = Bound("Water").vertices; var l = Bound("Left bank").vertices; var r = Bound("Right bank").vertices;
            var all = new Vector3[w.Length+l.Length+r.Length];
            w.CopyTo(all,0); l.CopyTo(all,w.Length); r.CopyTo(all,w.Length+l.Length); return all;
        }
        static void Equal(Vector3[] a,Vector3[] b)
        {
            Check(a.Length == b.Length,"Vertex count changed");
            for (int i = 0; i < a.Length; i++) Check((a[i]-b[i]).sqrMagnitude < 1e-9f,"Rollback/reset did not restore vertex "+i);
        }
        static void Geometry(string stage, int station, Vector2 expected, float width)
        {
            var water = Bound("Water"); var verts = water.vertices; var uv = water.uv;
            Check(water.vertexCount == 194 && water.GetIndexCount(0) == 576 && uv.Length == verts.Length,"Water resolution");
            var left = Bound("Left bank").vertices; var right = Bound("Right bank").vertices;
            var north = Bound("North hills").vertices; var south = Bound("South hills").vertices;
            int n = verts.Length/2, cols = north.Length/n;
            int triangles = 0; float minArea = float.MaxValue, minStripArea = float.MaxValue;
            foreach (var name in new[] { "Water","Left bank","Right bank","North hills","South hills" })
            {
                var mesh = Bound(name); var v = mesh.vertices; int[] idx = mesh.triangles;
                for (int i = 0; i < idx.Length; i += 3)
                {
                    int a = idx[i], b = idx[i+1], c = idx[i+2];
                    Check((uint)a < v.Length && (uint)b < v.Length && (uint)c < v.Length,"Index outside "+name);
                    float area = Area(v[a],v[b],v[c]); Check(area > .00001f,"Folded or zero triangle in "+name);
                    minArea = Mathf.Min(minArea,area); triangles++;
                    if (name == "Water" || name.EndsWith("bank")) minStripArea = Mathf.Min(minStripArea,area);
                }
            }
            float distance = 0, uvError = 0, minDot = 1;
            for (int i = 0; i < n; i++)
            {
                var a = verts[2*i]; var b = verts[2*i+1];
                Check(Vector3.Distance(a,left[i*3+2]) < .0001f && Vector3.Distance(b,right[i*3]) < .0001f &&
                    Vector3.Distance(north[(i+1)*cols-1],left[i*3]) < .0001f &&
                    Vector3.Distance(south[i*cols],right[i*3+2]) < .0001f,"Crack at row "+i);
                Vector2 center = XZ((a+b)*.5f);
                if (i == station*RiverChannel.Steps)
                {
                    Check(Vector2.Distance(center,expected) < .001f,"Bound mesh missed dragged station");
                    Check(Mathf.Abs(Vector2.Distance(XZ(a),XZ(b))-width) < .001f,"Bound water width");
                }
                Check(uv[2*i].x == 0 && uv[2*i+1].x == 1 && uv[2*i].y == uv[2*i+1].y,"UV seam");
                if (i > 0)
                {
                    Vector2 prev = XZ((verts[2*i-2]+verts[2*i-1])*.5f);
                    var advance = center-prev; distance += advance.magnitude;
                    var leftward = XZ(a-b).normalized;
                    minDot = Mathf.Min(minDot,Vector2.Dot(advance.normalized,new Vector2(leftward.y,-leftward.x)));
                    Check(uv[2*i].y > uv[2*i-2].y,"UV reversed");
                }
                uvError = Mathf.Max(uvError,Mathf.Abs(uv[2*i].y*4-distance));
            }
            Check(uvError < .0002f && minDot > .97f,"Flow metric/tangent mismatch");
            Debug.Log($"[II21 GEO] {stage}: {triangles} tris; min XZ area all={minArea:F5}, wet+banks={minStripArea:F5} m2; width={width:F1} m; length={distance:F4} m; UV error={uvError:F7} m; min downstream dot={minDot:F5}");
        }
        static int Changed(Vector3[] a,Vector3[] b)
        {
            int changed = 0;
            for (int i = 0; i < a.Length; i++) if ((a[i]-b[i]).sqrMagnitude > .000001f) changed++;
            return changed;
        }
        static Vector3[][] Snapshot() => new[] { Bound("Water").vertices,Bound("Left bank").vertices,Bound("Right bank").vertices };
        static void Compare(string label,Vector3[][] before)
        {
            var now = Snapshot(); int w = Changed(before[0],now[0]), l = Changed(before[1],now[1]), r = Changed(before[2],now[2]);
            Check(w > 0 && l > 0 && r > 0,label+" did not update all three meshes");
            Debug.Log($"[II21 CHANGE] {label}: water/left/right changed vertices={w}/{l}/{r}");
        }
        static IEnumerator Capture(string name)
        {
#if !UNITY_EDITOR
            var args = Environment.GetCommandLineArgs(); int k = Array.IndexOf(args,"-ii21Shots");
            if (k >= 0)
            {
                Check(k+1 < args.Length,"Supply -ii21Shots <directory>");
                Directory.CreateDirectory(args[k+1]);
                yield return new WaitForEndOfFrame();
                var shot = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                shot.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0); shot.Apply();
                File.WriteAllBytes(Path.Combine(args[k+1],name+".png"),shot.EncodeToPNG());
                Destroy(shot);
            }
#endif
            yield break;
        }

        IEnumerator Start()
        {
            yield return null;
            Check(SceneManager.GetActiveScene().path == ScenePath,"Wrong scene");
            var cam = Camera.main; var lab = cam.GetComponent<RiverReachLab>();
            Vector2 p = new Vector2(40,14), moved = new Vector2(41,11);
            Vector2 Pixel(Vector2 v) => cam.WorldToScreenPoint(RiverChannel.World(v,RiverChannel.WaterY(v.x)));
            Geometry("original",3,p,4.5f); var original = FlattenMeshes(); var before = Snapshot();
            yield return Capture("II21-before");
            Check(!lab.BeginDrag(Pixel(Vector2.zero)),"Empty ground selected a point");
            Check(lab.BeginDrag(Pixel(p)) && lab.Selected == 3 && lab.Drag(Pixel(moved)),"Valid pointer drag failed");
            lab.EndDrag(); Check(!lab.Drag(Pixel(p)),"Released pointer continued dragging");
            Compare("drag",before); Geometry("drag",3,moved,4.5f); before = Snapshot();
            for (int i = 0; i < 9; i++) Check(lab.ChangeWidth(.5f),"Valid width rejected");
            Compare("widen",before); Geometry("widen",3,moved,9); var valid = FlattenMeshes();
            yield return Capture("II21-after");
            Check(!lab.ChangeWidth(.5f) && lab.Rejected && lab.Channel.widths[3] == 9,"Unsafe curvature accepted");
            Equal(valid,FlattenMeshes());
            Check(!lab.Move(new Vector2(33,7.5f)) && lab.Rejected && Vector2.Distance(lab.Channel.points[3],moved) < .001f,"Invalid bend committed");
            Equal(valid,FlattenMeshes());
            Check(lab.ChangeWidth(-.5f) && !lab.Rejected,"Valid edit after rejection failed");
            lab.ResetReach(); Equal(original,FlattenMeshes());
            // 每帧一次合法编辑；单独报告 CPU 标记和呈现帧间隔，不把截图编码算作编辑成本。
            using (var recorder = ProfilerRecorder.StartNew(ProfilerCategory.Scripts,"II21.RebuildRiver",64))
            {
                var frames = new double[60];
                for (int i = 0; i < 64; i++)
                {
                    double start = Time.realtimeSinceStartupAsDouble;
                    Check(lab.ChangeWidth((i%2 == 0 ? 1 : -1)*.5f),"Stress edit rejected");
                    yield return null;
                    if (i >= 4) frames[i-4] = (Time.realtimeSinceStartupAsDouble-start)*1000;
                }
                Array.Sort(frames);
                var samples = recorder.ToArray();
                if (samples.Length > 0)
                {
                    Array.Sort(samples,(a,b) => a.Value.CompareTo(b.Value));
                    Debug.Log($"[II21 PROFILE] {samples.Length} edit CPU samples, P95={samples[Mathf.CeilToInt(samples.Length*.95f)-1].Value/1e6:F2} ms; 60 frame intervals P95={frames[56]:F2} ms at {Screen.width}x{Screen.height}");
                }
                else Debug.Log($"[II21 PROFILE] No CPU marker samples from this host; frame interval P95={frames[56]:F2} ms.");
            }
            Equal(original,FlattenMeshes());
            Debug.Log("[II21 PLAY] PASS: actual bound meshes, drag, widen, two rejected folds, recovery and reset.");
            Finish(0);
        }
    }
}
#endif
