#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TXYDome.VolumeIII.LightmapSeams
{
    public sealed class LightmapSeamProbe : MonoBehaviour
    {
        public const string ScenePath = "Assets/Demos/VolumeIII/12_LightmapSeams/LightmapSeams.unity";
        public const string Key = "TXYDome.III12.Check";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
#if UNITY_EDITOR
            if (!UnityEditor.SessionState.GetBool(Key,false)) return;
#else
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"-iii12Check") < 0) return;
            Application.runInBackground = true;
#endif
            new GameObject("III12 / GPU readback probe").AddComponent<LightmapSeamProbe>();
        }
        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;
        static void OnLog(string message,string trace,LogType type)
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
        static void Require(bool ok,string detail)
        {
            if (!ok) throw new InvalidOperationException("[III12] "+detail);
        }
        struct Surface { internal float seam, shadow; }
        static Surface Inspect(Camera eye, Vector3 center)
        {
            // 独立于 UV 配对表：在实际地板的世界坐标上，从同一相机投影到最终像素再读亮度。
            int w = eye.pixelWidth, h = eye.pixelHeight;
            var rt = RenderTexture.GetTemporary(w,h,16,RenderTextureFormat.ARGB32);
            var sample = new Texture2D(w,h,TextureFormat.RGBA32,false);
            var old = RenderTexture.active; var oldTarget = eye.targetTexture;
            try
            {
                eye.targetTexture = rt; eye.Render(); RenderTexture.active = rt;
                sample.ReadPixels(new Rect(0,0,w,h),0,0,false);
                var pixels = sample.GetPixels32();
                float Y(float x,float z)
                {
                    var p = eye.WorldToViewportPoint(center+new Vector3(x,0,z));
                    Require(p.x > 0 && p.x < 1 && p.y > 0 && p.y < 1,"Floor outside viewport.");
                    return AtlasReadings.Luma(pixels[(int)(p.y*h)*w+(int)(p.x*w)]);
                }
                var r = new Surface();
                for (int j = 0; j < 31; j++)
                {
                    float z = -.9f + 1.8f*j/30;
                    r.seam += Mathf.Abs(Y(-.018f,z)-Y(.018f,z));
                    r.shadow += Mathf.Abs(Y(1.06f,z)-Y(1.15f,z));
                }
                r.seam /= 31; r.shadow /= 31; return r;
            }
            finally
            {
                eye.targetTexture = oldTarget; RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(rt); Destroy(sample);
            }
        }
        static IEnumerator Shot(string name)
        {
#if !UNITY_EDITOR
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args,"-iii12Shots");
            if (i >= 0)
            {
                Require(i+1 < args.Length,"Supply -iii12Shots <directory>.");
                Directory.CreateDirectory(args[i+1]);
                // 不抓布局切换的第一帧；等新面板的动态字形图集完成重绘。
                for (int frame = 0; frame < 5; frame++) yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                var image = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
                File.WriteAllBytes(Path.Combine(args[i+1],name+".png"),image.EncodeToPNG()); Destroy(image);
            }
#endif
            yield break;
        }
        IEnumerator Start()
        {
            yield return null;
            Require(SceneManager.GetActiveScene().path == ScenePath,"Wrong scene.");
            var eye = Camera.main;
            Require(eye && eye.TryGetComponent<LightmapSeamLab>(out _),"Missing enabled lab/camera.");
            var lab = eye.GetComponent<LightmapSeamLab>(); var m = lab.Readings;
            // 独立判据取自夹具布局，不调用拓扑匹配器：拒绝次序颠倒、重复或漏掉端点。
            var expected = new HashSet<(Vector2Int,Vector2Int)>();
            for (int v=0; v<=FloorFixture.Along; v++)
                expected.Add((FloorFixture.Pixel(0,FloorFixture.Across,v), FloorFixture.Pixel(1,0,v)));
            foreach (var p in lab.Pairs)
                Require(expected.Remove((p.a,p.b)) || expected.Remove((p.b,p.a)), "Mispaired physical edge texels.");
            Require(expected.Count == 0, "Incomplete seam coverage.");
            Debug.Log($"[III12 ATLAS] pairs={lab.Pairs.Length}; seam={m.seamBefore:F5}->{m.seamAfter:F5}; max midpoint error={m.maxMidpointError:F5}; shadow={m.shadowBefore:F5}->{m.shadowAfter:F5}; band changed={m.bandChanged}; outside changed={m.outsideChanged}/{m.outside}");
            Require(m.seamBefore > .22f && m.seamAfter < .004f, "Original jump absent or GPU repair ineffective.");
            Require(m.maxMidpointError <= .5f/255 + .00001f, "Seam darkened or brightened instead of meeting at the mean.");
            Require(m.shadowBefore > .20f && m.shadowBefore == m.shadowAfter, "Real shadow blurred.");
            Require(m.bandChanged > 700 && m.outsideChanged == 0 &&
                m.outside == FloorFixture.Size*FloorFixture.Size - 2*lab.Pairs.Length*SeamTopology.Band, "Unexpected write footprint.");

            var panels = lab.GetComponentsInChildren<MeshRenderer>();
            Require(panels.Length == 2 && lab.Current == LightmapSeamLab.Mode.Compare, "Missing comparison.");
            var right = panels[0] == lab.Left ? panels[1] : panels[0];
            var center = lab.Left.transform.position;
            var leftPair = Inspect(eye,center); var rightPair = Inspect(eye,right.transform.position);
            Require(leftPair.seam > .11f && rightPair.seam < .035f && rightPair.shadow > .10f,"Comparison surfaces not visible or switched.");
            yield return Shot("12-compare");
            lab.ToggleGuides();
            lab.Select(LightmapSeamLab.Mode.Source); var a = Inspect(eye,center); yield return Shot("12-before");
            lab.Select(LightmapSeamLab.Mode.Repaired); var b = Inspect(eye,center); yield return Shot("12-after");
            Debug.Log($"[III12 CAMERA] same 31 world positions: seam={a.seam:F5}->{b.seam:F5}; shadow={a.shadow:F5}->{b.shadow:F5}; {Screen.width}x{Screen.height} {SystemInfo.graphicsDeviceType}");
            Require(a.seam == leftPair.seam && a.seam > .11f && b.seam < a.seam*.18f &&
                a.shadow > .10f && a.shadow == b.shadow, "Same-camera surface check failed.");
            lab.ToggleGuides(); lab.Select(LightmapSeamLab.Mode.Compare);
#if !UNITY_EDITOR
            int vsync = QualitySettings.vSyncCount; QualitySettings.vSyncCount = 0;
            using (var frames = ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread",90))
            {
                for (int i=0;i<30;i++) yield return null;
                var ms = new double[90]; double last = Time.realtimeSinceStartupAsDouble;
                for (int i=0;i<ms.Length;i++)
                {
                    yield return null;
                    double now = Time.realtimeSinceStartupAsDouble; ms[i]=(now-last)*1000; last=now;
                }
                Array.Sort(ms);
                Debug.Log($"[III12 FRAME] compare, 90 frames; P50={ms[44]:F2} ms; P95={ms[85]:F2} ms; profiler main-thread samples={frames.Count}; {SystemInfo.graphicsDeviceName}");
            }
            QualitySettings.vSyncCount = vsync;
#endif
            Debug.Log("[III12 PLAY] PASS"); Finish(0);
        }
    }
}
#endif
