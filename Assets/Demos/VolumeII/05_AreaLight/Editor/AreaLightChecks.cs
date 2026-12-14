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
    public static class AreaLightChecks
    {
        const string Key = AreaLightProbe.Key;
        static AreaLightChecks()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state!=PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Key,false)) return;
                string prev = SessionState.GetString(Key+".previous","");
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(prev) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(prev);
                SessionState.EraseBool(Key);
                if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(Key+".exit",1));
            };
        }
        [MenuItem("Demo Lab/Volume II/05 - Check area light receiver pixels in Play Mode")]
        public static void Play()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Start outside Play Mode.");
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(AreaLightProbe.ScenePath);
            if (!scene || EditorBuildSettings.scenes.Count(s => s.enabled && s.path==AreaLightProbe.ScenePath)!=1)
                throw new InvalidOperationException("Missing enabled II05 scene.");
            SessionState.SetString(Key+".previous",AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(Key,true); SessionState.SetInt(Key+".exit",1);
            EditorSceneManager.playModeStartScene = scene;
            EditorApplication.EnterPlaymode();
        }
        public static void Build()
        {
            var args = Environment.GetCommandLineArgs(); int k = Array.IndexOf(args,"-ii05Build");
            if (k<0 || k+1>=args.Length) throw new ArgumentException("Supply -ii05Build <output.exe>");
            var target = NamedBuildTarget.Standalone;
            var previous = PlayerSettings.GetScriptingBackend(target);
            try
            {
                PlayerSettings.SetScriptingBackend(target,ScriptingImplementation.Mono2x);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { AreaLightProbe.ScenePath }, target = BuildTarget.StandaloneWindows64,
                    locationPathName = args[k+1], options = BuildOptions.Development
                });
                if (report.summary.result!=BuildResult.Succeeded) throw new BuildFailedException("Player: "+report.summary.result);
            }
            finally { PlayerSettings.SetScriptingBackend(target,previous); }
        }
    }
}
