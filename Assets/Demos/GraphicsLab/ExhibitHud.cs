using UnityEngine;

namespace TXYDome.GraphicsLab
{
    // HUD 只盖住顶部和底部；中间保留真实 Camera 渲染，不用 GUI 模拟三维模型。
    public sealed class ExhibitHud
    {
        static readonly Color Ink = new Color32(16, 29, 39, 255), Accent = new Color32(106, 234, 207, 255);
        GUIStyle style;
        Matrix4x4 oldMatrix;
        Color oldColor;
        float bottom;

        public void Begin(string chapter, string title, string state)
        {
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft };
            oldMatrix = GUI.matrix;
            oldColor = GUI.color;
            Rect safe = Screen.safeArea;
            float scale = Mathf.Min(safe.width / 900, safe.height / 500);
            bottom = safe.height / scale;
            GUI.matrix = Matrix4x4.TRS(new Vector3(safe.center.x - 450*scale, Screen.height-safe.yMax), Quaternion.identity, new Vector3(scale,scale,1));
            Bar(0, 68); Bar(bottom-88, 88);
            Label(18, 5, 800, 12, "COMPUTER GRAPHICS    /    FIELD LAB      " + chapter, Accent);
            Label(18, 25, 670, 24, title, Color.white);
            Label(682, 30, 210, 14, state, Accent);
        }

        void Bar(float y, float height)
        {
            GUI.color = Ink;
            GUI.DrawTexture(new Rect(0,y,900,height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void Label(float x, float y, float width, int size, string text, Color color)
        {
            style.fontSize = size;
            style.normal.textColor = color;
            GUI.Label(new Rect(x,y,width,size+10), text, style);
        }

        public void Stats(string first, string second)
        {
            Label(18, bottom-85, 865, 16, first, Color.white);
            Label(18, bottom-61, 865, 13, second, Accent);
        }

        public bool Button(float x, float width, string text) => GUI.Button(new Rect(x,bottom-32,width,25),text);
        public void End() { GUI.matrix = oldMatrix; GUI.color = oldColor; }
    }
}
