#if AI_SYSTEMS_PROBE
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using TXYDome.Courier;
using TXYDome.JumpGrid;
using TXYDome.Realm;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace TXYDome.AiSystems
{
    // 仅批处理专用构建包含探针；普通 Play 不会被自动切章或退出。
    public sealed class SystemsPlayProbe : MonoBehaviour
    {
        string output;
        readonly Stopwatch timeout = new Stopwatch();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            Application.runInBackground = true;
            var o = new GameObject("AI systems acceptance"); DontDestroyOnLoad(o); o.AddComponent<SystemsPlayProbe>();
        }
        void OnEnable() { timeout.Start(); Application.logMessageReceived += OnLog; }
        void OnDisable() => Application.logMessageReceived -= OnLog;
        void Update() { if (timeout.Elapsed.TotalSeconds > 90) throw new TimeoutException("Play probe exceeded 90 s"); }
        void OnLog(string text, string trace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) Application.Quit(1);
        }
        static void Check(bool ok, string detail) { if (!ok) throw new InvalidDataException(detail); }
        void Capture(string name)
        {
            var image = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            try
            {
                image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
                var pixels = image.GetPixels32(); int colored = 0;
                for (int y = image.height / 4; y < image.height * 3 / 4; y++)
                for (int x = image.width / 8; x < image.width * 7 / 8; x++)
                {
                    var c = pixels[y * image.width + x];
                    if (Math.Max(c.r, c.g) > 160) colored++;
                }
                Check(colored > pixels.Length / 500, "Empty scene visualization: " + name);
                if (output != null) File.WriteAllBytes(Path.Combine(output, name + ".png"), image.EncodeToPNG());
            }
            finally { Destroy(image); }
        }
        IEnumerator Start()
        {
            string[] args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, "-systemsImages");
            if (at >= 0) output = args[at + 1];
            var frame = new WaitForEndOfFrame();
            var robot = Camera.main.GetComponent<CourierLab>();
            while (robot.Tree.Ticks == 0) yield return null;
            robot.Restart(); robot.Step(); robot.ToggleParcel(); robot.Step();
            Check(robot.Tree.Spec(robot.Tree.Active).name == "Deliver", "Parcel interaction");
            robot.Tree.State.LowBattery(); robot.Step();
            Check(robot.Tree.Spec(robot.Tree.Active).name == "GoToDock" && robot.Tree.State.Parcel, "Safety interrupt");
            yield return null; yield return frame; Capture("CourierTree");
            Debug.Log("[SYSTEMS PLAY] PASS CourierTree | automatic tick, parcel, preemption");

            yield return SceneManager.LoadSceneAsync("JumpGrid");
            var grid = Camera.main.GetComponent<JumpGridLab>();
            for (int i = 0; i < grid.MapCount; i++)
            {
                grid.Select(i);
                Check(grid.AStar.Cost == grid.Jps.Cost && grid.Jps.Expanded.Count > 0, "Runtime grid " + i);
            }
            Check(grid.Jps.Cost == -1, "Sealed map must be unreachable");
            grid.Select(0);
            Check(grid.PlaceEndpoint(grid.Map.Start, false) && grid.AStar.Cost == 0 && grid.Jps.Cost == 0, "Move goal onto start");
            Check(!grid.PlaceEndpoint(new Vector2Int(5, 1), false) && grid.Jps.Cost == 0, "Clicked wall changed endpoint");
            Check(grid.PlaceEndpoint(grid.Map.Goal, true) && grid.AStar.Cost == 176 && grid.Jps.Cost == 176, "Move start");
            grid.Select(0); yield return null; yield return frame; Capture("JumpGrid");
            Debug.Log("[SYSTEMS PLAY] PASS JumpGrid | all scene presets evaluated in Player");

            yield return SceneManager.LoadSceneAsync("RealmTicks");
            var realm = Camera.main.GetComponent<RealmLab>();
            while (realm.Serial.Tick == 0) yield return null;
            realm.Restart(); var old = realm.Workers; realm.SetCap(4);
            Check(old.Stopped, "Cap change leaked original workers");
            for (int i = 0; i < 128; i++) realm.SingleStep();
            Check(realm.Serial.SameState(realm.Sharded), "Player replay diverged");
            yield return null; yield return frame; Capture("RealmTicks");
            var pool = realm.Workers; uint hash = realm.Sharded.Fingerprint();
            // 只采集这次 Player 中的主线程耗时，不把 GPU、VSync 或其它设备的性能混作保证。
            realm.Restart();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            using (var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 256))
            {
                for (int i = 0; i < 125; i++) { realm.SingleStep(); yield return null; }
                if (main.Valid && main.Count > 0)
                {
                    var samples = main.ToArray(); long sum = 0;
                    foreach (var sample in samples) sum += sample.Value;
                    Debug.Log($"[SYSTEMS PROFILE] Realm player main thread mean={sum / (1e6 * samples.Length):F3} ms ({samples.Length} samples, one paired tick per frame, VSync off)");
                }
            }
            yield return SceneManager.LoadSceneAsync("CourierTree");
            Check(pool.Stopped, "Scene unload left workers alive");
            Debug.Log($"[SYSTEMS PLAY] PASS RealmTicks | tick 128 hash={hash:X8}, old pools joined on reconfigure and unload");
            Application.Quit(0);
        }
    }
}
#endif
