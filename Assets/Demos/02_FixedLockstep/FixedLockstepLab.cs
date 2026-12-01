using System;
using UnityEngine;

namespace TXYDome.FixedLockstep
{
    [RequireComponent(typeof(Camera))]
    public sealed partial class FixedLockstepLab : MonoBehaviour
    {
        private readonly byte[] tape = new byte[FlightState.FrameCount];
        private readonly Vector2[] serverTrail = new Vector2[FlightState.FrameCount + 1], clientTrail = new Vector2[FlightState.FrameCount + 1];
        private FlightState server, client;
        private Vector2 boundsMin, boundsMax;
        private bool paused, flipNext;
        private int firstDifference;
        private double credit;
        private string frameText, status, hashes, altitude;
        private GUIStyle title, small, readout, stateLabel, button;
        private static readonly Color Ink = new Color32(14, 26, 34, 255), Panel = new Color32(23, 42, 52, 255),
            Grid = new Color32(45, 70, 82, 255), Mint = new Color32(92, 230, 196, 255), Amber = new Color32(255, 195, 91, 255);

        private void Awake()
        {
            FlightState preview = default;
            for (int i = 0; i < tape.Length; i++)
            {
                tape[i] = FlightState.CommandAt(i);
                preview = preview.Step(tape[i]);
                Vector2 p = Project(preview);
                boundsMin = Vector2.Min(boundsMin, p);
                boundsMax = Vector2.Max(boundsMax, p);
            }
            ResetReplay();
        }

        private void ResetReplay()
        {
            server = client = default;
            firstDifference = 0;
            credit = 0;
            paused = flipNext = false;
            RefreshLabels();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.R)) ResetReplay();
            if (Input.GetKeyDown(KeyCode.Space)) paused = !paused;
            if (Input.GetKeyDown(KeyCode.X)) flipNext = true;
            if (Input.GetKeyDown(KeyCode.N)) { paused = true; Advance(); }
            if (paused || server.Frame == tape.Length) return;
            // 墙钟只决定“何时展示下一帧”，不作为游戏逻辑的输入；追帧有预算但不会跳 tick。
            credit += Time.unscaledDeltaTime * FlightState.TickRate;
            for (int i = 0; i < 8 && credit >= 1 && server.Frame < tape.Length; i++, credit--) Advance();
        }

        private void Advance()
        {
            if (server.Frame >= tape.Length) return;
            byte command = tape[server.Frame];
            // 只篡改客户端本帧转向：观察首次分歧，而不是故意改动某个 hash 伪造失步。
            byte local = flipNext ? (byte)((command & 4) | ((command & 3) == 1 ? 2 : 1)) : command;
            flipNext = false;
            server = server.Step(command);
            client = client.Step(local);
            if (firstDifference == 0 && !server.SameState(client)) firstDifference = server.Frame;
            serverTrail[server.Frame] = Project(server);
            clientTrail[client.Frame] = Project(client);
            RefreshLabels();
        }

        private static Vector2 Project(FlightState s) =>
            new Vector2((float)s.Position.X.ToDouble(), (float)s.Position.Z.ToDouble());

        private static uint Fingerprint(FlightState s)
        {
            Span<byte> data = stackalloc byte[FlightState.ByteSize];
            s.Write(data);
            uint hash = 2166136261u;
            foreach (byte value in data) hash = unchecked((hash ^ value) * 16777619u);
            return hash;
        }

        private void RefreshLabels()
        {
            frameText = $"TICK  {server.Frame:D3} / {tape.Length}     |     {FlightState.TickRate} Hz";
            status = firstDifference == 0 ? "IN SYNC" : $"FIRST MISMATCH   /   TICK {firstDifference:D3}";
            hashes = $"SERVER  {Fingerprint(server):X8}     CLIENT  {Fingerprint(client):X8}";
            altitude = $"Y  /  {server.Position.Y.ToDouble():F3} u";
        }

        private void OnGUI()
        {
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
                small = new GUIStyle(GUI.skin.label) { fontSize = 14 };
                readout = new GUIStyle(small) { fontSize = 17 };
                stateLabel = new GUIStyle(readout) { fontStyle = FontStyle.Bold };
                button = new GUIStyle(GUI.skin.button) { fontSize = 15 };
            }
            Rect safe = Screen.safeArea;
            bool narrow = safe.width < safe.height;
            float w = narrow ? 460 : 780, h = narrow ? 630 : 500;
            float scale = Mathf.Min(safe.width / w, safe.height / h);
            if (scale <= 0) return;
            Matrix4x4 oldMatrix = GUI.matrix;
            Color oldColor = GUI.color;
            GUI.matrix = Matrix4x4.TRS(new Vector3(safe.center.x - w * scale / 2, Screen.height - safe.center.y - h * scale / 2),
                Quaternion.identity, new Vector3(scale, scale, 1));
            Fill(new Rect(0, 0, w, h), Ink);
            Text(18, 12, w - 36, "FIELD NOTES     /     DETERMINISM LAB     002", small, Mint);
            Text(18, 34, w - 36, "Fixed-point flight recorder", title, Color.white);
            Text(18, 78, w - 36, frameText, readout, Color.white);
            Rect map = new Rect(18, 112, w - 36, h - 274);
            Fill(map, Panel);
            for (int i = 1; i < 8; i++) Fill(new Rect(map.x + map.width * i / 8, map.y, 1, map.height), Grid);
            for (int i = 1; i < 5; i++) Fill(new Rect(map.x, map.y + map.height * i / 5, map.width, 1), Grid);
            GUI.BeginGroup(map);
            DrawTrail(serverTrail, server.Frame, map.size, Mint, 9);
            DrawTrail(clientTrail, client.Frame, map.size, Amber, 5);
            GUI.EndGroup();
            Text(26, map.y + 5, w - 52, "XZ  /  TOP VIEW", small, Color.white);
            Text(w - 126, map.y + 5, 110, altitude, small, Color.white);
            Text(18, map.yMax + 6, w - 36, status, stateLabel, firstDifference == 0 ? Mint : Amber);
            Text(18, map.yMax + 34, w - 36, hashes, readout, Color.white);
            float bw = (w - 51) / 4;
            if (Control(0, bw, h, paused ? "Resume" : "Pause")) paused = !paused;
            if (Control(1, bw, h, "Step")) { paused = true; Advance(); }
            if (Control(2, bw, h, "Replay")) ResetReplay();
            if (Control(3, bw, h, flipNext ? "Armed" : "Flip input")) flipNext = true;
            Text(18, h - 42, w - 36, "Mint: server   /   Amber: client   /   Flip one input to compare.", small, Color.white);
            GUI.color = oldColor;
            GUI.matrix = oldMatrix;
        }

        private bool Control(int i, float width, float height, string caption)
        {
            GUI.color = Color.white;
            return GUI.Button(new Rect(18 + i * (width + 5), height - 90, width, 38), caption, button);
        }
        private void DrawTrail(Vector2[] trail, int last, Vector2 size, Color color, float marker)
        {
            Vector2 range = boundsMax - boundsMin;
            float scale = Mathf.Min((size.x - 60) / range.x, (size.y - 56) / range.y);
            Vector2 center = (boundsMin + boundsMax) / 2;
            for (int i = 0; ; i = Mathf.Min(i + 5, last))
            {
                // 只在展示侧投影到 float；任何屏幕坐标都不能回写 FlightState。
                Vector2 delta = (trail[i] - center) * scale;
                Vector2 point = size / 2 + new Vector2(delta.x, -delta.y);
                float dot = i == last ? marker : marker / 2;
                Fill(new Rect(point.x - dot / 2, point.y - dot / 2, dot, dot), color);
                if (i == last) break;
            }
        }
        private static void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); }
        private static void Text(float x, float y, float width, string text, GUIStyle style, Color color)
        {
            GUI.color = color;
            GUI.Label(new Rect(x, y, width, 38), text, style);
        }
    }
}
