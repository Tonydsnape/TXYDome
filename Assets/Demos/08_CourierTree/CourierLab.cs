using TXYDome.PhysicsLab;
using UnityEngine;
using static TXYDome.PhysicsLab.LabCanvas;

namespace TXYDome.Courier
{
    public sealed class CourierLab : MonoBehaviour
    {
        [SerializeField] NodeSpec[] tree;
        public CourierTree CreateTree() => new CourierTree(tree);
        public CourierTree Tree { get; private set; }
        readonly LabCanvas canvas = new LabCanvas();
        bool paused;
        float clock;
        public void Restart() { Tree = CreateTree(); paused = true; clock = 0; }
        public void Step() { paused = true; Tree.Tick(); }
        public void ToggleParcel() => Tree.State.Parcel = !Tree.State.Parcel;
        void OnEnable() { Restart(); paused = false; }
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.R)) Restart();
            if (Input.GetKeyDown(KeyCode.O)) ToggleParcel();
            if (Input.GetKeyDown(KeyCode.L)) Tree.State.LowBattery();
            if (Input.GetKeyDown(KeyCode.Space)) paused = !paused;
            if (Input.GetKeyDown(KeyCode.N)) Step();
            if (!paused && (clock += Time.deltaTime) >= 0.4f) { clock %= 0.4f; Tree.Tick(); }
        }
        void OnGUI()
        {
            canvas.Begin("CH. 08", "Dispatch station  /  reactive courier", "FIELD NOTES    /    AI & SYSTEMS");
            Fill(24, 86, 365, 337, Panel); Fill(402, 86, 454, 337, Panel);
            canvas.Text(40, 92, 345, 27, "01   DECISION TRACE", 16, Mint, true);
            for (int i = 0; i < Tree.Count; i++)
            {
                Result r = Tree.Status(i);
                Color ink = r == Result.Unvisited ? Muted : r == Result.Running ? Gold : r == Result.Success ? Mint : new Color32(246, 145, 128, 255);
                float y = 131 + 28 * i, x = 40 + 14 * Tree.Depth(i);
                if (i == Tree.Active) Fill(33, y, 347, 24, GridInk);
                canvas.Text(x, y, 212, 24, Tree.Spec(i).name, 15, ink, i == Tree.Active);
                canvas.Text(283, y, 97, 24, r == Result.Unvisited ? "--" : r.ToString(), 14, ink);
            }
            var s = Tree.State;
            canvas.Text(419, 92, 417, 27, "02   COURIER BLACKBOARD", 16, Mint, true);
            canvas.Text(419, 134, 420, 32, $"TICK  {Tree.Ticks:000}     /     {(paused ? "HOLD" : "LIVE")}", 23, Paper, true);
            const int track = 445, stride = 37;
            Fill(track, 231, 10 * stride, 4, GridInk);
            for (int i = 0; i <= 10; i++) Fill(track + i * stride - 2, 226, 4, 14, Muted);
            int robot = track + s.Position * stride;
            Fill(robot - 11, 199, 22, 23, Gold); Fill(robot - 6, 204, 12, 4, Ink);
            canvas.Text(423, 248, 135, 23, "DOCK   0", 14, Muted);
            canvas.Text(754, 248, 95, 23, "10   DROP", 14, Muted);
            canvas.Text(424, 295, 398, 24, $"Battery  {s.Battery}%        Parcel  {(s.Parcel ? "on board" : "none")}        Delivered  {s.Delivered}", 16, Paper);
            Fill(425, 330, 405, 9, GridInk); Fill(425, 330, s.Battery * 4.05f, 9, s.Returning ? Gold : Mint);
            canvas.Text(424, 359, 420, 40, "Priority: service battery  >  deliver parcel  >  patrol", 15, Muted);
            GUI.color = Color.white;
            if (GUI.Button(new Rect(24, 448, 160, 32), "O   Load / cancel")) ToggleParcel();
            if (GUI.Button(new Rect(195, 448, 154, 32), "L   Low battery")) s.LowBattery();
            if (GUI.Button(new Rect(360, 448, 158, 32), "Space   Run / hold")) paused = !paused;
            if (GUI.Button(new Rect(529, 448, 153, 32), "N   Single tick")) Step();
            if (GUI.Button(new Rect(693, 448, 163, 32), "R   Reset")) Restart();
            canvas.End();
        }
    }
}
