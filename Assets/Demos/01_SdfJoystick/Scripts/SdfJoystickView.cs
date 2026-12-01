using UnityEngine;

namespace TXYDome.SdfJoystick
{
    /// <summary>仅呈现实验：地图、圆、净空线与朝外的法线都用同一把世界单位标尺绘制。</summary>
    public sealed class SdfJoystickView : MonoBehaviour
    {
        static readonly Color Ink = new Color32(14, 26, 34, 255), Panel = new Color32(23, 42, 52, 255),
            Grid = new Color32(43, 68, 79, 255), Wall = new Color32(108, 139, 151, 255),
            Paper = new Color32(229, 243, 244, 255), Mint = new Color32(92, 230, 196, 255),
            Amber = new Color32(255, 195, 91, 255);
        static readonly string[] Stations = { "01   FLAT", "02   CORNER", "03   THIN" };
        static readonly string[] Cues = { "Push right, then up-right.", "Hold down-left, then release.", "Hold Shift + right." };
        public const float PadRadius = 45f;
        SdfJoystickDemo demo;
        Texture2D disc;
        GUIStyle label;
        int lastGap = int.MinValue;
        string gapText;

        // 把安全区统一映射到逻辑像素；命中测试作相反变换，旋转或缩放后摇杆仍然对齐。
        float Scale
        {
            get
            {
                Rect safe = Screen.safeArea;
                return Mathf.Max(0.01f, Mathf.Min(safe.width / (safe.width < safe.height ? 520f : 920f), safe.height / 540f));
            }
        }
        float Width => Screen.safeArea.width / Scale;
        float Height => Screen.safeArea.height / Scale;
        public Vector2 PadCenter => new Vector2(76f, Height - 73f);
        public Vector2 ToPanel(Vector2 screen) =>
            new Vector2(screen.x - Screen.safeArea.xMin, Screen.safeArea.yMax - screen.y) / Scale;
        public Rect StationButton(int i)
        {
            float w = Mathf.Min(128f, (Width - 196f) / 3f);
            return new Rect(151f + i * (w + 5f), Height - 103f, w, 37f);
        }

        void Awake()
        {
            demo = GetComponent<SdfJoystickDemo>();
            const int size = 96;
            disc = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).magnitude;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(size / 2f - d));
                }
            disc.SetPixels32(pixels);
            disc.Apply(false, true);
        }
        void OnDestroy() { if (disc != null) Destroy(disc); }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || demo.Walls == null) return;
            if (label == null) label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset() };
            Matrix4x4 oldMatrix = GUI.matrix;
            Color oldColor = GUI.color;
            Rect safe = Screen.safeArea;
            float scale = Scale, w = Width, h = Height;
            GUI.matrix = Matrix4x4.TRS(new Vector3(safe.xMin, Screen.height - safe.yMax), Quaternion.identity, new Vector3(scale, scale, 1f));
            Fill(new Rect(0, 0, w, h), Ink);
            Text(new Rect(22, 8, w - 44, 20), "FIELD NOTES    /    MOVEMENT LAB     001", 12, Mint);
            Text(new Rect(22, 29, w - 44, 38), "Signed distance  /  Joystick", 28, Paper, true);

            Rect world = demo.Arena;
            float unit = Mathf.Min((w - 44f) / world.width, (h - 232f) / world.height);
            Rect map = new Rect((w - world.width * unit) / 2f, 76f + (h - 232f - world.height * unit) / 2f,
                world.width * unit, world.height * unit);
            Fill(map, Panel);
            for (float x = Mathf.Ceil(world.xMin); x < world.xMax; x++)
                Fill(new Rect(map.x + (x - world.xMin) * unit, map.y, 1f, map.height), Grid);
            for (float y = Mathf.Ceil(world.yMin); y < world.yMax; y++)
                Fill(new Rect(map.x, map.y + (world.yMax - y) * unit, map.width, 1f), Grid);
            foreach (Rect wall in demo.Walls)
                Fill(new Rect(map.x + (wall.xMin - world.xMin) * unit, map.y + (world.yMax - wall.yMax) * unit,
                    wall.width * unit, wall.height * unit), Wall);

            Vector2 p = new Vector2(map.x + (demo.Position.x - world.xMin) * unit, map.y + (world.yMax - demo.Position.y) * unit);
            Vector2 normal = new Vector2(demo.Contact.Normal.x, -demo.Contact.Normal.y);
            float radius = demo.Radius * unit;
            Vector2 near = p - normal * radius, onWall = near - normal * (demo.Contact.Distance * unit);
            Line(near, onWall, 2f, Mint);
            Circle(onWall, 3f, Mint);
            Circle(p, radius, Paper);
            Circle(p, radius - 2f, Amber);
            // 净空贴墙时几乎看不见，法线用固定长度箭头单独显示；箭长不代表距离。
            Vector2 tip = p + normal * (radius + 18f);
            Line(p, tip, 2f, Amber);
            Vector2 wing = new Vector2(-normal.y, normal.x) * 4f;
            Line(tip, tip - 7f * normal + wing, 2f, Amber);
            Line(tip, tip - 7f * normal - wing, 2f, Amber);

            Fill(new Rect(16f, h - 144f, w - 32f, 129f), Panel);
            Circle(PadCenter, PadRadius, Wall);
            Circle(PadCenter, PadRadius - 2f, Ink);
            Vector2 travel = new Vector2(demo.Stick.x, -demo.Stick.y) * (PadRadius - 12f);
            Circle(PadCenter + travel, 12f, Mint);
            int gap = Mathf.RoundToInt(demo.Contact.Distance * 1000f);
            if (gap != lastGap) { gapText = "CLEARANCE   " + (gap / 1000f).ToString("F3") + " u"; lastGap = gap; }
            Text(new Rect(151f, h - 138f, 205f, 28f), gapText, 18, Mint, true);
            Text(new Rect(360f, h - 138f, w - 380f, 28f), "NORMAL  /  arrow", 14, Amber);
            for (int i = 0; i < Stations.Length; i++)
            {
                Rect button = StationButton(i);
                Fill(button, demo.Station == i ? Mint : Grid);
                button.x += 8f;
                Text(button, Stations[i], 14, demo.Station == i ? Ink : Paper, true);
            }
            Text(new Rect(151f, h - 65f, w - 172f, 24f), Cues[demo.Station], 16, Paper);
            Text(new Rect(151f, h - 42f, w - 172f, 21f), "WASD / arrows   |   drag pad   |   R reset", 13, Paper);
            GUI.color = oldColor;
            GUI.matrix = oldMatrix;
        }

        void Text(Rect rect, string text, int size, Color color, bool bold = false)
        {
            GUI.color = Color.white;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.normal.textColor = color;
            GUI.Label(rect, text, label);
        }
        static void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); }
        void Circle(Vector2 p, float r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(new Rect(p.x - r, p.y - r, r * 2f, r * 2f), disc);
        }
        static void Line(Vector2 a, Vector2 b, float thickness, Color color)
        {
            Matrix4x4 saved = GUI.matrix;
            Vector2 d = b - a;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            Fill(new Rect(a.x, a.y - thickness / 2f, d.magnitude, thickness), color);
            GUI.matrix = saved;
        }
    }
}
