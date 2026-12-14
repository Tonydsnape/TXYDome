using UnityEngine;

namespace TXYDome.VolumeII
{
    [RequireComponent(typeof(Camera))]
    public abstract class CourseLab : MonoBehaviour
    {
        public TraversalCourse course;
        protected static readonly Color Mint = new Color32(64, 233, 190, 255),
            Gold = new Color32(255, 195, 72, 255), Coral = new Color32(255, 109, 94, 255),
            Blue = new Color32(94, 186, 239, 255);
        Camera view;
        Material lineMaterial;
        Transform visualRoot;
        GUIStyle text;
        protected abstract string Heading { get; }
        protected abstract void Panel();

        protected virtual void Awake()
        {
            view = GetComponent<Camera>();
            visualRoot = new GameObject("Experiment markers (no physics)").transform;
            lineMaterial = new Material(Shader.Find("Sprites/Default"));
        }

        protected virtual void OnDestroy()
        {
            if (lineMaterial) Destroy(lineMaterial);
            if (visualRoot) Destroy(visualRoot.gameObject);
        }

        protected Transform Shape(string label, PrimitiveType mesh, Vector3 size, Color tint)
        {
            var go = GameObject.CreatePrimitive(mesh);
            go.name = label;
            go.layer = 2;
            var collider = go.GetComponent<Collider>();
            if (collider) { collider.enabled = false; Destroy(collider); }
            go.transform.SetParent(visualRoot, false);
            go.transform.localScale = size;
            var props = new MaterialPropertyBlock();
            props.SetColor("_Color", tint);
            go.GetComponent<Renderer>().SetPropertyBlock(props);
            return go.transform;
        }

        protected LineRenderer Stroke(string label, Color tint, float width, int count = 2)
        {
            var go = new GameObject(label);
            go.transform.SetParent(visualRoot, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = lineMaterial;
            line.startColor = line.endColor = tint;
            line.startWidth = line.endWidth = width;
            line.positionCount = count;
            return line;
        }

        protected static void Segment(LineRenderer line, Vector3 a, Vector3 b)
        {
            line.SetPosition(0, a); line.SetPosition(1, b);
        }

        static float UiScale => Mathf.Min(Screen.width / 900f, Screen.height / 510f);

        protected void Frame(Vector3 focus, Vector3 offset, float size)
        {
            float band = 142f * UiScale / Screen.height;
            view.rect = new Rect(0, band, 1, 1 - band);
            view.orthographicSize = Mathf.Max(size, size * 1.65f / view.aspect);
            view.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
        }

        protected void OnGUI()
        {
            var matrix = GUI.matrix;
            Color old = GUI.color;
            float s = UiScale;
            GUI.matrix = Matrix4x4.TRS(new Vector3(0, Screen.height - 142*s, 0), Quaternion.identity, new Vector3(s,s,1));
            GUI.color = new Color32(18, 33, 45, 255);
            GUI.DrawTexture(new Rect(0, 0, Screen.width/s, 143), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.matrix *= Matrix4x4.Translate(new Vector3((Screen.width/s-900)*.5f, 0, 0));
            if (text == null) text = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft };
            Label(6, Heading, 19, Mint);
            Panel();
            GUI.color = old; GUI.matrix = matrix;
        }

        protected void Label(int y, string value, int font = 15, Color? color = null)
        {
            text.fontSize = font;
            text.normal.textColor = color ?? Color.white;
            GUI.Label(new Rect(14, y, 874, 25), value, text);
        }

        protected static bool Button(int x, int w, string value) =>
            GUI.Button(new Rect(x, 101, w, 31), value);
    }
}
