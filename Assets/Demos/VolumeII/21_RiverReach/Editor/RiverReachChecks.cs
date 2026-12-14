using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TXYDome.VolumeII.Editor
{
    [InitializeOnLoad]
    public static class RiverReachChecks
    {
        const string Key = RiverReachProbe.Key;
        static RiverReachChecks()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Key,false)) return;
                string previous = SessionState.GetString(Key+".previous","");
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(previous) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
                SessionState.EraseBool(Key);
                if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(Key+".exit",1));
            };
        }

        [MenuItem("Demo Lab/Volume II/21 - Check river geometry in Play Mode")]
        public static void Play()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Start outside Play Mode.");
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(RiverReachProbe.ScenePath);
            if (!scene || EditorBuildSettings.scenes.Count(s => s.enabled && s.path == RiverReachProbe.ScenePath) != 1)
                throw new InvalidOperationException("Missing enabled II21 scene.");
            SessionState.SetString(Key+".previous", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(Key,true); SessionState.SetInt(Key+".exit",1);
            EditorSceneManager.playModeStartScene = scene;
            EditorApplication.EnterPlaymode();
        }

        public static void Build()
        {
            string[] args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args,"-ii21Build");
            if (i < 0 || i+1 >= args.Length) throw new ArgumentException("Supply -ii21Build <output.exe>");
            var target = NamedBuildTarget.Standalone;
            var previous = PlayerSettings.GetScriptingBackend(target);
            try
            {
                PlayerSettings.SetScriptingBackend(target,ScriptingImplementation.Mono2x);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { RiverReachProbe.ScenePath }, target = BuildTarget.StandaloneWindows64,
                    locationPathName = args[i+1], options = BuildOptions.Development
                });
                if (report.summary.result != BuildResult.Succeeded) throw new BuildFailedException("Player: "+report.summary.result);
            }
            finally { PlayerSettings.SetScriptingBackend(target,previous); }
        }
    }
}
