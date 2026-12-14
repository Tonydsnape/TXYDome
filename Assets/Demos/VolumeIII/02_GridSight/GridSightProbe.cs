#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TXYDome.VolumeIII.GridSight
{
    public sealed class GridSightProbe : MonoBehaviour
    {
        public const string ScenePath = "Assets/Demos/VolumeIII/02_GridSight/GridSight.unity";
        public const string Key = "TXYDome.III02.Check";
        static readonly Vector2Int Target = new Vector2Int(8, 4);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
#if UNITY_EDITOR
            if (!UnityEditor.SessionState.GetBool(Key, false)) return;
#else
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-iii02Check") < 0) return;
            Application.runInBackground = true;
#endif
            new GameObject("III02 Play check").AddComponent<GridSightProbe>();
        }

        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;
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
            if (!ok) throw new InvalidOperationException("[III02] " + detail);
        }

        // 独立判据不用运行时的逐格遍历：用线段对每一块闭墙方形做区间裁剪。
        static bool Clip(double start, int delta, double lo, double hi, ref double t0, ref double t1)
        {
            if (delta == 0) return start >= lo && start <= hi;
            double a = (lo - start) / delta, b = (hi - start) / delta;
            t0 = Math.Max(t0, Math.Min(a, b)); t1 = Math.Min(t1, Math.Max(a, b));
            return t0 <= t1;
        }
        static bool Expected(Vector2Int a, Vector2Int b)
        {
            if (a.x == 6 && a.y != 4 || (b - a).sqrMagnitude > 25) return false;
            for (int y = 0; y < 9; y++)
            {
                if (y == 4 || b == new Vector2Int(6, y)) continue;
                double lo = 0, hi = 1;
                if (Clip(a.x, b.x - a.x, 5.5, 6.5, ref lo, ref hi) &&
                    Clip(a.y, b.y - a.y, y - .5, y + .5, ref lo, ref hi)) return false;
            }
            return true;
        }
        static void CheckMap(SightGrid g)
        {
            Require(g.Width == 13 && g.Height == 9 && g.Radius == 5 && g.Target == Target, "Unexpected scene configuration.");
            for (int i = 0; i < 117; i++)
            for (int j = 0; j < 117; j++)
            {
                var a = new Vector2Int(i % 13, i / 13); var b = new Vector2Int(j % 13, j / 13);
                if (g.SeesFrom(a, b) != Expected(a, b)) Require(false, $"Static table disagrees at {a} -> {b}.");
            }
            var zero = Vector2Int.zero;
            foreach (var outside in new[] { Vector2Int.left, Vector2Int.down, new Vector2Int(13, 0), new Vector2Int(0, 9) })
                Require(g.Blocked(outside) && !g.SeesFrom(zero, outside) && !g.SeesFrom(outside, zero) &&
                    g.State(outside) == Fog.Unknown, "Out-of-bounds index alias: " + outside);
            Require(!g.SeesFrom(new Vector2Int(5, 3), new Vector2Int(7, 5)) &&
                g.SeesFrom(new Vector2Int(3, 4), Target), "Corner graze or exact radius failed.");
            Debug.Log("[III02 MAP] 13689 ordered pairs matched independent closed-square clipping; four edges, corner graze and inclusive radius checked.");
        }

        static void Near(Color32 actual, Color32 expected, string label)
        {
            Require(Math.Abs(actual.r - expected.r) <= 3 && Math.Abs(actual.g - expected.g) <= 3 &&
                Math.Abs(actual.b - expected.b) <= 3, $"{label} camera pixel: expected {expected}, got {actual}");
        }
        static void CheckStage(GridSightLab lab, Camera eye, string stage, Vector2Int a, Vector2Int b, Fog fog, bool byA, bool byB)
        {
            var g = lab.Grid;
            Require(g.Scout(0) == a && g.Scout(1) == b && g.State(Target) == fog &&
                g.SeesFrom(a, Target) == byA && g.SeesFrom(b, Target) == byB, stage + " observer/ground mismatch");
            Require(lab.Board.Beacon.enabled == (byA || byB), stage + " renderer mismatch");
            // 读相机最终像素而非 renderer 的期望色，分别取样格内空地、棋子中心和墙后地面。
            var oldTarget = eye.targetTexture;
            var oldActive = RenderTexture.active;
            var frame = RenderTexture.GetTemporary(Screen.width, Screen.height, 16, RenderTextureFormat.ARGB32);
            var read = new Texture2D(1, 1, TextureFormat.RGB24, false);
            Color32 Pixel(float x, float y)
            {
                Vector3 p = eye.WorldToViewportPoint(new Vector3(x, y));
                Require(p.x > 0 && p.x < 1 && p.y > 0 && p.y < 1, "Sample outside camera.");
                read.ReadPixels(new Rect((int)(p.x * frame.width), (int)(p.y * frame.height), 1, 1), 0, 0);
                return read.GetPixel(0, 0);
            }
            try
            {
                eye.targetTexture = frame; eye.Render(); RenderTexture.active = frame;
                var ground = fog == Fog.Live ? SightBoard.Live : fog == Fog.Memory ? SightBoard.Memory : SightBoard.Unknown;
                Near(Pixel(7.65f, 3.65f), ground, stage + " ground");
                if (byA || byB) Near(Pixel(8, 4), SightBoard.RGB(0xfff0cc), stage + " beacon core");
                if (fog == Fog.Memory) Near(Pixel(8, 4), ground, stage + " empty memory");
                Near(Pixel(6.65f, 1.65f), SightBoard.Unknown, stage + " occluded (7,2)");
                if (stage == "initial")
                    Near(Pixel(6.3f, 2.2f), SightBoard.RGB(0x738a83), "front wall (6,2)");
            }
            finally
            {
                eye.targetTexture = oldTarget; RenderTexture.active = oldActive;
                RenderTexture.ReleaseTemporary(frame); Destroy(read);
            }
            Debug.Log($"[III02 RELAY] {stage}: A={a}, B={b}; (8,4)={fog}, observers={(byA ? 1 : 0) + (byB ? 1 : 0)}, beacon={lab.Board.Beacon.enabled}; camera pixels OK");
        }

        static IEnumerator Shot(string name)
        {
#if !UNITY_EDITOR
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-iii02Shots");
            if (i >= 0)
            {
                Require(i + 1 < args.Length, "Supply -iii02Shots <directory>");
                Directory.CreateDirectory(args[i + 1]);
                yield return new WaitForEndOfFrame();
                var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
                File.WriteAllBytes(Path.Combine(args[i + 1], name + ".png"), tex.EncodeToPNG());
                Destroy(tex);
            }
#endif
            yield break;
        }
        IEnumerator Start()
        {
            yield return null;
            Require(SceneManager.GetActiveScene().path == ScenePath, "Wrong scene.");
            var eye = Camera.main; var lab = eye.GetComponent<GridSightLab>();
            var a = new Vector2Int(4, 2); var b = new Vector2Int(3, 6);
            var up = Vector2Int.up; var down = Vector2Int.down;
            CheckMap(lab.Grid);
            CheckStage(lab, eye, "initial", a, b, Fog.Unknown, false, false);
            Require(lab.Move(0, Vector2Int.right) && !lab.Move(0, Vector2Int.right), "Moved into wall.");
            lab.Restart();
            for (int i = 0; i < 4; i++) Require(lab.Move(0, Vector2Int.left), "Could not reach west edge.");
            Require(!lab.Move(0, Vector2Int.left), "Walked out of map.");
            lab.Restart();
            Require(lab.Move(0, up) && lab.Move(0, up), "A approach failed.");
            CheckStage(lab, eye, "first", a + up * 2, b, Fog.Live, true, false);
            Require(lab.Move(1, down) && lab.Move(1, down), "B approach failed.");
            CheckStage(lab, eye, "overlap", a + up * 2, b + down * 2, Fog.Live, true, true);
            yield return Shot("01-overlap");
            Require(lab.Move(0, down), "A withdrawal failed.");
            CheckStage(lab, eye, "handoff", a + up, b + down * 2, Fog.Live, false, true);
            yield return Shot("02-handoff");
            Require(lab.Move(1, up), "B withdrawal failed.");
            CheckStage(lab, eye, "memory", a + up, b + down, Fog.Memory, false, false);
            yield return Shot("03-memory");
            lab.Restart();
            CheckStage(lab, eye, "reset", a, b, Fog.Unknown, false, false);
#if !UNITY_EDITOR
            // 比静止展示更重：逐帧让 A 走动，包含并集、地形上传和正常绘制。
            int oldVsync = QualitySettings.vSyncCount, oldRate = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            using (var frames = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 120))
            {
                for (int i = 0; i < 30; i++) yield return null;
                var ms = new double[120];
                double last = Time.realtimeSinceStartupAsDouble;
                for (int i = 0; i < ms.Length; i++)
                {
                    Require(lab.Move(0, (i & 1) == 0 ? up : down), "Stress step failed.");
                    yield return null;
                    double now = Time.realtimeSinceStartupAsDouble; ms[i] = (now - last) * 1000; last = now;
                }
                Array.Sort(ms);
                Debug.Log($"[III02 FRAME] {Screen.width}x{Screen.height} {SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName}; moving P50/P95={ms[59]:F2}/{ms[113]:F2} ms; main thread samples={frames.Count}");
            }
            QualitySettings.vSyncCount = oldVsync; Application.targetFrameRate = oldRate;
#endif
            Debug.Log("[III02 PLAY] PASS: table, wall, gap, corner, edges, shared contact, terrain-only memory, camera pixels and reset.");
            Finish(0);
        }
    }
}
#endif
