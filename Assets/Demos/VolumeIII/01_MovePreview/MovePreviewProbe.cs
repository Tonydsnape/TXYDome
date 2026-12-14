#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TXYDome.VolumeIII.MovePreview
{
    public sealed class MovePreviewProbe : MonoBehaviour
    {
        public const string ScenePath = "Assets/Demos/VolumeIII/01_MovePreview/MovePreview.unity";
        public const string Key = "TXYDome.III01.Check";
        float previousDelta;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
#if UNITY_EDITOR
            if (!UnityEditor.SessionState.GetBool(Key, false)) return;
#else
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-iii01Check") < 0) return;
            Application.runInBackground = true;
#endif
            new GameObject("III01 / visible movement probe").AddComponent<MovePreviewProbe>();
        }
        void OnEnable()
        {
            previousDelta = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60;
            Application.logMessageReceived += OnLog;
        }
        void OnDisable()
        {
            Application.logMessageReceived -= OnLog;
            Time.captureDeltaTime = previousDelta;
        }
        static void OnLog(string message, string trace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) Finish(1);
        }
        static void Finish(int code)
        {
#if UNITY_EDITOR
            UnityEditor.SessionState.SetInt(Key + ".exit", code);
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit(code);
#endif
        }
        static void Require(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException("[III01] " + detail);
        }
        // 独立的分段路线判据，不调用 Step 或 Recording，避免两种模式恰好一起走错。
        static Vector2Int Expected(int id)
        {
            if (id <= 10) return new Vector2Int(20, 30);
            if (id <= 20) return new Vector2Int(20 + (id - 10) * 2, 30);
            if (id <= 25) return new Vector2Int(40, 30 + (id - 20) * 2);
            if (id <= 31) return new Vector2Int(40 + (id - 25) * 2, 40);
            return new Vector2Int(52, 40 + Mathf.Clamp(id - 35, 0, 3) * 2);
        }
        static bool Near(Vector2 a, Vector2 b) => Vector2.Distance(a, b) < .001f;

        static void CheckPixels(Camera eye, MoveBoard board, bool closed)
        {
            var oldTarget = eye.targetTexture; var oldActive = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(Screen.width, Screen.height, 16, RenderTextureFormat.ARGB32);
            var sample = new Texture2D(1, 1, TextureFormat.RGB24, false);
            Color32 Pixel(Vector2 p)
            {
                var v = eye.WorldToViewportPoint(p);
                Require(v.x > 0 && v.x < 1 && v.y > 0 && v.y < 1, "Pawn or gate outside viewport.");
                sample.ReadPixels(new Rect((int)(v.x * rt.width), (int)(v.y * rt.height), 1, 1), 0, 0);
                return sample.GetPixel(0, 0);
            }
            try
            {
                eye.targetTexture = rt; eye.Render(); RenderTexture.active = rt;
                for (int lane = 0; lane < 2; lane++)
                {
                    var pawn = Pixel(board.Actors[lane].transform.position);
                    Require(pawn.r > 240 && pawn.g > 225 && pawn.b > 200, "Missing visible pawn core in lane " + lane);
                    var gate = Pixel(new Vector2(6.36f + lane * MoveBoard.Spacing, 3.8f));
                    Require(closed ? gate.r > gate.g : gate.r < gate.g, "Wrong rendered gate in lane " + lane);
                }
            }
            finally
            {
                eye.targetTexture = oldTarget; RenderTexture.active = oldActive;
                RenderTexture.ReleaseTemporary(rt); Destroy(sample);
            }
        }

        static IEnumerator Shot(string name)
        {
#if !UNITY_EDITOR
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-iii01Shots");
            if (i >= 0)
            {
                Require(i + 1 < args.Length, "Supply -iii01Shots <directory>.");
                Directory.CreateDirectory(args[i + 1]);
                yield return new WaitForEndOfFrame();
                var image = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
                File.WriteAllBytes(Path.Combine(args[i + 1], name + ".png"), image.EncodeToPNG());
                Destroy(image);
            }
#endif
            yield break;
        }

        IEnumerator Start()
        {
            yield return null;
            Require(SceneManager.GetActiveScene().path == ScenePath, "Wrong scene.");
            var eye = Camera.main;
            Require(eye && eye.TryGetComponent<MovePreviewLab>(out _), "Missing active camera/lab.");
            var lab = eye.GetComponent<MovePreviewLab>();
            foreach (int delay in new[] { 4, 2, 0 })
            {
                lab.Restart(true, delay);
                var f = lab.Frames;
                int last = 0;
                double input = -1, a = -1, b = -1;
                Vector2 beforeRebase = default;
                for (int render = 0; !lab.Done && render < 240; render++)
                {
                    yield return null;
                    if (f.Tick == last) continue;
                    Require(f.Tick == ++last, "Missed a simulation tick at 60 Hz capture.");
                    int tick = f.Tick, ack = Mathf.Clamp(tick - 2 * delay, 0, 39);
                    int server = Mathf.Clamp(tick - delay, 0, 39);
                    Require(f.Sealed == server && f.Authority == Expected(server) && f.ServerClosed == (server >= 32), "Wrong authority at " + tick);
                    Require(f.Wait.Confirmed == ack && f.Local.Confirmed == ack &&
                        f.Wait.Logic == Expected(ack) && f.Local.Logic == Expected(ack), "Divergent confirmed trajectory at " + tick);
                    Require(f.Local.Pending == Mathf.Min(tick, 39) - ack && f.Wait.Closed == (ack >= 32) &&
                        f.Local.Closed == (ack >= 32), "Leaked gate event or lost pending input at " + tick);
                    Vector2 wait = lab.Board.Pose(0), local = lab.Board.Pose(1);
                    Require(Near(wait, (Vector2)Expected(ack) / 10), "Wait pawn not on confirmed trajectory.");
                    var expectedLocal = Expected(Mathf.Min(tick, 39));
                    if (tick >= 32 && ack < 32)
                        expectedLocal = new Vector2Int(52 + Mathf.Clamp(tick - 31, 0, 4) * 2, tick > 35 ? 42 : 40);
                    Require(Near(local, (Vector2)expectedLocal / 10), "Preview lost straight/turn/stop at " + tick);
                    // 从独立的 Play 更新钟读取第一帧不同于出生点的真实 Sprite，而非“配置延迟 = 结果”。
                    double now = Time.timeAsDouble;
                    if (tick == 11) input = now;
                    if (a < 0 && !Near(wait, new Vector2(2, 3))) a = (now - input) * 1000;
                    if (b < 0 && !Near(local, new Vector2(2, 3))) b = (now - input) * 1000;
                    if (delay == 4 && (tick == 11 || tick == 39 || tick == 40))
                    {
                        CheckPixels(eye, lab.Board, tick == 40);
                        if (tick == 39) { beforeRebase = local; yield return Shot("01-before-confirmation"); }
                        if (tick == 40)
                        {
                            Require(lab.CorrectionId == 32 && Mathf.Abs(Vector2.Distance(beforeRebase, local) - lab.Correction) < .001f,
                                "Correction not equal to consecutive rendered pawn displacement.");
                            Debug.Log($"[III01 GATE] ACK #32: tick 39 {beforeRebase:F3} -> tick 40 {local:F3}; pending #{ack + 1}..39.");
                        }
                    }
                }
                float expectedCorrection = delay == 4 ? Mathf.Sqrt(.8f * .8f + .4f * .4f) : delay == 2 ? .8f : 0;
                Require(lab.Done && f.Drained && f.Sealed == 39 && f.Local.Confirmed == 39 &&
                    lab.Error(0) < .001f && lab.Error(1) < .001f, "Did not drain and settle.");
                Require(Math.Abs(a - delay * 100) < 1 && Math.Abs(b) < 1 && Math.Abs(a - lab.WaitMs) < 1 &&
                    Math.Abs(b - lab.LocalMs) < 1 && Mathf.Abs(lab.Correction - expectedCorrection) < .001f, "Measured telemetry mismatch.");
                Debug.Log($"[III01 TRACE] one-way={delay * 50} ms; visible start={a:F1}/{b:F1} ms; correction={lab.Correction:F3}; " +
                    $"final={lab.Board.Pose(0):F3}/{lab.Board.Pose(1):F3}; errors={lab.Error(0):F4}/{lab.Error(1):F4}; ack=39 pending=0.");
                if (delay == 4) yield return Shot("02-reconciled");
            }
#if !UNITY_EDITOR
            int vsync = QualitySettings.vSyncCount, target = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            using (var frames = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 120))
            {
                lab.Restart(true, 4);
                for (int i = 0; i < 15; i++) yield return null;
                var ms = new double[120];
                double last = Time.realtimeSinceStartupAsDouble;
                for (int i = 0; i < ms.Length; i++)
                {
                    yield return null;
                    double now = Time.realtimeSinceStartupAsDouble;
                    ms[i] = (now - last) * 1000; last = now;
                }
                Array.Sort(ms);
                Debug.Log($"[III01 FRAME] {Screen.width}x{Screen.height} {SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName}; " +
                    $"frame intervals p50/p95={ms[59]:F2}/{ms[113]:F2} ms, main-thread samples={frames.Count}.");
            }
            QualitySettings.vSyncCount = vsync; Application.targetFrameRate = target;
#endif
            Debug.Log("[III01 PLAY] PASS: same commands, two confirmed trajectories, visible start, delayed gate, pending turn/stop, pixels and drain.");
            Finish(0);
        }
    }
}
#endif
