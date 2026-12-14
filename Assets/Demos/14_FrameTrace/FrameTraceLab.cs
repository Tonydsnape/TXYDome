using TXYDome.PhysicsLab;
using UnityEngine;
using static TXYDome.PhysicsLab.LabCanvas;

namespace TXYDome.FrameTrace
{
    public sealed class FrameTraceLab : MonoBehaviour
    {
        public const int Frames = 48;
        [SerializeField] int seed = 2026;
        [SerializeField, Range(1, Frames)] int faultFrame = 17;
        public int FaultFrame => faultFrame;
        public VoyageTrace A { get; private set; }
        public VoyageTrace B { get; private set; }
        public TraceDiff Diff { get; private set; }
        public int Frame { get; private set; }
        public Stage Step { get; private set; }
        Drift preset;
        readonly LabCanvas canvas = new LabCanvas();
        static readonly string[] Presets = { "Clean", "Trim bias", "Lamp glitch" };
        static readonly string[] Steps = { "Read helm", "Trim sail", "Advance", "Flash", "Quench" };
        void OnEnable() => Record(Drift.Trim, faultFrame);

        public void Record(Drift mode, int at)
        {
            int[] tape = VoyageTrace.MakeTape(seed, Frames);
            A = new VoyageTrace(seed, tape, Drift.None, at);
            B = new VoyageTrace(seed, tape, mode, at);
            Diff = new TraceDiff(A, B);
            preset = mode;
            Jump();
        }
        public void Jump() => Select(Diff.First?.Frame ?? 1, Diff.First?.Stage ?? Stage.ReadHelm);
        public void Select(int frame, Stage stage)
        {
            Frame = Mathf.Clamp(frame, 1, Frames);
            Step = (Stage)Mathf.Clamp((int)stage, 0, Steps.Length - 1);
        }
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.LeftArrow)) Select(Frame - 1, Step);
            if (Input.GetKeyDown(KeyCode.RightArrow)) Select(Frame + 1, Step);
            if (Input.GetKeyDown(KeyCode.UpArrow)) Select(Frame, Step - 1);
            if (Input.GetKeyDown(KeyCode.DownArrow)) Select(Frame, Step + 1);
            if (Input.GetKeyDown(KeyCode.F)) Jump();
            if (Input.GetKeyDown(KeyCode.R)) Record((Drift)(((int)preset + 1) % Presets.Length), faultFrame);
        }
        void OnGUI()
        {
            canvas.Begin("CH. 14", "Voyage recorder  /  the first split", "FIELD NOTES    /    DEV TOOLS");
            Fill(24, 80, 832, 66, Panel);
            var first = Diff.First;
            canvas.Text(40, 84, 800, 28, first is Difference d
                ? $"FIRST SPLIT    F{d.Frame:00}  /  {Steps[(int)d.Stage]}  /  {d.Field}     A: {d.A}    B: {d.B}"
                : "MATCH    All captured stages agree.", 20, first.HasValue ? Gold : Mint, true);
            canvas.Text(40, 115, 800, 23, $"{Presets[(int)preset]}    |    seed {seed}    |    {Frames} frames x {Steps.Length} stages    |    differing rows: {Diff.DifferentRows}", 15, Paper);
            canvas.Text(24, 150, 830, 22, "FRAME TAPE     Mint: equal     Amber: contains a mismatch     Underline: inspecting     Click a cell to seek", 14, Muted);
            for (int i = 1; i <= Frames; i++)
            {
                float x = 26 + (i - 1) * 17.25f;
                Fill(x, 179, 15, 20, Diff.FrameChanged(i) ? Gold : Mint);
                if (Frame == i) Fill(x, 202, 15, 3, Paper);
                if (GUI.Button(new Rect(x, 175, 17, 33), GUIContent.none, GUIStyle.none)) Select(i, Step);
            }
            Fill(24, 217, 240, 203, Panel); Fill(276, 217, 580, 203, Panel);
            canvas.Text(38, 223, 215, 25, $"FRAME {Frame:00}   /   STAGES", 16, Paper, true);
            for (int i = 0; i < Steps.Length; i++)
            {
                var stage = (Stage)i;
                GUI.color = Diff.Changed(Frame, stage) ? Gold : Color.white;
                if (GUI.Button(new Rect(38, 254 + i * 31, 212, 26), (Step == stage ? ">   " : "") + Steps[i])) Select(Frame, stage);
            }
            bool root = first.HasValue && first.Value.Frame == Frame && first.Value.Stage == Step;
            string status = root ? "FIRST OBSERVED DIFFERENCE" : Diff.Changed(Frame, Step) ? "LATER DIFFERENCE" : "EQUAL AT THIS STEP";
            canvas.Text(294, 223, 548, 25, status, 16, Diff.Changed(Frame, Step) ? Gold : Mint, true);
            canvas.Text(294, 252, 280, 20, "FIELD AFTER " + Steps[(int)Step].ToUpperInvariant(), 13, Muted);
            canvas.Text(600, 252, 100, 20, "END A", 13, Muted); canvas.Text(725, 252, 100, 20, "END B", 13, Muted);
            for (Signal field = Signal.Input; field <= Signal.Lamp; field++)
            {
                float y = 275 + 27 * (int)field;
                int a = A[Frame, Step].Read(field), b = B[Frame, Step].Read(field);
                canvas.Text(294, y, 270, 24, field.ToString(), 16, Paper);
                canvas.Text(600, y, 100, 24, a.ToString(), 16, Paper);
                canvas.Text(725, y, 110, 24, b + (a != b ? "   *" : ""), 16, a != b ? Gold : Paper);
            }
            canvas.Text(24, 425, 830, 21, "Left / right: frame     Up / down: stage     F: first split     R: next recording", 14, Muted);
            GUI.color = Color.white;
            for (int i = 0; i < Presets.Length; i++)
                if (GUI.Button(new Rect(24 + i * 209, 453, 198, 32), "Record: " + Presets[i])) Record((Drift)i, faultFrame);
            if (GUI.Button(new Rect(651, 453, 205, 32), "F   First split")) Jump();
            canvas.End();
        }
    }
}
