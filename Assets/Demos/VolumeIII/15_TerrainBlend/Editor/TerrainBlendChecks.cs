using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TXYDome.VolumeIII.TerrainBlend.Editor
{
    [InitializeOnLoad]
    public static class TerrainBlendChecks
    {
        const string Key = TerrainBlendProbe.Key;

        static TerrainBlendChecks()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Key,false)) return;
                string path = SessionState.GetString(Key+".previous","");
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
                int code = SessionState.GetInt(Key+".exit",1);
                SessionState.EraseBool(Key); SessionState.EraseString(Key+".previous"); SessionState.EraseInt(Key+".exit");
                if (Application.isBatchMode) EditorApplication.Exit(code);
            };
        }

        [MenuItem("Demo Lab/Volume III/15 - Check terrain blend in Play Mode")]
        public static void Play()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run from Edit Mode.");
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(TerrainBlendProbe.ScenePath);
            if (!scene || EditorBuildSettings.scenes.Count(s => s.enabled && s.path == TerrainBlendProbe.ScenePath) != 1)
                throw new InvalidOperationException("Expected one enabled III15 scene.");
            SessionState.SetString(Key+".previous",AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(Key,true); SessionState.SetInt(Key+".exit",1);
            EditorSceneManager.playModeStartScene = scene;
            EditorApplication.EnterPlaymode();
        }

        public static void Build()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args,"-iii15Build");
            if (i < 0 || i+1 == args.Length) throw new ArgumentException("Supply -iii15Build <output.exe>");
            var target = NamedBuildTarget.Standalone;
            var original = PlayerSettings.GetScriptingBackend(target);
            try
            {
                PlayerSettings.SetScriptingBackend(target,ScriptingImplementation.Mono2x);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { TerrainBlendProbe.ScenePath }, target = BuildTarget.StandaloneWindows64,
                    locationPathName = args[i+1], options = BuildOptions.Development });
                if (report.summary.result != BuildResult.Succeeded) throw new BuildFailedException("III15: "+report.summary.result);
            }
            finally { PlayerSettings.SetScriptingBackend(target,original); }
        }
    }
}
