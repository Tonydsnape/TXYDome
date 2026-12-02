using UnityEngine;

namespace TXYDome.PhysicsLab
{
    // 三个实验共用一张逻辑画布；缩放只影响显示，不改变路径、船或体素的物理单位。
    public sealed class LabCanvas
    {
        public static readonly Color Ink = new Color32(14, 26, 34, 255), Panel = new Color32(23, 42, 52, 255),
            GridInk = new Color32(52, 77, 89, 255), Muted = new Color32(158, 182, 190, 255),
            Paper = new Color32(231, 244, 241, 255), Mint = new Color32(92, 230, 196, 255), Gold = new Color32(255, 195, 91, 255);
        GUIStyle style;
        Matrix4x4 matrix;
        Color tint;

        public void Begin(string chapter, string title) => Begin(chapter, title, "FIELD NOTES    /    GAME PHYSICS");

        public void Begin(string chapter, string title, string series)
        {
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset() };
            matrix = GUI.matrix;
            tint = GUI.color;
            Rect safe = Screen.safeArea;
            float s = Mathf.Min(safe.width / 880f, safe.height / 500f);
            GUI.matrix = Matrix4x4.TRS(new Vector3(safe.center.x - 440 * s, Screen.height - safe.center.y - 250 * s), Quaternion.identity, new Vector3(s, s, 1));
            Fill(0, 0, 880, 500, Ink);
            Text(24, 9, 240, 22, series, 13, Mint);
            Text(265, 9, 100, 22, chapter, 13, Mint);
            Text(24, 32, 832, 40, title, 30, Paper, true);
        }

        public void End() { GUI.color = tint; GUI.matrix = matrix; }

        public void Text(float x, float y, float w, float h, string text, int size, Color color, bool bold = false)
        {
            GUI.color = Color.white;
            style.fontSize = size;
            style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            style.normal.textColor = color;
            GUI.Label(new Rect(x, y, w, h), text, style);
        }

        public static void Fill(float x, float y, float w, float h, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
        }

        public static void Line(Vector2 a, Vector2 b, float thickness, Color color)
        {
            Matrix4x4 saved = GUI.matrix;
            Vector2 d = b - a;
            // 先在逻辑坐标系里把横条旋转、平移到起点，最后才施加画布的缩放和留白。
            GUI.matrix = saved * Matrix4x4.TRS(a, Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x)*Mathf.Rad2Deg), Vector3.one);
            Fill(0, -thickness * 0.5f, d.magnitude, thickness, color);
            GUI.matrix = saved;
        }
    }
}
