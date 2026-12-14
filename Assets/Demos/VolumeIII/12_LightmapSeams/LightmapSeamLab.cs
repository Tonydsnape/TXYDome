using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace TXYDome.VolumeIII.LightmapSeams
{
    [RequireComponent(typeof(Camera))]
    public sealed class LightmapSeamLab : MonoBehaviour
    {
        [SerializeField] ComputeShader repair;
        [SerializeField] Shader floorShader;
        internal enum Mode { Compare, Source, Repaired }
        internal Mode Current { get; private set; }
        internal AtlasReadings Readings { get; private set; }
        internal SeamTopology.Pair[] Pairs { get; private set; }
        internal MeshRenderer Left { get; private set; }
        MeshRenderer right;
        Mesh floor;
        Texture2D source;
        RenderTexture result;
        Material original, corrected;
        Camera eye;
        bool guides;
        const float Width = 1200, Height = 700, PixelsPerUnit = 133;
        static readonly Color Ink = new Color32(228,237,239,255), Muted = new Color32(170,189,201,255),
            Mint = new Color32(115,228,204,255), Amber = new Color32(255,192,113,255), Rule = new Color32(59,79,91,255);
        GUIStyle text, bold;
        string seamValue, shadowValue, exteriorValue, pairLabel;
        int lastW, lastH;

        void Awake()
        {
            if (!SystemInfo.supportsComputeShaders || !SystemInfo.IsFormatSupported(GraphicsFormat.R8G8B8A8_UNorm, FormatUsage.LoadStore))
                throw new NotSupportedException("III12 requires compute shaders and a writable RGBA8 UNorm texture.");
            eye = GetComponent<Camera>();
            floor = FloorFixture.MakeMesh(); source = FloorFixture.MakeSource();
            Pairs = SeamTopology.FromMesh(floor, source.width);
            var desc = new RenderTextureDescriptor(source.width, source.height, GraphicsFormat.R8G8B8A8_UNorm, 0) {
                enableRandomWrite = true, msaaSamples = 1 };
            result = new RenderTexture(desc) { name = "GPU repaired irradiance", filterMode = source.filterMode, wrapMode = source.wrapMode };
            if (!result.Create()) throw new InvalidOperationException("Could not allocate repair target.");
            Graphics.CopyTexture(source, result);
            using (var buffer = new ComputeBuffer(Pairs.Length, Marshal.SizeOf<SeamTopology.Pair>()))
            {
                buffer.SetData(Pairs);
                int k = repair.FindKernel("Repair");
                repair.SetBuffer(k,"_Pairs",buffer); repair.SetTexture(k,"_Source",source); repair.SetTexture(k,"_Result",result);
                repair.SetInt("_Count",Pairs.Length); repair.SetInt("_Band",SeamTopology.Band);
                repair.Dispatch(k, (Pairs.Length+63)/64, 1, 1);
                Readings = AtlasReadings.Measure(source,result,Pairs);
            }
            original = new Material(floorShader) { mainTexture = source };
            corrected = new Material(floorShader) { mainTexture = result };
            Left = Panel("A / source or inspection", 314, original); right = Panel("B / repaired", 886, corrected);
            seamValue = $"{Readings.seamBefore:F3}  →  {Readings.seamAfter:F3}";
            shadowValue = $"{Readings.shadowBefore:F3}  →  {Readings.shadowAfter:F3}";
            exteriorValue = $"{Readings.outsideChanged:N0} / {Readings.outside:N0}";
            pairLabel = $"{Pairs.Length} matched border texels per island";
            FitCamera();
        }
        MeshRenderer Panel(string label, float x, Material material)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, true);
            go.transform.position = new Vector3((x-Width*.5f)/PixelsPerUnit, 0, (Height*.5f-322)/PixelsPerUnit);
            go.transform.rotation = Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = floor;
            var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
            return renderer;
        }
        void FitCamera()
        {
            lastW = eye.pixelWidth; lastH = eye.pixelHeight;
            if (lastW > 0 && lastH > 0)
                eye.orthographicSize = lastH / (2*PixelsPerUnit * Mathf.Min(lastW/Width, lastH/Height));
        }
        internal void Select(Mode m)
        {
            Current = m;
            Left.sharedMaterial = m == Mode.Repaired ? corrected : original;
            right.enabled = m == Mode.Compare;
        }
        internal void ToggleGuides() => guides = !guides;
        void Update()
        {
            if (lastW != eye.pixelWidth || lastH != eye.pixelHeight) FitCamera();
            if (Input.GetKeyDown(KeyCode.Alpha1)) Select(Mode.Compare);
            if (Input.GetKeyDown(KeyCode.Alpha2)) Select(Mode.Source);
            if (Input.GetKeyDown(KeyCode.Alpha3)) Select(Mode.Repaired);
            if (Input.GetKeyDown(KeyCode.M)) ToggleGuides();
        }

        void Label(float x, float y, float w, float h, string value, int size, Color color, bool heavy = false)
        {
            var style = heavy ? bold : text; style.fontSize = size; style.normal.textColor = color;
            GUI.Label(new Rect(x,y,w,h), value, style);
        }
        static void Fill(float x,float y,float w,float h,Color color)
        {
            var old = GUI.color; GUI.color = color; GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture); GUI.color = old;
        }
        void Section(float x, string index, string title, string tag, Color accent)
        {
            Fill(x,141,3,26,accent); Label(x+12,141,30,26,index,14,accent,true);
            Label(x+47,137,320,31,title,22,Ink,true); Label(x+377,143,155,25,tag,13,Muted);
        }
        void Mark(float center)
        {
            void Tick(float x, Color color)
            {
                Fill(x-1,177,2,18,color); Fill(x-1,450,2,18,color);
            }
            Tick(center, Mint); Tick(center + FloorFixture.ShadowX*PixelsPerUnit, Amber);
        }
        void AtlasGuide(Rect r, Vector2Int first, Vector2Int last)
        {
            Vector2 Point(Vector2Int p) => new Vector2(r.x+(p.x+.5f)*r.width/source.width, r.yMax-(p.y+.5f)*r.height/source.height);
            Vector2 a = Point(first), b = Point(last);
            Fill(Mathf.Min(a.x,b.x)-1,Mathf.Min(a.y,b.y)-1,Mathf.Abs(a.x-b.x)+2,Mathf.Abs(a.y-b.y)+2,Mint);
            Fill(a.x-3,a.y-3,6,6,Ink);
        }
        bool Tab(float x,float w,string value,bool selected)
        {
            var r = new Rect(x,617,w,42);
            bool click = GUI.Button(r,GUIContent.none,GUIStyle.none);
            Fill(x,617,w,42,selected ? new Color32(43,83,84,255) : new Color32(32,48,59,255));
            Label(x+12,625,w-18,27,value,16,selected ? Mint : Ink,true);
            if (selected) Fill(x,657,w,2,Mint);
            return click;
        }
        void Metric(float x, string title, string value, string caption, Color color)
        {
            Label(x,490,350,25,title,13,color,true); Label(x,510,350,47,value,33,Ink,true);
            Label(x,558,350,25,caption,15,Muted);
        }
        void OnGUI()
        {
            if (Readings == null) return;
            if (text == null) { text = new GUIStyle(GUI.skin.label) { padding = new RectOffset() }; bold = new GUIStyle(text) { fontStyle = FontStyle.Bold }; }
            float s = Mathf.Min(Screen.width/Width, Screen.height/Height);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width-Width*s)/2,(Screen.height-Height*s)/2,0),Quaternion.identity,new Vector3(s,s,1));
            Label(48,22,650,23,"RENDERING LAB     /     VOLUME III     /     FIELD STUDY 12",14,Mint,true);
            Label(48,48,750,54,"Repair a lightmap seam",40,Ink,true);
            Label(48,103,1030,28,"Two floor panels share an edge in space, not in UV2. Compare the join without softening the real shadow.",18,Muted);
            Label(936,26,225,23,"INPUT   /   SYNTHETIC BAKE",14,Amber,true);
            bool fixedLeft = Current == Mode.Repaired, compare = Current == Mode.Compare;
            Section(48,"A",fixedLeft ? "Repaired floor" : "Original floor","SURFACE  /  UV2",fixedLeft ? Mint : Amber);
            Section(620,"B",compare ? "Repaired floor" : "Unwrapped islands",compare ? "SURFACE  /  UV2" : "ATLAS  /  128²",Mint);
            if (compare) { if (guides) Mark(886); }
            else
            {
                Fill(620,181,532,282,new Color32(29,43,53,255));
                var atlas = new Rect(634,192,260,260);
                GUI.DrawTexture(atlas,fixedLeft ? (Texture)result : source);
                if (guides)
                {
                    var first = Pairs[0]; var last = Pairs[Pairs.Length-1];
                    AtlasGuide(atlas,first.a,last.a); AtlasGuide(atlas,first.b,last.b);
                }
                Label(908,220,238,30,"UV2 / LINEAR DATA",16,Mint,true);
                Label(908,263,238,60,"01   Vertical border\n02   Rotated border",17,Ink);
                Label(908,343,236,65,guides ? "White dots mark the\nsame physical endpoint." : "The two strips are far\napart in this texture.",15,Muted);
            }
            if (guides) Mark(314);
            Fill(48,478,1104,1,Rule);
            Metric(48,"01   /   SHARED EDGE",seamValue,"Mean absolute luminance jump",Mint);
            Metric(432,"02   /   REAL SHADOW",shadowValue,"Contrast across the occluder edge",Amber);
            Metric(813,"03   /   OUTSIDE THE BAND",exteriorValue,"Atlas texels changed outside repair",Muted);
            Fill(48,601,1104,1,Rule);
            if (Tab(48,143,"1   Compare",compare)) Select(Mode.Compare);
            if (Tab(200,143,"2   Original",Current == Mode.Source)) Select(Mode.Source);
            if (Tab(352,143,"3   Repaired",fixedLeft)) Select(Mode.Repaired);
            if (Tab(504,140,"M   Guides",guides)) ToggleGuides();
            Label(680,617,475,23,guides ? "TICKS     Mint = shared edge   /   Amber = shadow" : "INSPECT     Select 2 then 3 to keep the same framing.",15,Muted);
            Label(680,643,475,23,pairLabel,14,Mint);
            GUI.matrix = old;
        }
        void OnDestroy()
        {
            if (result) { result.Release(); Destroy(result); }
            if (floor) Destroy(floor); if (source) Destroy(source);
            if (original) Destroy(original); if (corrected) Destroy(corrected);
        }
    }
}
