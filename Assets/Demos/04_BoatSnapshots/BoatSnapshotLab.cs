using UnityEngine;
using TXYDome.PhysicsLab;
using static TXYDome.PhysicsLab.LabCanvas;

namespace TXYDome.BoatSnapshots
{
    public sealed class BoatSnapshotLab : MonoBehaviour
    {
        [SerializeField, Min(0)] float waveHeight = .26f;
        [SerializeField, Min(1)] int snapshotTicks = 5;
        [SerializeField, Min(0)] int latencyTicks = 8;
        readonly LabCanvas canvas = new LabCanvas();
        BoatTank tank;
        bool pilot = true;
        float accumulator;
        string network, telemetry, controls;
        public BoatTank Tank => tank;
        public BoatTank CreateTank(bool calm = false) => new BoatTank(calm ? 0 : waveHeight, snapshotTicks, latencyTicks);

        void Awake() { ResetTank(); }
        void ResetTank()
        {
            tank = CreateTank(); accumulator = 0;
            network = $"LOCAL LINK     /     {1f/(snapshotTicks*BoatTank.Dt):0.#} Hz snapshots     /     {latencyTicks*BoatTank.Dt*1000:0} ms transit     /     {tank.DisplayLag*BoatTank.Dt*1000:0} ms playback lag";
            UpdateReadout();
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.R)) { pilot = true; ResetTank(); }
            if (Input.GetKeyDown(KeyCode.Space)) pilot = !pilot;
            float gas = Input.GetAxisRaw("Vertical"), turn = Input.GetAxisRaw("Horizontal");
            if (gas != 0 || turn != 0) pilot = false;
            accumulator += Time.deltaTime;
            while (accumulator >= BoatTank.Dt)
            {
                float phase = tank.Tick * BoatTank.Dt % 16;
                tank.Step(pilot ? (phase < 10 ? .9f : 0) : gas, pilot ? (phase >= 3 && phase < 8 ? .8f : 0) : turn);
                accumulator -= BoatTank.Dt;
                if (tank.Tick % 5 == 0) UpdateReadout();
            }
        }

        void UpdateReadout()
        {
            telemetry = $"Current gap   {tank.CurrentGap:F3} m       |       Same-time interpolation error   {tank.InterpolationError*1000:F1} mm";
            controls = (pilot ? "AUTO" : "HELM") + "    /    W S throttle    A D rudder    |    Space auto / helm    R reset";
        }

        static Vector2 Plan(Vector3 p) => new Vector2(p.x, -p.z);
        static void Hull(Vector2 at, float heading, float size, Color color, float thickness)
        {
            Vector2 f = new Vector2(Mathf.Sin(heading*Mathf.Deg2Rad), -Mathf.Cos(heading*Mathf.Deg2Rad));
            Vector2 side = new Vector2(-f.y, f.x);
            Vector2 bow = at + f*size, left = at - size*(.72f*f + .42f*side), right = at - size*(.72f*f - .42f*side);
            Line(bow, left, thickness, color); Line(left, right, thickness, color); Line(right, bow, thickness, color);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            canvas.Begin("004", "The boat and its delayed twin");
            BoatPose a = tank.Authority, b = tank.Replica;
            Fill(20, 84, 448, 242, Panel); Fill(477, 84, 383, 242, Panel);
            Vector2 origin = new Vector2(244, 208), shift = origin - Plan(a.Center)*28;
            for (float x = 20 + Mathf.Repeat(shift.x-20, 56); x < 468; x += 56) Fill(x, 84, 1, 242, GridInk);
            for (float y = 84 + Mathf.Repeat(shift.y-84, 56); y < 326; y += 56) Fill(20, y, 448, 1, GridInk);
            // 图形大小略有区别以便重叠时仍能读出两条轮廓；两个中心始终按相同米尺投影。
            Hull(origin + (Plan(b.Center)-Plan(a.Center))*28, b.Heading, 39, Gold, 2);
            Hull(origin, a.Heading, 31, Mint, 3);
            canvas.Text(30, 88, 420, 26, "PLAN   /   North up     |     grid = 2 m", 15, Paper);
            canvas.Text(488, 88, 350, 28, "PROFILE   /   Bow to the right", 15, Paper);
            Vector2 baseline = new Vector2(668, 231);
            Vector2 WaterPoint(float along) => baseline + new Vector2(along*59, -59*tank.Water(a.Center+a.Forward*along, tank.Tick*BoatTank.Dt));
            Vector2 last = WaterPoint(-3);
            for (int i = 1; i <= 36; i++)
            {
                Vector2 next = WaterPoint(-3+i/6f); Line(last, next, 2, Muted); last = next;
            }
            Vector2 mid = baseline - Vector2.up*(59*a.Center.y);
            Vector2 arm = BoatTank.HalfLength*59*new Vector2(Mathf.Cos(a.Pitch), -Mathf.Sin(a.Pitch));
            Vector2 keel = Vector2.up * (59*BoatTank.KeelDepth), front = mid + arm + keel, back = mid - arm + keel;
            Line(back, front, 3, Mint); Line(back, mid-arm*1.25f, 3, Mint); Line(front, mid+arm*1.28f, 3, Mint);
            Line(mid-arm*1.25f, mid+arm*1.28f, 3, Mint);
            Fill(front.x-3, front.y-3, 6, 6, Gold); Fill(back.x-3, back.y-3, 6, 6, Gold);
            canvas.Text(489, 285, 350, 26, "Two keel probes sample local wave height.", 15, Muted);
            canvas.Text(27, 333, 300, 30, "AUTHORITY   /   teal hull", 16, Mint, true);
            canvas.Text(321, 333, 490, 30, "REPLICA   /   amber outline, no forces", 16, Gold, true);
            canvas.Text(27, 377, 835, 34, telemetry, 20, Paper, true);
            canvas.Text(27, 423, 835, 27, network, 16, Muted);
            canvas.Text(27, 462, 835, 25, controls, 16, Mint);
            canvas.End();
        }
    }
}
