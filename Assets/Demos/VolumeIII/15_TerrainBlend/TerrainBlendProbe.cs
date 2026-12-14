#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using TXYDome.VolumeII;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.SceneManagement;

namespace TXYDome.VolumeIII.TerrainBlend
{
    public sealed class TerrainBlendProbe : MonoBehaviour
    {
        public const string Key = "TXYDome.III15.Check";
        public const string ScenePath = "Assets/Demos/VolumeIII/15_TerrainBlend/TerrainBlend.unity";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
#if UNITY_EDITOR
            if (!UnityEditor.SessionState.GetBool(Key,false)) return;
#else
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"-iii15Check") < 0) return;
            Application.runInBackground = true;
#endif
            new GameObject("III15 / texture and camera check").AddComponent<TerrainBlendProbe>();
        }
        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;
        static void OnLog(string message, string trace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception) Finish(1);
        }
        static void Finish(int code)
        {
#if UNITY_EDITOR
            UnityEditor.SessionState.SetInt(Key+".exit",code);
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit(code);
#endif
        }
        static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("[III15] "+message);
        }

        static Texture2D Bound(Material material, string name)
        {
            var t = material.GetTexture(name) as Texture2D;
            Require(t && t.isReadable, "Missing readable "+name);
            Debug.Log($"[III15 MAP] {name} {t.width}x{t.height} {t.graphicsFormat} mips={t.mipmapCount} bytes={t.GetRawTextureData<byte>().Length} filter={t.filterMode}");
            return t;
        }
        static Vector3[] Inspect(Material material)
        {
            var full = Bound(material,"_Weights"); var ids = Bound(material,"_Pairs");
            Require(full.width == 384 && full.height == 256 && full.mipmapCount == 1 &&
                full.graphicsFormat == GraphicsFormat.R8G8_UNorm && full.filterMode == FilterMode.Bilinear &&
                full.wrapMode == TextureWrapMode.Clamp && ids.width == full.width && ids.height == full.height &&
                ids.mipmapCount == 1 && ids.graphicsFormat == GraphicsFormat.R8_UNorm &&
                ids.filterMode == FilterMode.Point && ids.wrapMode == TextureWrapMode.Clamp,"Unexpected control texture.");
            var grass = Bound(material,"_Grass"); var rock = Bound(material,"_Rock"); var mud = Bound(material,"_Mud");
            Require(grass != rock && grass != mud && rock != mud,"Shared layers not distinct.");
            var rg = full.GetRawTextureData<byte>(); var packed = ids.GetRawTextureData<byte>();
            Require(rg.Length == 196608 && packed.Length == 98304,"Control payload changed.");
            var delta = new Vector3[packed.Length];
            int triple = 0, pairs = 0;
            for (int i=0; i<packed.Length; i++)
            {
                var w = new Vector3(rg[2*i],rg[2*i+1],255-rg[2*i]-rg[2*i+1])/255f;
                int pair = packed[i] >> 6;
                float t = (packed[i]&63)/63f;
                Require(pair < 3 && w.z >= 0 && w[2-pair] == Mathf.Min(w.x,Mathf.Min(w.y,w.z)),"Invalid top two.");
                var b = pair == 0 ? new Vector3(1-t,t,0) : pair == 1 ? new Vector3(1-t,0,t) : new Vector3(0,1-t,t);
                int second = pair == 0 ? 1 : 2;
                Require(Mathf.Abs(w[second]/(1-w[2-pair])-t) <= .5f/63+.000001f,"ID ratio error.");
                delta[i] = w-b;
                if (w[2-pair] > 0) triple++;
                pairs |= 1<<pair;
            }
            Require(triple > 0 && pairs == 7,"Missing transitions.");
            Debug.Log($"[III15 MAP] all three > 0: {triple}/{packed.Length}; both controls={rg.Length+packed.Length} B");
            return delta;
        }

        static Color32[] Render(Camera eye)
        {
            int w = eye.pixelWidth, h = eye.pixelHeight;
            var rt = RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
            var image = new Texture2D(w,h,TextureFormat.RGBA32,false);
            var old = RenderTexture.active; var target = eye.targetTexture;
            try
            {
                eye.targetTexture = rt; eye.Render(); RenderTexture.active = rt;
                image.ReadPixels(new Rect(0,0,w,h),0,0,false);
                return image.GetPixels32();
            }
            finally
            {
                eye.targetTexture = target; RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(rt); Destroy(image);
            }
        }

        // 由屏幕像素中心反投影到实际地块，用绑定纹理的原始字节独立计算误差。
        // 先插值带符号的差值，最后才取绝对值；反过来会把相邻纹素抵消的误差算大。
        static float Heat(Vector3[] delta, Vector3 p)
        {
            float x = p.x*4-.5f, z = p.z*4-.5f;
            int i = (int)x + 384*(int)z;
            var d = Vector3.Lerp(Vector3.Lerp(delta[i],delta[i+1],x-(int)x),
                Vector3.Lerp(delta[i+384],delta[i+385],x-(int)x),z-(int)z);
            return Mathf.Clamp01(3*Mathf.Max(Mathf.Abs(d.x),Mathf.Max(Mathf.Abs(d.y),Mathf.Abs(d.z))));
        }
        static void Compare(Camera eye, int step, Color32[] a, Color32[] b, Color32[] error, Vector3[] delta)
        {
            int w = eye.pixelWidth, h = eye.pixelHeight, n = 0, left = 0, right = 0;
            float sum = 0, max = 0, residual = 0;
            var p = MeshResidencyLab.Route(step);
            for (int y=-12;y<=12;y++)
            for (int x=-12;x<=12;x++)
            {
                int u = w/2 + Mathf.RoundToInt(x*h/160f), v = h/2 + Mathf.RoundToInt(y*h/160f);
                var ray = eye.ScreenPointToRay(new Vector3(u+.5f,v+.5f,0));
                Require(Physics.Raycast(ray,out var hit,80),"Open seam under camera.");
                if (hit.point.x < p.x) left++; else right++;
                if (x==0 && y==0) Require(Vector2.Distance(new Vector2(hit.point.x,hit.point.z),p)<.06f,"Off route.");
                int j = v*w+u;
                float diff = (Mathf.Abs(a[j].r-b[j].r)+Mathf.Abs(a[j].g-b[j].g)+Mathf.Abs(a[j].b-b[j].b))/3f;
                sum += diff; max = Mathf.Max(max,diff); n++;
                float expected = Mathf.Lerp(.047f,1,Heat(delta,hit.point));
                if (QualitySettings.activeColorSpace == ColorSpace.Linear) expected = Mathf.LinearToGammaSpace(expected);
                residual = Mathf.Max(residual,Mathf.Abs(error[j].r/255f-expected));
            }
            Debug.Log($"[III15 CAMERA] {w}x{h} {SystemInfo.graphicsDeviceType} step={step}, samples={n}, RGB MAE={sum/n:F4}/255, peak={max:F4}/255, heat max residual={residual:F5}, left/right={left}/{right}");
            Require(left>200 && right>200 && residual<.025f,"Heat mismatch across terrain blocks.");
            Require(step == TerrainBlendLab.Bank ? sum/n < 1.5f : sum/n > 3f,"Unexpected visible difference.");
        }
        static IEnumerator Shot(string name)
        {
#if !UNITY_EDITOR
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args,"-iii15Shots");
            if (i >= 0)
            {
                Require(i+1<args.Length,"Supply -iii15Shots <directory>.");
                Directory.CreateDirectory(args[i+1]);
                for (int frame=0;frame<5;frame++) yield return new WaitForEndOfFrame();
                var image = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
                File.WriteAllBytes(Path.Combine(args[i+1],name+".png"),image.EncodeToPNG());
                Destroy(image);
            }
#endif
            yield break;
        }
        IEnumerator Start()
        {
            yield return null;
            var eye = Camera.main;
            Require(SceneManager.GetActiveScene().path == ScenePath && eye && eye.GetComponent<TerrainBlendLab>(),"Wrong scene.");
            var lab = eye.GetComponent<TerrainBlendLab>();
            var delta = Inspect(lab.Ground);
            foreach (int step in new[] { TerrainBlendLab.Bank,TerrainBlendLab.Fork })
            {
                lab.Jump(step);
                string prefix = step == TerrainBlendLab.Bank ? "15-bank-" : "15-fork-";
                var pose = eye.worldToCameraMatrix;
                lab.Select(TerrainBlendLab.Mode.Weights); var a = Render(eye); yield return Shot(prefix+"weights");
                lab.Select(TerrainBlendLab.Mode.Pair); var b = Render(eye); yield return Shot(prefix+"id");
                lab.Select(TerrainBlendLab.Mode.Error); var error = Render(eye); yield return Shot(prefix+"error");
                Require(lab.Paused && lab.Step == step && eye.worldToCameraMatrix == pose,"Camera moved.");
                Compare(eye,step,a,b,error,delta);
            }
            // 无 Game View 的批处理帧可能极短。锁定验收步长，正常演示与后面的性能采样仍走真实时间。
            float previous = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = 1f/24;
                yield return null;
                lab.Select(TerrainBlendLab.Mode.Pair); lab.Jump(0); lab.Toggle();
                for (int i=1;i<=MeshResidencyLab.LastStep;i++)
                {
                    yield return null;
                    Require(lab.Step == i,"Patrol drift at "+i+"; got "+lab.Step);
                }
                Require(lab.Paused,"Patrol should stop at the end.");
                lab.Toggle();
                yield return null;
                lab.Toggle();
                var paused = eye.worldToCameraMatrix;
                yield return null;
                Require(lab.Step == 1 && lab.Paused && paused == eye.worldToCameraMatrix,"Restart/pause failed.");
            }
            finally { Time.captureDeltaTime = previous; }
#if !UNITY_EDITOR
            lab.Toggle();
            int sync = QualitySettings.vSyncCount; QualitySettings.vSyncCount = 0;
            using (var recorder = ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread",90))
            {
                var ms = new double[90]; double last = Time.realtimeSinceStartupAsDouble;
                for (int i=0;i<ms.Length;i++)
                {
                    yield return null;
                    double now = Time.realtimeSinceStartupAsDouble; ms[i]=(now-last)*1000; last=now;
                }
                Array.Sort(ms);
                Debug.Log($"[III15 FRAME] ID patrol P50={ms[44]:F2} ms P95={ms[85]:F2} ms samples={recorder.Count} {SystemInfo.graphicsDeviceName}");
            }
            QualitySettings.vSyncCount = sync;
#endif
            Debug.Log("[III15 PLAY] PASS"); Finish(0);
        }
    }
}
#endif
