using TXYDome.PhysicsLab;
using UnityEngine;
using static TXYDome.PhysicsLab.LabCanvas;

namespace TXYDome.SymbolTiming
{
    public sealed class SymbolTimingLab : MonoBehaviour
    {
        readonly LabCanvas canvas = new LabCanvas();
        Vector2 scroll;
        public SurveyBatch Batch { get; private set; }
        void OnEnable() => Record(true);
        public void Record(bool terrain)
        {
            if (Batch == null) Batch = new SurveyBatch();
            Batch.Run(terrain);
            scroll = Vector2.zero;
        }
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.T)) Record(true);
            if (Input.GetKeyDown(KeyCode.B)) Record(false);
            if (Input.GetKeyDown(KeyCode.R)) Record(Batch.Terrain);
        }
        void OnGUI()
        {
            canvas.Begin("CH. 15", "Survey desk  /  find the hot function", "FIELD NOTES    /    DEV TOOLS");
            Fill(24, 80, 832, 66, Panel);
            canvas.Text(40, 84, 800, 28, Batch.Terrain ? "MISSION 01    /    Terrain transect" : "MISSION 02    /    Beacon reception", 21, Paper, true);
            int cells = Batch.Terrain ? SurveyBatch.Detailed : SurveyBatch.Short;
            int bits = Batch.Terrain ? SurveyBatch.Short : SurveyBatch.Detailed;
            canvas.Text(40, 116, 800, 20, $"{SurveyBatch.Pings} survey pings     |     Ridge cells / beacon bits per ping: {cells} / {bits}", 15, Mint);
            canvas.Text(24, 153, 832, 24, "RANKED BY TOTAL ELAPSED TIME     /     bars relative to the slowest method in this batch", 15, Muted);
            var rows = Batch.Ranking;
            scroll = GUI.BeginScrollView(new Rect(24, 185, 832, 140), scroll, new Rect(0, 0, 808, 70 * rows.Length));
            for (int i = 0; i < rows.Length; i++)
            {
                float y = 70 * i;
                var m = rows[i]; var color = i == 0 ? Gold : Mint;
                Fill(0, y, 808, 61, Panel);
                canvas.Text(15, y + 3, 440, 28, $"{i + 1:00}   {m.Name}", 18, Paper, true);
                canvas.Text(456, y + 3, 132, 28, $"{m.Calls} calls", 16, Muted);
                canvas.Text(588, y + 3, 215, 28, $"{m.Milliseconds:F4} ms total", 18, color, true);
                Fill(15, y + 39, 778, 8, GridInk);
                if (rows[0].Ticks > 0) Fill(15, y + 39, (float)(778.0 * m.Ticks / rows[0].Ticks), 8, color);
            }
            GUI.EndScrollView();
            Fill(24, 337, 832, 72, Panel);
            canvas.Text(40, 343, 805, 26, $"CHECKSUM      measured {Batch.Digest:X8}    /    direct {Batch.PlainDigest:X8}", 18, Mint, true);
            canvas.Text(40, 374, 805, 22, "One warm-up excluded. Plain replay, sorting and drawing are outside measured time.", 15, Muted);
            canvas.Text(24, 416, 832, 26, "Managed method metadata  >  generated C# wrappers  >  Stopwatch ticks. No sampling or native patching.", 15, Muted);
            GUI.color = Color.white;
            if (GUI.Button(new Rect(24, 453, 264, 32), "T   Survey terrain")) Record(true);
            if (GUI.Button(new Rect(308, 453, 264, 32), "B   Receive beacons")) Record(false);
            if (GUI.Button(new Rect(592, 453, 264, 32), "R   Repeat this batch")) Record(Batch.Terrain);
            canvas.End();
        }
    }
}
