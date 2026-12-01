#if PHYSICS_LAB_PROBE
using System;
using System.Collections;
using System.IO;
using TXYDome.ArcLength;
using TXYDome.BoatSnapshots;
using TXYDome.VoxelColumns;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TXYDome.PhysicsLab
{
    public sealed class PhysicsPlayProbe : MonoBehaviour
    {
        bool failed;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var probe = new GameObject("Physics lab acceptance probe");
            DontDestroyOnLoad(probe);
            probe.AddComponent<PhysicsPlayProbe>();
        }

        void OnEnable() { Application.logMessageReceived += OnLog; }
        void OnDisable() { Application.logMessageReceived -= OnLog; }
        void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) failed = true;
        }

        IEnumerator Start()
        {
            string[] args = Environment.GetCommandLineArgs();
            int output = Array.IndexOf(args, "-physicsImages");
            for (int scene = 0; scene < 3; scene++)
            {
                if (scene > 0) yield return SceneManager.LoadSceneAsync(scene);
                yield return new WaitForSeconds(scene == 1 ? 4.5f : 2);
                // 只采普通播放帧，切场、预热与截图读回不计入平均帧间隔。
                double start = Time.realtimeSinceStartupAsDouble;
                for (int i = 0; i < 60; i++) yield return null;
                double frameMs = (Time.realtimeSinceStartupAsDouble-start)*1000/60;
                yield return new WaitForEndOfFrame();
                string name = SceneManager.GetActiveScene().name;
                try
                {
                    GameObject root = Camera.main.gameObject;
                    bool ok = scene == 0 ? root.GetComponent<ArcLengthLab>().Elapsed > 1 :
                        scene == 1 ? root.GetComponent<BoatSnapshotLab>().Tank.CurrentGap > .4f :
                        root.GetComponent<VoxelColumnLab>().Map.CastPacked(10,15,4,out _) == 9;
                    if (!ok || failed) throw new InvalidOperationException("Runtime state or Unity error: " + name);
                    if (output >= 0)
                    {
                        var image = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                        try
                        {
                            image.ReadPixels(new Rect(0,0,image.width,image.height),0,0);
                            File.WriteAllBytes(Path.Combine(args[output+1],name+".png"), image.EncodeToPNG());
                        }
                        finally { Destroy(image); }
                    }
                    Debug.Log($"[PHYSICS PLAY] PASS {name} | 60-frame mean interval={frameMs:F2} ms");
                }
                catch (Exception ex) { Debug.LogException(ex); Application.Quit(1); yield break; }
            }
            Application.Quit(0);
        }
    }
}
#endif
