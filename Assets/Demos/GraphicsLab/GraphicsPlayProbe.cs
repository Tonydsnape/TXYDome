#if GRAPHICS_LAB_PROBE
using System;
using System.Collections;
using System.IO;
using TXYDome.AthleteKit;
using TXYDome.Caldera;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TXYDome.GraphicsLab
{
    // 仅批处理验收构建包含此脚本。读回实际渲染像素，不用对象数代替“画面没变”。
    public sealed class GraphicsPlayProbe : MonoBehaviour
    {
        string output;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            // 自动验收的 Player 可能没有窗口焦点；只对探针启用后台推进，不改项目设置。
            Application.runInBackground = true;
            Debug.Log("[GRAPHICS PLAY] Starting on "+SceneManager.GetActiveScene().name);
            var go = new GameObject("Graphics acceptance");
            DontDestroyOnLoad(go);
            go.AddComponent<GraphicsPlayProbe>();
        }
        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;
        void OnLog(string text, string trace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) Application.Quit(1);
        }

        Color32[] Capture(string name)
        {
            var image = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            try
            {
                image.ReadPixels(new Rect(0,0,image.width,image.height),0,0);
                if (output != null) File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());
                return image.GetPixels32();
            }
            finally { Destroy(image); }
        }
        static void Check(bool ok, string detail) { if (!ok) throw new InvalidDataException(detail); }
        static int Compare(Color32[] a, Color32[] b, out int ink)
        {
            // 排除必然变化的模式文字，只比较中间的相机区域，与下方按钮无关。
            int different = 0; ink = 0;
            var background = a[(Screen.height/2)*Screen.width];
            for (int y = Screen.height/5; y < Screen.height*4/5; y++)
            for (int x = 0; x < Screen.width; x++)
            {
                int i = y*Screen.width+x;
                if (!a[i].Equals(background)) ink++;
                if (!a[i].Equals(b[i])) different++;
            }
            return different;
        }

        IEnumerator Start()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args,"-graphicsImages");
            if (at >= 0) output = args[at+1];
            var frame = new WaitForEndOfFrame();
            var kit = Camera.main.GetComponent<AthleteKitLab>();
            yield return null;
            yield return frame;
            var b = Capture("AthleteKit");
            kit.ShowShared(false);
            yield return null;
            yield return frame;
            int difference = Compare(b,Capture("AthleteKit-private"),out int ink);
            // 相交部件的边缘采样可能随不透明物的提交次序不同；数值检查另要求几何完全相同。
            // 允许每万前景像素至多一个不同，同时防止空白对空白“通过”。
            Check(ink > Screen.width*Screen.height/25 && difference*10000L <= ink,$"A/B image: ink={ink}, changed={difference}.");
            Debug.Log($"[GRAPHICS PLAY] PASS AthleteKit | non-background={ink} changed A/B pixels={difference}");

            yield return SceneManager.LoadSceneAsync("CalderaStream");
            var relief = Camera.main.GetComponent<CalderaLab>();
            relief.Restart();
            relief.Step();
            Check(relief.Receiver.Stage == 1 && relief.Receiver.Received == 176,"Manual step missed the first boundary");
            relief.Step();
            Check(relief.Receiver.Stage == 2 && relief.Receiver.Received == 592,"Manual step missed refinement");
            relief.Restart();
            Check(relief.Receiver.Received == 0 && relief.Surface.vertexCount == 0,"Replay kept prior geometry");
            double start = Time.realtimeSinceStartupAsDouble;
            while (relief.Receiver.Stage == 0 && Time.realtimeSinceStartupAsDouble-start < 15) yield return null;
            Check(relief.Receiver.Stage == 1 && relief.Surface.vertexCount == 81,"Base stage not presented.");
            double first = Time.realtimeSinceStartupAsDouble-start;
            yield return frame;
            var coarse = Capture("CalderaStream-base");
            while (!relief.Receiver.Complete && Time.realtimeSinceStartupAsDouble-start < 30) yield return null;
            double full = Time.realtimeSinceStartupAsDouble-start;
            Check(relief.Receiver.Complete && relief.Surface.vertexCount == 4225,"Final stage not presented.");
            yield return frame;
            difference = Compare(coarse,Capture("CalderaStream-final"),out ink);
            Check(ink > Screen.width*Screen.height/25 && difference > Screen.width*Screen.height/100,"Missing progressive geometry.");
            Debug.Log($"[GRAPHICS PLAY] PASS CalderaStream | first/final={first:F3}/{full:F3} s | base non-background={ink} changed pixels={difference}");
            Application.Quit(0);
        }
    }
}
#endif
