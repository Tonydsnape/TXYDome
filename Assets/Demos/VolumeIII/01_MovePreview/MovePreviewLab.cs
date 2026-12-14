using Unity.Profiling;
using UnityEngine;
using static TXYDome.VolumeIII.MovePreview.MoveBoard;

namespace TXYDome.VolumeIII.MovePreview
{
    [RequireComponent(typeof(Camera))]
    public sealed class MovePreviewLab : MonoBehaviour
    {
        [SerializeField] TextAsset passage;
        internal MoveFrames Frames { get; private set; }
        internal MoveBoard Board { get; private set; }
        internal bool Done => replay && Frames.Tick >= MoveFrames.LastInput && Frames.Drained;
        internal float Correction { get; private set; }
        internal int CorrectionId { get; private set; }
        internal double WaitMs { get; private set; }
        internal double LocalMs { get; private set; }
        Passage map;
        Camera eye;
        bool replay, paused;
        double clock, firstInput, heldSince;
        Rect safe, canvas;
        float scale;
        int width, height;
        static readonly ProfilerMarker TickMarker = new ProfilerMarker("III01.DeliverReplayDraw");
        static readonly Color32 Paper = RGB(0xe4eff0), Muted = RGB(0xa6bac4), Line = RGB(0x385363), Panel = RGB(0x1d303e);
        GUIStyle regular, strong;
        string feed, progress, waitLine, localLine, latency, correction, correctionNote, errors, phase, controls;

        void Awake()
        {
            eye = GetComponent<Camera>();
            map = new Passage(passage.text);
            Board = new MoveBoard(map);
            Layout(); Restart(true, 4);
        }

        internal void Restart(bool recorded, int delay)
        {
            replay = recorded; paused = false; clock = 0;
            heldSince = firstInput = WaitMs = LocalMs = -1;
            Frames = new MoveFrames(map, delay); Correction = 0; CorrectionId = 0;
            Board.ResetMark(); Board.Draw(Frames); Refresh();
        }

        void Layout()
        {
            width = Screen.width; height = Screen.height; safe = Screen.safeArea;
            scale = Mathf.Max(.01f, Mathf.Min(safe.width / 1120, safe.height / 672));
            canvas = new Rect(safe.center.x - 560 * scale, height - safe.center.y - 336 * scale, 1120 * scale, 672 * scale);
            const float cell = 39, left = 34, top = 143;
            float pixels = cell * scale;
            eye.orthographicSize = height / (2 * pixels);
            eye.transform.position = new Vector3((width * .5f - canvas.x - left * scale) / pixels - .5f,
                map.Height - .5f + (canvas.y + top * scale - height * .5f) / pixels, -10);
        }

        static Vector2Int ReadDirection()
        {
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) return Vector2Int.up;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) return Vector2Int.down;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) return Vector2Int.left;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) return Vector2Int.right;
            return Vector2Int.zero;
        }

        void Update()
        {
            if (width != Screen.width || height != Screen.height || safe != Screen.safeArea) Layout();
            if (Input.GetKeyDown(KeyCode.R)) { Restart(true, Frames.Delay); return; }
            if (Input.GetKeyDown(KeyCode.M)) { Restart(false, Frames.Delay); return; }
            if (Input.GetKeyDown(KeyCode.L)) { Restart(replay, (Frames.Delay + 2) % 6); return; }
            if (!replay && Input.GetKeyDown(KeyCode.G)) Frames.RequestClose();
            if (Input.GetKeyDown(KeyCode.Space)) { paused = !paused; Refresh(); }
            if (Done) return;
            if (paused)
            {
                if (!Input.GetKeyDown(KeyCode.N)) return;
                clock = (Frames.Tick + 1) * MoveFrames.TickSeconds;
            }
            else clock += Time.deltaTime;
            var held = replay ? Vector2Int.zero : ReadDirection();
            if (!replay && firstInput < 0)
            {
                if (held == Vector2Int.zero) heldSince = -1;
                else if (heldSince < 0) heldSince = clock;
            }
            int before = Frames.Tick;
            while (!Done && clock + .00000001 >= (Frames.Tick + 1) * MoveFrames.TickSeconds)
                using (TickMarker.Auto()) Advance(held);
            if (Frames.Tick == before) return;
            // 每个 Unity 画面只量一次最终 Sprite 位姿，不把同一 Update 内追帧的中间位置误算成可见起步。
            if (firstInput >= 0)
            {
                Vector2 spawn = (Vector2)Passage.Spawn / Passage.Units;
                if (WaitMs < 0 && Vector2.Distance(Board.Pose(0), spawn) > .001f) WaitMs = (clock - firstInput) * 1000;
                if (LocalMs < 0 && Vector2.Distance(Board.Pose(1), spawn) > .001f) LocalMs = (clock - firstInput) * 1000;
            }
            Refresh();
        }

        void Advance(Vector2Int held)
        {
            int id = Frames.Tick + 1;
            bool sample = !replay || id <= MoveFrames.LastInput;
            var cmd = new Command(id, replay ? MoveFrames.Recording(id) : held);
            if (sample && cmd.Direction != Vector2Int.zero && firstInput < 0) firstInput = replay ? clock : heldSince;
            Vector2 old = Board.Pose(1);
            int confirmed = Frames.Local.Confirmed;
            bool predicted = Frames.Local.Pending != 0;
            Frames.Deliver(sample, cmd, replay);
            if (predicted && Frames.Local.Confirmed != confirmed)
            {
                Board.SetLocal(Frames.Local.Display);
                Vector2 rebased = Board.Pose(1);
                float distance = Vector2.Distance(old, rebased);
                if (distance > .001f)
                {
                    Correction = distance; CorrectionId = Frames.Local.Confirmed;
                    Board.Mark(old, rebased);
                }
            }
            if (sample) Frames.Local.Sample(cmd);
            Board.Draw(Frames);
        }

        internal float Error(int lane) => Vector2.Distance(Board.Pose(lane), (Vector2)Frames.Authority / Passage.Units);
        static string Stamp(double ms) => ms < 0 ? "--" : ms.ToString("F0");
        void Refresh()
        {
            var f = Frames;
            feed = $"{(replay ? "RECORDED" : "MANUAL")}    /    {f.Delay * 50} ms one way    /    {f.Delay * 100} ms RTT";
            progress = $"CLOCK   {f.Tick:00}      /      SEALED   {f.Sealed:00}      /      ACK   {f.Wait.Confirmed:00}";
            waitLine = $"CONFIRMED #{f.Wait.Confirmed:00}     /     GATE {(f.Wait.Closed ? "SHUT" : "OPEN")}";
            localLine = $"{f.Local.Pending:00} PENDING     /     GATE {(f.Local.Closed ? "SHUT" : "OPEN")}";
            latency = $"{Stamp(WaitMs)}   /   {Stamp(LocalMs)} ms";
            correction = $"{Correction:F3} cells";
            correctionNote = CorrectionId == 0 ? "no rejected displacement" : $"X   rejected pose at ACK #{CorrectionId}";
            errors = $"{Error(0):F3}   /   {Error(1):F3}";
            phase = Done ? "Settled   /   all frames confirmed" : f.ServerClosed && !f.Local.Closed ? "Gate sealed   /   confirmation in flight" :
                f.Local.Closed ? "Gate confirmed   /   suffix replayed" : replay ? "Straight   /   turn   /   approach gate" : "Drive both views with one input";
            controls = "R  replay      M  manual      WASD / arrows  drive      G  close gate      L  cycle delay      " +
                (paused ? "SPACE  resume     N  +1 tick" : "SPACE  pause     N  step when paused");
        }

        static void Fill(float x, float y, float w, float h, Color32 color)
        {
            GUI.color = color; GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture); GUI.color = Color.white;
        }
        void Label(int x, int y, int w, int size, string text, Color32 color, bool bold = false)
        {
            var style = bold ? strong : regular; style.fontSize = size; style.normal.textColor = color;
            GUI.Label(new Rect(x, y, w, size + 8), text, style);
        }
        void Card(int x, int w, string title, string value, string caption, Color32 color)
        {
            Fill(x, 512, w, 83, Panel); Fill(x, 512, 3, 83, color);
            Label(x + 13, 518, w - 20, 12, title, Muted, true);
            Label(x + 12, 536, w - 18, 24, value, Paper, true);
            Label(x + 13, 572, w - 20, 14, caption, color);
        }
        void OnGUI()
        {
            if (Frames == null || Event.current.type != EventType.Repaint) return;
            if (regular == null)
            {
                regular = new GUIStyle(GUI.skin.label) { padding = new RectOffset(), wordWrap = false };
                strong = new GUIStyle(regular) { fontStyle = FontStyle.Bold };
            }
            var matrix = GUI.matrix; var tint = GUI.color;
            GUI.matrix = Matrix4x4.TRS(canvas.position, Quaternion.identity, new Vector3(scale, scale, 1));
            Label(34, 12, 620, 13, "FIELD SYSTEMS     /     VOL. III : 01     /     LOCKSTEP MOVEMENT", Mint, true);
            Label(32, 30, 550, 32, "Move before confirmation", Paper, true);
            Label(603, 19, 490, 17, feed, Paper, true);
            Label(603, 45, 490, 14, progress, Muted);
            Fill(34, 80, 1053, 1, Line);
            Label(34, 93, 220, 22, "A   Wait for frame", Amber, true);
            Label(34, 122, 490, 13, waitLine, Muted);
            Label(580, 93, 485, 22, "B   Local preview", Mint, true);
            Label(580, 122, 490, 13, localLine, Muted);
            Card(34, 332, "01    /    VISIBLE START", latency, "wait  /  preview   (simulation time)", Amber);
            Card(378, 327, "02    /    LAST CORRECTION", correction, correctionNote, Coral);
            Card(717, 370, "03    /    ERROR TO AUTHORITY", errors, "wait  /  preview   (cells)", Mint);
            Label(34, 603, 550, 17, phase, Paper, true);
            Label(580, 605, 510, 15, "White ring: confirmed pose     /     Cross: rejected preview", Muted);
            Fill(34, 634, 1053, 1, Line);
            Label(34, 642, 1035, 15, controls, Paper);
            GUI.matrix = matrix; GUI.color = tint;
        }

        void OnDestroy() => Board?.Dispose();
    }
}
