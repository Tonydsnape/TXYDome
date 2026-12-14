#if UNITY_EDITOR || DEV_TOOLS_PROBE
using System;
using System.Collections;
using System.IO;
using TXYDome.FrameTrace;
using TXYDome.SymbolTiming;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TXYDome.DevTools
{
    // 只在批处理明确要求或专用 Player 中启动；不能干预手动打开的编辑器。
    public sealed class DevToolsPlayProbe : MonoBehaviour
    {
#if UNITY_EDITOR
        public const string BatchPlayKey = "TXYDome.DevTools.BatchPlay";
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
#if UNITY_EDITOR
            if (!Application.isBatchMode || !UnityEditor.SessionState.GetBool(BatchPlayKey, false)) return;
#endif
            var go = new GameObject("Dev tools acceptance"); DontDestroyOnLoad(go); go.AddComponent<DevToolsPlayProbe>();
        }
        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;
        static void OnLog(string text, string trace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) Finish(1);
        }
        static void Finish(int code)
        {
#if UNITY_EDITOR
            UnityEditor.SessionState.EraseBool(BatchPlayKey);
            UnityEditor.EditorApplication.Exit(code);
#else
            Application.Quit(code);
#endif
        }
#if !UNITY_EDITOR
        static void CheckScreen(string scene)
        {
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            try
            {
                tex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
                var pixels = tex.GetPixels32(); int gold = 0, mint = 0;
                foreach (var c in pixels)
                {
                    if (c.r > 205 && c.g > 130 && c.b < 145) gold++;
                    if (c.g > 175 && c.b > 145 && c.r < 145) mint++;
                }
                ToolEvidence.Require(gold > 50 && mint > 50, "Missing timeline/rank bars: " + scene);
                string[] args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-devToolsImages");
                if (i >= 0) File.WriteAllBytes(Path.Combine(args[i + 1], scene + ".png"), tex.EncodeToPNG());
            }
            finally { Destroy(tex); }
        }
#endif

        IEnumerator Start()
        {
            Application.runInBackground = true;
            var trace = Camera.main.GetComponent<FrameTraceLab>();
            ToolEvidence.Require(trace.Diff.First.HasValue && trace.Frame == trace.FaultFrame, "Trace did not start.");
            ToolEvidence.Trace(trace);
            yield return null;
#if !UNITY_EDITOR
            var end = new WaitForEndOfFrame();
            yield return end; CheckScreen("FrameTrace");
#endif
            yield return SceneManager.LoadSceneAsync("SymbolTiming");
            var timing = Camera.main.GetComponent<SymbolTimingLab>();
            ToolEvidence.Require(timing.Batch.Terrain && timing.Batch.Ranking[0].Calls == SurveyBatch.Pings, "Survey did not start.");
            ToolEvidence.Timing(timing);
            yield return null;
#if !UNITY_EDITOR
            yield return end; CheckScreen("SymbolTiming");
            // 单独测压力场景：每渲染帧主动重跑测量和直调基线。普通场景仅按键时重跑。
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            using (var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 256))
            {
                for (int i = 0; i < 125; i++) { timing.Record((i & 1) == 0); yield return null; }
                if (main.Valid && main.Count > 0)
                {
                    var samples = main.ToArray(); long sum = 0;
                    foreach (var sample in samples) sum += sample.Value;
                    Debug.Log($"[DEV TOOLS PROFILE] main thread mean {sum / (1e6 * samples.Length):F3} ms ({samples.Length} frames)");
                }
            }
            Debug.Log("[DEV TOOLS PLAY] PASS | both scenes rendered and exercised.");
#else
            Debug.Log("[DEV TOOLS PLAY] PASS | both scenes exercised in Editor Play mode.");
#endif
            Finish(0);
        }
    }
}
#endif
