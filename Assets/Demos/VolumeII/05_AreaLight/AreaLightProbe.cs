#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TXYDome.VolumeII
{
    public sealed class AreaLightProbe : MonoBehaviour
    {
        public const string ScenePath = "Assets/Demos/VolumeII/05_AreaLight/AreaLight.unity";
        public const string Key = "TXYDome.II05.Check";
        const int W = 960, H = 480;
        Camera view;
        RenderTexture target;
        Texture2D texture;
        struct Reading { public float peak, deck; public int width, height; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
#if UNITY_EDITOR
            if (!UnityEditor.SessionState.GetBool(Key,false)) return;
#else
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"-ii05Check")<0) return;
            Application.runInBackground = true;
#endif
            new GameObject("II05 receiver probe").AddComponent<AreaLightProbe>();
        }
        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;
        static void OnLog(string message,string trace,LogType type)
        {
            if (type==LogType.Error || type==LogType.Exception || type==LogType.Assert) Finish(1);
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
        static void Require(bool ok,string detail)
        {
            if (!ok) throw new InvalidOperationException("[II05] "+detail);
        }

        Color32[] Capture()
        {
            var old = RenderTexture.active;
            try
            {
                view.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0,0,W,H),0,0,false);
                return texture.GetPixels32();
            }
            finally { RenderTexture.active = old; }
        }
        static float Brightness(Color32 p) => .2126f*p.r + .7152f*p.g + .0722f*p.b;
        Vector2 Pixel(Vector3 point)
        {
            var p = view.WorldToViewportPoint(point);
            return new Vector2(p.x*W,p.y*H);
        }
        Reading Measure(Color32[] pixels,float sphereX)
        {
            // 仅看球内圆盘，不看可见灯板、铭牌或轮廓。90% 各自峰值给出高亮区的实际像素包围盒。
            Vector2 c = Pixel(new Vector3(sphereX,1,-.2f));
            float radius = H*.80f/(2*view.orthographicSize);
            var m = new Reading();
            int x0 = W, x1 = -1, y0 = H, y1 = -1;
            for (int pass=0; pass<2; pass++)
                for (int y=(int)(c.y-radius); y<=c.y+radius; y++)
                    for (int x=(int)(c.x-radius); x<=c.x+radius; x++)
                    {
                        if ((new Vector2(x+.5f,y+.5f)-c).sqrMagnitude>radius*radius) continue;
                        float value = Brightness(pixels[y*W+x]);
                        if (pass==0) m.peak = Mathf.Max(value,m.peak);
                        else if (value >= .9f*m.peak)
                        {
                            x0 = Mathf.Min(x0,x); x1 = Mathf.Max(x1,x);
                            y0 = Mathf.Min(y0,y); y1 = Mathf.Max(y1,y);
                        }
                    }
            m.width = x1-x0+1; m.height = y1-y0+1;
            Vector2 deck = Pixel(new Vector3(0,0,-2.16f));
            for (int dy=-3; dy<=3; dy++)
                for (int dx=-3; dx<=3; dx++)
                    m.deck += Brightness(pixels[((int)deck.y+dy)*W+(int)deck.x+dx]);
            m.deck /= 49;
            return m;
        }
        Reading Read(string label,Color32[] pixels)
        {
            var m = Measure(pixels,0); var rough = Measure(pixels,2.22f);
            Debug.Log($"[II05 PIXELS] {label}: B peak={m.peak:F2}, 90% box={m.width}x{m.height}; C peak={rough.peak:F2}, box={rough.width}x{rough.height}; matte deck={m.deck:F2}");
            return m;
        }
        static IEnumerator Screenshot(string name)
        {
#if !UNITY_EDITOR
            var args = Environment.GetCommandLineArgs(); int k = Array.IndexOf(args,"-ii05Shots");
            if (k>=0)
            {
                Require(k+1<args.Length,"Supply -ii05Shots <directory>");
                Directory.CreateDirectory(args[k+1]);
                yield return new WaitForEndOfFrame();
                var shot = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                shot.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
                File.WriteAllBytes(Path.Combine(args[k+1],name+".png"),shot.EncodeToPNG());
                Destroy(shot);
            }
#endif
            yield break;
        }
        IEnumerator Start()
        {
            yield return null;
            Require(SceneManager.GetActiveScene().path==ScenePath,"Not the II05 scene");
            var cam = Camera.main;
            var lab = cam.GetComponent<AreaLightLab>();
            // 复制正在 Play 的相机姿态，固定测量分辨率，避免 Game 窗口尺寸和 IMGUI 文字污染测量。
            view = gameObject.AddComponent<Camera>(); view.CopyFrom(cam); view.enabled = false;
            view.transform.SetPositionAndRotation(cam.transform.position,cam.transform.rotation);
            target = new RenderTexture(W,H,24,RenderTextureFormat.ARGB32);
            view.targetTexture = target; view.rect = new Rect(0,0,1,1); view.aspect = (float)W/H;
            view.orthographicSize = 2.77f;
            texture = new Texture2D(W,H,TextureFormat.RGBA32,false);
            var initial = Capture();
            lab.Select(false); var pointPixels = Capture(); var p = Read("point",pointPixels);
            yield return Screenshot("II05-point");
            lab.Select(true); lab.Resize(-3); var s = Read("rect 0.8 x 0.2",Capture());
            lab.Resize(5); var widePixels = Capture(); var w = Read("rect 4.8 x 1.2",widePixels);
            yield return Screenshot("II05-wide");
            var rough = Measure(pointPixels,2.22f);
            Require(p.peak>160 && rough.width>p.width && rough.peak<p.peak,"Expected a broader, dimmer highlight on C than on B");
            Require(p.width<s.width && s.width+8<w.width && w.width>2*w.height,"Wider emitter did not stretch the highlight");
            Require(p.peak>s.peak && s.peak>w.peak+4,"Peak did not fall as fixed power spread over the rectangle");
            Require(p.deck>s.deck-.5f && s.deck>w.deck+1 && w.deck>12,"Matte deck did not respond to emitter size");
            lab.ResetBench(); var reset = Capture();
            for (int i=0; i<reset.Length; i++)
            {
                var a = initial[i]; var b = reset[i];
                if (a.r!=b.r || a.g!=b.g || a.b!=b.b || a.a!=b.a)
                    throw new InvalidOperationException("[II05] Reset changed camera pixel "+i);
            }
#if !UNITY_EDITOR
            // 只在复验进程中临时解除垂直同步；不把 GPU 回读、截图编码或初次编译混进稳态帧间隔。
            int vsync = QualitySettings.vSyncCount; QualitySettings.vSyncCount = 0;
            lab.Resize(2);
            using (var recorder = ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread",90))
            {
                for (int i=0;i<30;i++) yield return null;
                var times = new double[90]; double last = Time.realtimeSinceStartupAsDouble;
                for (int i=0;i<times.Length;i++)
                {
                    yield return null;
                    double now = Time.realtimeSinceStartupAsDouble; times[i]=(now-last)*1000; last=now;
                }
                Array.Sort(times);
                Debug.Log($"[II05 FRAME] wide at {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}: P50={times[44]:F2} ms, P95={times[85]:F2} ms over 90 frames; profiler main-thread samples={recorder.Count}.");
            }
            QualitySettings.vSyncCount = vsync;
#endif
            Debug.Log("[II05 PLAY] PASS: receiver pixels, emitter sizes, roughness, matte deck and exact reset.");
            Finish(0);
        }
        void OnDestroy()
        {
            if (view) view.targetTexture = null;
            if (target) { target.Release(); Destroy(target); }
            if (texture) Destroy(texture);
        }
    }
}
#endif
