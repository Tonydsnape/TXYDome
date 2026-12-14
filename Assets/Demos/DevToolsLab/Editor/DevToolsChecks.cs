using System;
using System.Linq;
using TXYDome.FrameTrace;
using TXYDome.SymbolTiming;
using TXYDome.SymbolTiming.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TXYDome.DevTools.Editor
{
    public static class DevToolsChecks
    {
        const string TraceScene = "Assets/Demos/14_FrameTrace/FrameTrace.unity";
        const string TimingScene = "Assets/Demos/15_SymbolTiming/SymbolTiming.unity";
        static void InScene<T>(string path, Action<T> test) where T : MonoBehaviour
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var lab = scene.GetRootGameObjects().Select(r => r.GetComponent<T>()).Single(r => r != null);
                ToolEvidence.Require(lab.isActiveAndEnabled && lab.GetComponent<Camera>().enabled, "Inactive lab: " + path);
                test(lab);
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }
        [MenuItem("Demo Lab/14 Frame trace/Run scene checks")]
        public static void CheckTrace() => InScene<FrameTraceLab>(TraceScene, ToolEvidence.Trace);
        [MenuItem("Demo Lab/15 Symbol timing/Run scene checks")]
        public static void CheckTiming()
        {
            SurveyGenerator.Check();
            InScene<SymbolTimingLab>(TimingScene, ToolEvidence.Timing);
        }
        public static void RunAll() { CheckTrace(); CheckTiming(); }

        public static void PlayInBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("PlayInBatch requires a separate batch editor.");
            EditorSceneManager.OpenScene(TraceScene);
            SessionState.SetBool(DevToolsPlayProbe.BatchPlayKey, true);
            EditorApplication.EnterPlaymode();
        }

        public static void BuildPlayProbe()
        {
            RunAll();
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-devToolsBuild");
            if (i < 0 || i + 1 >= args.Length) throw new ArgumentException("Supply -devToolsBuild <output.exe>");
            var target = NamedBuildTarget.Standalone;
            var previous = PlayerSettings.GetScriptingBackend(target);
            try
            {
                PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.Mono2x);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { TraceScene, TimingScene }, locationPathName = args[i + 1],
                    target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development,
                    extraScriptingDefines = new[] { "DEV_TOOLS_PROBE" }
                });
                if (report.summary.result != BuildResult.Succeeded) throw new BuildFailedException("Player build: " + report.summary.result);
            }
            finally { PlayerSettings.SetScriptingBackend(target, previous); }
        }
    }
}
