using UnityEngine;

namespace TXYDome.VolumeII
{
    public sealed class AreaLightLab : CourseLab
    {
        [SerializeField] Shader benchShader;
        static readonly Vector3 Center = new Vector3(0,3.55f,.85f);
        static readonly Vector3 ShortAxis = new Vector3(0,-1,1).normalized;
        static readonly Vector3 EmitNormal = Vector3.Cross(Vector3.right,ShortAxis);
        const int DefaultStep = 4;
        Material bench;
        Transform face, backing, point;
        readonly Transform[] samples = new Transform[3];
        readonly string[] tags = { "A    SATIN    /    .38", "B    GLOSS    /    .24", "C    ROUGH    /    .62" };
        Camera cam;
        GUIStyle tagStyle;
        int step, screenW, screenH;
        bool area;
        string status;
        protected override string Heading => "VOLUME II    /    05       |       Finite emitter bench";

        protected override void Awake()
        {
            base.Awake();
            cam = GetComponent<Camera>();
            bench = new Material(benchShader);
            bench.SetVector("_Emitter",Center);
            bench.SetVector("_EmitNormal",EmitNormal);
            Surface("Diffuse deck",PrimitiveType.Cube,new Vector3(0,-.12f,0),new Vector3(8.7f,.24f,5.3f),
                new Vector3(.20f,.30f,.31f),1,0);
            var enamel = new Vector3(.065f,.095f,.125f);
            Surface("Plinth",PrimitiveType.Cube,new Vector3(0,-.35f,0),new Vector3(8.54f,.24f,5.14f),enamel,.52f,.18f);
            float[] roughness = { .38f,.24f,.62f };
            for (int i=0; i<samples.Length; i++)
            {
                float x = (i-1)*2.22f;
                Surface("Sample mount "+i,PrimitiveType.Cylinder,new Vector3(x,.08f,-.2f),
                    new Vector3(1.7f,.08f,1.7f),enamel,.54f,.16f);
                samples[i] = Surface("Sample "+tags[i],PrimitiveType.Sphere,new Vector3(x,1f,-.2f),
                    Vector3.one*1.68f,new Vector3(.075f,.16f,.20f),roughness[i],.5f);
            }
            // 灯牌与采样矩形共用中心和两条轴；即使移除灯牌，着色结果也不依赖它。
            var rotation = Quaternion.LookRotation(EmitNormal,ShortAxis);
            backing = Surface("Housing",PrimitiveType.Cube,Center-EmitNormal*.065f,Vector3.one,enamel,.5f,.14f);
            face = Surface("Rectangular aperture",PrimitiveType.Cube,Center,Vector3.one,Vector3.one,1,0,true);
            backing.rotation = face.rotation = rotation;
            point = Surface("Point indicator",PrimitiveType.Sphere,Center,Vector3.one*.145f,Vector3.one,1,0,true);
            FitCamera(); ResetBench();
        }

        Transform Surface(string label, PrimitiveType shape, Vector3 position, Vector3 size,
            Vector3 pigment, float roughness, float specular, bool indicator=false)
        {
            var t = Shape(label,shape,size,Color.white);
            t.position = position;
            var renderer = t.GetComponent<Renderer>();
            renderer.sharedMaterial = bench;
            var props = new MaterialPropertyBlock();
            props.SetVector("_Pigment",pigment);
            props.SetVector("_Finish",new Vector4(2/Mathf.Pow(roughness,4)-2,specular,indicator ? 1 : 0,0));
            renderer.SetPropertyBlock(props);
            return t;
        }
        void FitCamera()
        {
            screenW = Screen.width; screenH = Screen.height;
            Frame(new Vector3(0,1.50f,0),new Vector3(0,3.7f,-9.2f),2.77f);
            cam.orthographicSize = Mathf.Max(2.77f,4.6f/cam.aspect);
        }
        internal void Select(bool rectangle) { area = rectangle; ApplyLamp(); }
        internal void Resize(int delta) { if (area) { step = Mathf.Clamp(step+delta,1,6); ApplyLamp(); } }
        internal void ResetBench() { area = true; step = DefaultStep; ApplyLamp(); }
        void ApplyLamp()
        {
            float w = step*.8f, h = w*.25f;
            if (area) bench.EnableKeyword("RECT_SOURCE"); else bench.DisableKeyword("RECT_SOURCE");
            bench.SetVector("_AxisU",Vector3.right*w); bench.SetVector("_AxisV",ShortAxis*h);
            face.localScale = new Vector3(w,h,.018f);
            backing.localScale = new Vector3(w+.065f,h+.065f,.09f);
            face.gameObject.SetActive(area); backing.gameObject.SetActive(area); point.gameObject.SetActive(!area);
            status = area ? $"RECTANGLE   /   {w:F1} x {h:F1} m       |       100 equal-power patches"
                          : "POINT   /   zero extent       |       1 sample at the same center";
        }
        void Update()
        {
            if (screenW != Screen.width || screenH != Screen.height) FitCamera();
            if (Input.GetKeyDown(KeyCode.Alpha1)) Select(false);
            if (Input.GetKeyDown(KeyCode.Alpha2)) Select(true);
            if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus)) Resize(1);
            if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus)) Resize(-1);
            if (Input.GetKeyDown(KeyCode.R)) ResetBench();
        }
        protected override void Panel()
        {
            Label(35,status,16,Gold);
            Label(65,"Watch the center highlight and the matte deck.   Fixed power  /  exposure  /  camera    |    No shadows");
            if (Button(14,150,"Point   [1]")) Select(false);
            if (Button(174,150,"Rectangle   [2]")) Select(true);
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && area && step>1;
            if (Button(352,120,"Narrow   [-]")) Resize(-1);
            GUI.enabled = wasEnabled && area && step<6;
            if (Button(482,120,"Widen   [+]")) Resize(1);
            GUI.enabled = wasEnabled;
            if (Button(640,125,"Reset   [R]")) ResetBench();
            if (Event.current.type != EventType.Repaint) return;
            if (tagStyle == null) tagStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            float s = Mathf.Min(Screen.width/900f,Screen.height/510f);
            tagStyle.fontSize = Mathf.Max(8,Mathf.RoundToInt(11*s));
            for (int i=0; i<samples.Length; i++)
            {
                var p = cam.WorldToScreenPoint(new Vector3(samples[i].position.x,.01f,-1.69f));
                GUI.Label(new Rect(p.x-64*s,Screen.height-p.y-11*s,128*s,22*s),tags[i],tagStyle);
            }
            GUI.matrix = matrix;
        }
        protected override void OnDestroy()
        {
            if (bench) Destroy(bench);
            base.OnDestroy();
        }
    }
}
