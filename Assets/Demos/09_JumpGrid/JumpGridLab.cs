using TXYDome.PhysicsLab;
using UnityEngine;
using static TXYDome.PhysicsLab.LabCanvas;

namespace TXYDome.JumpGrid
{
    public sealed class JumpGridLab : MonoBehaviour
    {
        [SerializeField] Layout[] layouts;
        public int MapCount => layouts.Length;
        public GridMap CreateMap(int index) => new GridMap(layouts[index].rows);
        public GridMap Map { get; private set; }
        public SearchResult AStar { get; private set; }
        public SearchResult Jps { get; private set; }
        readonly LabCanvas canvas = new LabCanvas();
        int selected;
        Vector2Int start, goal;

        void OnEnable() => Select(0);
        public void Select(int index)
        {
            selected = index; Map = CreateMap(index); start = Map.Start; goal = Map.Goal; Solve();
        }
        public bool PlaceEndpoint(Vector2Int p, bool placeStart)
        {
            if (!Map.Open(p.x, p.y)) return false;
            if (placeStart) start = p; else goal = p;
            Solve();
            return true;
        }
        void Solve()
        {
            AStar = GridSearch.Find(Map, start, goal, false);
            Jps = GridSearch.Find(Map, start, goal, true);
        }
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Tab)) Select((selected + 1) % MapCount);
            if (Input.GetKeyDown(KeyCode.R)) Select(selected);
        }
        void DrawBoard(float left, string title, SearchResult route, bool jumps)
        {
            Fill(left, 84, 405, 304, Panel);
            canvas.Text(left + 15, 89, 373, 27, title, 18, jumps ? Gold : Mint, true);
            float cell = Mathf.Min(372f / Map.Width, 226f / Map.Height);
            float ox = left + (405 - Map.Width * cell) / 2, oy = 128 + (226 - Map.Height * cell) / 2;
            // 地图只在 Repaint 绘制；颜色层从墙/地面、已展开格到路径和跳点逐层覆盖。
            if (Event.current.type == EventType.Repaint)
            {
                for (int y = 0; y < Map.Height; y++)
                for (int x = 0; x < Map.Width; x++)
                    Fill(ox + x * cell, oy + y * cell, cell - 1, cell - 1, Map.Open(x, y) ? Ink : Muted);
                foreach (var p in route.Expanded) Fill(ox + p.x * cell, oy + p.y * cell, cell - 1, cell - 1, GridInk);
                Vector2 Center(Vector2Int p) => new Vector2(ox + (p.x + .5f) * cell, oy + (p.y + .5f) * cell);
                for (int i = 1; i < route.Path.Count; i++) Line(Center(route.Path[i - 1]), Center(route.Path[i]), 3, jumps ? Gold : Mint);
                if (jumps) foreach (var p in route.Waypoints)
                {
                    Vector2 c = Center(p); Fill(c.x - 3, c.y - 3, 6, 6, Paper);
                }
                Vector2 a = Center(start), b = Center(goal);
                Fill(a.x - 5, a.y - 5, 10, 10, Mint); Fill(b.x - 4, b.y - 4, 8, 8, Gold);
            }
            var e = Event.current;
            if (e.type == EventType.MouseDown && (e.button == 0 || e.button == 1) && new Rect(ox, oy, cell * Map.Width, cell * Map.Height).Contains(e.mousePosition))
            {
                int x = Mathf.FloorToInt((e.mousePosition.x - ox) / cell), y = Mathf.FloorToInt((e.mousePosition.y - oy) / cell);
                PlaceEndpoint(new Vector2Int(x, y), e.button == 1);
                e.Use();
            }
            canvas.Text(left + 14, 354, 382, 29, $"{(route.Cost < 0 ? "No route" : "Cost " + route.Cost)}     Expanded {route.Expanded.Count}     Scanned {route.Probes}", 16, Paper);
        }
        void OnGUI()
        {
            canvas.Begin("CH. 09", "Jump point survey  /  " + layouts[selected].title, "FIELD NOTES    /    AI & SYSTEMS");
            DrawBoard(24, "01   A*   /   adjacent cells", AStar, false);
            DrawBoard(451, "02   JPS   /   directional jumps", Jps, true);
            canvas.Text(24, 391, 840, 24, "Teal start  /  amber goal     |     Gray walls, blue expanded cells, white JPS waypoints on the chosen path", 14, Muted);
            canvas.Text(24, 415, 840, 24, "Left click: goal    /    Right click: start    /    Diagonal needs one open side    /    Step costs: 10, 14", 14, Paper);
            GUI.color = Color.white;
            if (GUI.Button(new Rect(24, 450, 213, 30), "Tab   Next map")) Select((selected + 1) % MapCount);
            if (GUI.Button(new Rect(250, 450, 215, 30), "R   Restore endpoints")) Select(selected);
            canvas.End();
        }
    }
}
