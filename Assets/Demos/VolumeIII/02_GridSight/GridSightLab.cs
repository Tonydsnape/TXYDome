using Unity.Profiling;
using UnityEngine;
using static TXYDome.VolumeIII.GridSight.SightBoard;

namespace TXYDome.VolumeIII.GridSight
{
    [RequireComponent(typeof(Camera))]
    public sealed class GridSightLab : MonoBehaviour
    {
        [SerializeField] TextAsset terrain;
        [SerializeField, Min(1)] int sightRadius = 5;
        internal SightGrid Grid { get; private set; }
        internal SightBoard Board { get; private set; }
        Camera view;
        static readonly ProfilerMarker Bake = new ProfilerMarker("III02.BakeSight"), Step = new ProfilerMarker("III02.StepAndDraw");
        static readonly Color32 Paper = RGB(0xe4f0e9), Muted = RGB(0xa2b9ba), Panel = RGB(0x1d313e), Line = RGB(0x36505b);
        const float MapLeft = 59, MapTop = 118, MapW = 676, MapH = 468;
        float scale, cell, mapX, mapY;
        Rect safe, bounds;
        int screenHeight, screenWidth;
        GUIStyle regular, bold;
        string[] columns, rows;
        string status, signal, aPos, bPos, report, counts;

        void Awake()
        {
            view = GetComponent<Camera>();
            using (Bake.Auto()) Grid = new SightGrid(terrain.text, sightRadius);
            Board = new SightBoard(Grid);
            columns = Coordinates(Grid.Width); rows = Coordinates(Grid.Height);
            Layout(); Refresh();
        }

        static string[] Coordinates(int length)
        {
            var items = new string[length];
            for (int i = 0; i < length; i++) items[i] = i.ToString("00");
            return items;
        }

        void Layout()
        {
            screenWidth = Screen.width; screenHeight = Screen.height; safe = Screen.safeArea;
            scale = Mathf.Max(.01f, Mathf.Min(safe.width / 1080, safe.height / 652));
            bounds = new Rect(safe.center.x - 540 * scale, Screen.height - safe.center.y - 326 * scale, 1080 * scale, 652 * scale);
            cell = Mathf.Min(MapW / Grid.Width, MapH / Grid.Height);
            mapX = MapLeft + (MapW - cell * Grid.Width) / 2;
            mapY = MapTop + (MapH - cell * Grid.Height) / 2;
            float pixels = cell * scale;
            view.orthographicSize = Screen.height / (2 * pixels);
            view.transform.position = new Vector3((Screen.width * .5f - bounds.x - mapX * scale) / pixels - .5f,
                Grid.Height - .5f + (bounds.y + mapY * scale - Screen.height * .5f) / pixels, -10);
        }

        internal bool Move(int who, Vector2Int dir)
        {
            using (Step.Auto())
            {
                if (!Grid.Move(who, dir)) return false;
                Refresh(); return true;
            }
        }

        internal void Restart() { Grid.Reset(); Refresh(); }

        void Refresh()
        {
            Board.Refresh();
            aPos = Coordinate(Grid.Scout(0)); bPos = Coordinate(Grid.Scout(1));
            int now = 0, remembered = 0;
            for (int y = 0; y < Grid.Height; y++)
            for (int x = 0; x < Grid.Width; x++)
            {
                var state = Grid.State(new Vector2Int(x, y));
                if (state == Fog.Live) now++;
                if (state == Fog.Memory) remembered++;
            }
            counts = $"{now} live  /  {remembered} in memory";
            bool a = Grid.SeesFrom(Grid.Scout(0), Grid.Target), b = Grid.SeesFrom(Grid.Scout(1), Grid.Target);
            status = a && b ? "Dual contact" : a || b ? "Contact locked" : "No contact";
            signal = a && b ? "A + B  /  2 observers" : a ? "A  /  1 observer" : b ? "B  /  1 observer" : "0 observers";
            report = a && b ? "Pull A back. Keep B on watch." : a ? "Bring B south to share contact." :
                b ? "Pull B back to test map memory." : Grid.State(Grid.Target) == Fog.Memory ?
                "Ground retained. Signal lost." : "Move A north to the breach.";
        }

        static string Coordinate(Vector2Int p) => $"{p.x:00} : {p.y:00}";
        static Vector2Int Direction(KeyCode up, KeyCode left, KeyCode down, KeyCode right)
        {
            if (Input.GetKeyDown(up)) return Vector2Int.up;
            if (Input.GetKeyDown(left)) return Vector2Int.left;
            if (Input.GetKeyDown(down)) return Vector2Int.down;
            if (Input.GetKeyDown(right)) return Vector2Int.right;
            return Vector2Int.zero;
        }

        void Update()
        {
            if (screenWidth != Screen.width || screenHeight != Screen.height || safe != Screen.safeArea) Layout();
            if (Input.GetKeyDown(KeyCode.R)) { Restart(); return; }
            var a = Direction(KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D);
            var b = Direction(KeyCode.UpArrow, KeyCode.LeftArrow, KeyCode.DownArrow, KeyCode.RightArrow);
            if (a != Vector2Int.zero) Move(0, a);
            if (b != Vector2Int.zero) Move(1, b);
        }

        void OnDestroy() => Board?.Dispose();

        static void Fill(float x, float y, float w, float h, Color32 tint)
        {
            GUI.color = tint;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void Text(float x, float y, float w, int size, string value, Color32 color, bool strong = false)
        {
            var style = strong ? bold : regular;
            style.fontSize = size; style.normal.textColor = color;
            GUI.Label(new Rect(x, y, w, size + 8), value, style);
        }

        void KeyRow(int y, Color32 color, string unit, string control, string position)
        {
            Fill(780, y, 4, 42, color);
            Text(794, y - 2, 142, 17, unit, Paper, true);
            Text(794, y + 20, 134, 13, control, Muted);
            Text(962, y + 4, 82, 17, position, color, true);
        }

        void Swatch(int x, Color32 color, string caption)
        {
            Fill(x, 615, 16, 16, Line); Fill(x + 2, 617, 12, 12, color);
            Text(x + 22, 612, 160, 15, caption, Paper);
        }

        void OnGUI()
        {
            if (Grid == null || Event.current.type != EventType.Repaint) return;
            if (regular == null)
            {
                regular = new GUIStyle(GUI.skin.label) { padding = new RectOffset(), wordWrap = false };
                bold = new GUIStyle(regular) { fontStyle = FontStyle.Bold };
            }
            var matrix = GUI.matrix; var tint = GUI.color;
            GUI.matrix = Matrix4x4.TRS(bounds.position, Quaternion.identity, new Vector3(scale, scale, 1));
            Fill(26, 22, 4, 44, Cyan);
            Text(41, 16, 510, 13, "FIELD SYSTEMS     /     VOLUME III     /     GRID VISIBILITY", Cyan, true);
            Text(40, 32, 620, 35, "Passage relay", Paper, true);
            Text(778, 29, 270, 18, "02     /     RECONNAISSANCE", Muted, true);
            Fill(26, 80, 1028, 1, Line);
            for (int x = 0; x < columns.Length; x++) Text(mapX + cell * (x + .5f) - 8, mapY - 23, 24, 13, columns[x], Muted);
            for (int y = 0; y < rows.Length; y++) Text(mapX - 28, mapY + cell * (rows.Length - y - .5f) - 9, 24, 13, rows[y], Muted);
            Fill(758, 99, 296, 487, Panel);
            Text(780, 118, 250, 13, "01     /     BEACON UPLINK", Muted, true);
            bool found = Board.Beacon.enabled;
            Text(779, 147, 260, 29, status, found ? Coral : Paper, true);
            Text(781, 191, 257, 16, signal, found ? Coral : Muted);
            Fill(780, 230, 251, 1, Line);
            Text(780, 250, 250, 13, "02     /     FIELD TEAM", Muted, true);
            KeyRow(290, Amber, "ALPHA", "W A S D", aPos);
            KeyRow(350, Cyan, "BRAVO", "Arrow keys", bPos);
            Fill(780, 409, 251, 1, Line);
            Text(780, 430, 250, 13, "03     /     FIELD NOTES", Muted, true);
            Text(780, 460, 270, 16, report, Paper);
            Text(780, 508, 256, 16, counts, Muted);
            Text(780, 549, 250, 15, "[ R ]   Restart survey", Cyan, true);
            Fill(26, 601, 1028, 1, Line);
            Swatch(59, Live, "In sight"); Swatch(195, Memory, "Remembered"); Swatch(365, Unknown, "Unsurveyed");
            Text(778, 613, 274, 14, "NORTH  +Y      /      EAST  +X", Muted, true);
            GUI.matrix = matrix; GUI.color = tint;
        }
    }
}
