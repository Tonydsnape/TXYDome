using UnityEngine;
using TXYDome.PhysicsLab;
using static TXYDome.PhysicsLab.LabCanvas;

namespace TXYDome.ArcLength
{
    public sealed class ArcLengthLab : MonoBehaviour
    {
        [SerializeField] Vector2[] controls;
        [SerializeField, Min(2)] int samplesPerSegment = 96;
        [SerializeField, Min(0.1f)] float duration = 8;
        readonly LabCanvas canvas = new LabCanvas();
        readonly Vector2[] inkPath = new Vector2[81];
        ArcPath path;
        Vector2 center;
        float zoom;
        float elapsed;
        bool paused;
        string ranges, readout;
        int lastClock = -1;
        public ArcPath CreatePath() => new ArcPath(controls, samplesPerSegment);
        public float Duration => duration;
        public float Elapsed => elapsed;

        public void SpeedRanges(ArcPath curve, out Vector2 raw, out Vector2 arc)
        {
            // 独立于渲染帧率：两种策略都在相同的 240 个时间窗内测端点间弦长 / 时间。
            const int windows = 240;
            raw = arc = new Vector2(float.PositiveInfinity, 0);
            Vector2 a = curve.AtParameter(0), b = a;
            for (int i = 1; i <= windows; i++)
            {
                float t = (float)i / windows;
                Vector2 nextA = curve.AtParameter(t), nextB = curve.AtDistance(t * curve.Length);
                float va = Vector2.Distance(a, nextA) * windows / duration, vb = Vector2.Distance(b, nextB) * windows / duration;
                raw = new Vector2(Mathf.Min(raw.x, va), Mathf.Max(raw.y, va));
                arc = new Vector2(Mathf.Min(arc.x, vb), Mathf.Max(arc.y, vb));
                a = nextA; b = nextB;
            }
        }

        void Awake()
        {
            path = CreatePath();
            Vector2 min = controls[0], max = min;
            for (int i = 0; i < inkPath.Length; i++)
            {
                inkPath[i] = path.AtParameter((float)i / (inkPath.Length - 1));
                min = Vector2.Min(min, inkPath[i]); max = Vector2.Max(max, inkPath[i]);
            }
            center = (min + max) / 2;
            zoom = Mathf.Min(758 / Mathf.Max(.01f, max.x - min.x), 190 / Mathf.Max(.01f, max.y - min.y));
            SpeedRanges(path, out Vector2 raw, out Vector2 arc);
            ranges = $"Parameter   {raw.x:F2} - {raw.y:F2} m/s       |       Distance   {arc.x:F2} - {arc.y:F2} m/s";
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.R)) { elapsed = 0; paused = false; }
            if (Input.GetKeyDown(KeyCode.Space)) paused = !paused;
            if (!paused) elapsed = Mathf.Min(duration, elapsed + Time.deltaTime);
        }

        Vector2 ScreenPoint(Vector2 p) => new Vector2(440 + (p.x-center.x)*zoom, 210 - (p.y-center.y)*zoom);
        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            canvas.Begin("003", "One curve, two clocks");
            Fill(20, 82, 840, 256, Panel);
            for (int i = 1; i < inkPath.Length; i++) Line(ScreenPoint(inkPath[i-1]), ScreenPoint(inkPath[i]), 3, Muted);
            for (int i = 0; i <= 16; i++)
            {
                Vector2 tick = ScreenPoint(path.AtDistance(i * path.Length / 16));
                Fill(tick.x-2, tick.y-5, 4, 10, Paper);
            }
            Vector2 join = ScreenPoint(path.AtDistance(path.JoinDistance(1)));
            canvas.Text(join.x-22, join.y-30, 82, 22, "JOIN", 13, Paper);
            float t = elapsed / duration;
            Vector2 a = ScreenPoint(path.AtParameter(t)), b = ScreenPoint(path.AtDistance(path.Length * t));
            Fill(a.x-9, a.y-9, 18, 18, Gold); Fill(a.x-5, a.y-5, 10, 10, Panel);
            Fill(b.x-4, b.y-4, 8, 8, Mint);
            int clock = Mathf.FloorToInt(elapsed*10);
            if (clock != lastClock) { lastClock = clock; readout = $"{clock/10f:F1} / {duration:F1} s      |      {path.Length:F2} m"; }
            canvas.Text(30, 346, 270, 28, "OUTLINE   /   Uniform parameter", 16, Gold, true);
            canvas.Text(321, 346, 280, 28, "DOT   /   Uniform distance", 16, Mint, true);
            canvas.Text(613, 346, 240, 28, readout, 16, Paper);
            canvas.Text(30, 389, 820, 36, ranges, 21, Paper, true);
            canvas.Text(30, 430, 820, 25, "Speed range over 240 equal time windows. White ticks divide the route into equal distances.", 16, Muted);
            canvas.Text(30, 463, 815, 24, elapsed >= duration ? "ENDPOINT   /   R to replay" : paused ? "PAUSED   /   Space resume    R restart" : "Space pause    /    R restart", 15, Mint);
            canvas.End();
        }
    }
}
