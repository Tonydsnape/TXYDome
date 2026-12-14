using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TXYDome.VolumeII.Editor
{
    [InitializeOnLoad]
    public static class VolumeIIChecks
    {
        const string Root="Assets/Demos/VolumeII/";
        const string Course=Root+"Shared/TraversalCourse.prefab";
        static readonly string[] Scenes={Root+"10_QueryProbes/QueryProbes.unity",Root+"11_Traversal/Traversal.unity",Root+"09_TripodGait/TripodGait.unity"};
        const string Previous="TXYDome.VolumeII.PreviousPlayScene";

        static VolumeIIChecks()
        {
            EditorApplication.playModeStateChanged+=state =>
            {
                if(state!=PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(VolumeIIPlayProbe.Key,false)) return;
                var previous=SessionState.GetString(Previous,"");
                EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
                SessionState.EraseBool(VolumeIIPlayProbe.Key);
                SessionState.EraseString(Previous);
            };
        }

        [MenuItem("Demo Lab/Volume II/Check shared course and scene order")]
        public static void CheckAssets()
        {
            var entries=EditorBuildSettings.scenes;
            int first=Array.FindIndex(entries,s=>s.path==Scenes[0]);
            if(first<0 || !entries.Skip(first).Take(3).Where(s=>s.enabled).Select(s=>s.path).SequenceEqual(Scenes))
                throw new InvalidOperationException("Volume II scenes must be enabled together in 10, 11, 9 order.");
            foreach(var path in Scenes)
            {
                var scene=SceneManager.GetSceneByPath(path);
                bool opened=!scene.isLoaded;
                if(opened) scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
                try
                {
                    var roots=scene.GetRootGameObjects();
                    var course=roots.SelectMany(r=>r.GetComponentsInChildren<TraversalCourse>(true)).Single();
                    var lab=roots.SelectMany(r=>r.GetComponentsInChildren<CourseLab>(true)).Single();
                    if(lab.course!=course || PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(course)!=Course ||
                       PrefabUtility.HasPrefabInstanceAnyOverrides(course.gameObject,false))
                        throw new InvalidOperationException(path+" must reference the unmodified shared course.");
                    foreach(var solid in course.GetComponentsInChildren<MeshRenderer>())
                        if(!solid.TryGetComponent<BoxCollider>(out var box) || !box.enabled || box.isTrigger ||
                           box.size!=Vector3.one || box.center!=Vector3.zero)
                            throw new InvalidOperationException("Visible box and solid disagree: "+solid.name);
                }
                finally { if(opened) EditorSceneManager.CloseScene(scene,true); }
            }
            Debug.Log("[VOLUME II] Same unmodified prefab in three scenes; 10 -> 11 -> 9 enabled.");
        }

        [MenuItem("Demo Lab/Volume II/Run three scenes in Play Mode")]
        public static void Play()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before starting checks.");
            CheckAssets();
            // playModeStartScene 不替换用户正在编辑的场景。手动运行结束后还原原本的启动场景。
            SessionState.SetString(Previous,AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(VolumeIIPlayProbe.Key,true);
            EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(Scenes[0]);
            EditorApplication.EnterPlaymode();
        }

        public static void BuildPlayProbe()
        {
            CheckAssets();
            var args=Environment.GetCommandLineArgs(); int at=Array.IndexOf(args,"-volumeBuild");
            if(at<0 || at+1>=args.Length) throw new ArgumentException("Supply -volumeBuild <output.exe>");
            var target=NamedBuildTarget.Standalone;
            var previous=PlayerSettings.GetScriptingBackend(target);
            try
            {
                PlayerSettings.SetScriptingBackend(target,ScriptingImplementation.Mono2x);
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes=Scenes,locationPathName=args[at+1],target=BuildTarget.StandaloneWindows64,
                    options=BuildOptions.Development,extraScriptingDefines=new[]{"VOLUME_II_CHECKS"}
                });
                if(report.summary.result!=BuildResult.Succeeded) throw new BuildFailedException("Player: "+report.summary.result);
            }
            finally { PlayerSettings.SetScriptingBackend(target,previous); }
        }
    }
}
