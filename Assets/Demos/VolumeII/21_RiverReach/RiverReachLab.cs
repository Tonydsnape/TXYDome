using Unity.Profiling;
using UnityEngine;

namespace TXYDome.VolumeII
{
    public sealed class RiverReachLab : CourseLab
    {
        [SerializeField] Shader atlasShader;
        static readonly ProfilerMarker RebuildMarker = new ProfilerMarker("II21.RebuildRiver");
        static readonly Plane WaterPlane = new Plane(new Vector3(.025f,1,0), new Vector3(0,.8f,0));
        static readonly string[] Badges = { "IN","1","2","3","4","5","OUT" };
        const string Help = "Drag a numbered pin   /   Tab: select   /   Arrows: nudge   /   - and +: change local width";
        internal RiverChannel Channel { get; private set; }
        internal RiverLandscape Landscape { get; private set; }
        internal int Selected { get; private set; }
        internal bool Rejected { get; private set; }
        Camera cam;
        Material land, flow;
        Texture2D disc;
        GUIStyle number;
        Vector2 grab;
        bool dragging, grid;
        string readout, notice;
        int viewWidth, viewHeight;
        protected override string Heading => "VOLUME II    /    21       |       River reach survey";

        protected override void Awake()
        {
            base.Awake();
            cam = GetComponent<Camera>();
            land = new Material(atlasShader); flow = new Material(atlasShader);
            flow.SetFloat("_Water",1);
            Landscape = new RiverLandscape(land,flow);
            // 线框叠层需要真实“行号”而不是弧长；弧长依然独立存于 UV0。
            var rowIds = new Vector2[RiverChannel.Count*2];
            for (int i = 0; i < rowIds.Length; i++) rowIds[i].x = i/2;
            Landscape.water.mesh.uv2 = rowIds;
            disc = new Texture2D(32,32,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[32*32];
            for (int i = 0; i < pixels.Length; i++)
            {
                float d = Vector2.Distance(new Vector2(i%32,i/32),Vector2.one*15.5f);
                pixels[i] = new Color(1,1,1,Mathf.Clamp01(15.5f-d));
            }
            disc.SetPixels32(pixels); disc.Apply(false,true);
            FitCamera(); ResetReach();
        }

        void FitCamera()
        {
            viewWidth = Screen.width; viewHeight = Screen.height;
            Frame(new Vector3(40,1.4f,23),new Vector3(0,65,-38),24);
            cam.orthographicSize = Mathf.Max(24,44/cam.aspect);
        }
        internal void ResetReach()
        {
            Channel = new RiverChannel(); Selected = 3; dragging = grid = false; flow.SetFloat("_Grid",0);
            if (!Publish()) throw new System.InvalidOperationException("Invalid initial river: "+notice);
        }
        bool Publish()
        {
            using (RebuildMarker.Auto())
            {
                Rejected = !Channel.TrySample(out notice);
                if (Rejected) return false;
                Landscape.Rebuild(Channel.rows);
            }
            Readout(); return true;
        }
        void Readout()
        {
            readout = $"STATION  0{Selected}      /      WIDTH  {Channel.widths[Selected]:0.0} m      /      REACH  {Channel.rows[RiverChannel.Count-1].distance:0.0} m      /      UV REPEAT  {RiverChannel.Repeat} m";
        }
        void Next()
        {
            Selected = Selected%(Channel.points.Length-2)+1;
            dragging = Rejected = false; Readout();
        }
        internal bool ChangeWidth(float delta)
        {
            float old = Channel.widths[Selected];
            Channel.widths[Selected] += delta;
            if (Publish()) return true;
            Channel.widths[Selected] = old; return false;
        }
        internal bool Move(Vector2 to)
        {
            var old = Channel.points[Selected];
            if ((old-to).sqrMagnitude < .000001f) return true;
            Channel.points[Selected] = to;
            if (Publish()) return true;
            Channel.points[Selected] = old; return false;
        }
        static Vector3 Surface(Vector2 p) => RiverChannel.World(p,RiverChannel.WaterY(p.x));
        float BadgeScale => Mathf.Min(Screen.width/900f,Screen.height/510f);
        bool OnPlane(Vector2 pixel, out Vector2 point)
        {
            Ray ray = cam.ScreenPointToRay(pixel);
            if (!WaterPlane.Raycast(ray,out float t)) { point = default; return false; }
            var hit = ray.GetPoint(t); point = new Vector2(hit.x,hit.z); return true;
        }
        internal bool BeginDrag(Vector2 pixel)
        {
            if (!cam.pixelRect.Contains(pixel) || !OnPlane(pixel,out var hit)) return false;
            float nearest = Mathf.Pow(16*BadgeScale,2);
            int index = -1;
            for (int k = 1; k < Channel.points.Length-1; k++)
            {
                Vector2 projected = cam.WorldToScreenPoint(Surface(Channel.points[k]));
                float d = (projected-pixel).sqrMagnitude;
                if (d <= nearest) { nearest = d; index = k; }
            }
            if (index < 0) return false;
            Selected = index; grab = Channel.points[index]-hit;
            dragging = true; Rejected = false; Readout(); return true;
        }
        internal bool Drag(Vector2 pixel) => dragging && OnPlane(pixel,out var p) && Move(p+grab);
        internal void EndDrag() => dragging = false;
        void ToggleGrid() { grid = !grid; flow.SetFloat("_Grid",grid ? 1 : 0); }
        void Update()
        {
            if (Screen.width != viewWidth || Screen.height != viewHeight) FitCamera();
            if (Input.GetMouseButtonDown(0)) BeginDrag(Input.mousePosition);
            if (Input.GetMouseButton(0) && dragging) Drag(Input.mousePosition);
            if (Input.GetMouseButtonUp(0)) EndDrag();
            if (Input.GetKeyDown(KeyCode.R)) { ResetReach(); return; }
            if (Input.GetKeyDown(KeyCode.G)) ToggleGrid();
            if (Input.GetKeyDown(KeyCode.Tab)) Next();
            if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus)) ChangeWidth(.5f);
            if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus)) ChangeWidth(-.5f);
            var nudge = new Vector2((Input.GetKeyDown(KeyCode.RightArrow) ? 1 : 0)-(Input.GetKeyDown(KeyCode.LeftArrow) ? 1 : 0),
                (Input.GetKeyDown(KeyCode.UpArrow) ? 1 : 0)-(Input.GetKeyDown(KeyCode.DownArrow) ? 1 : 0));
            if (nudge != Vector2.zero) Move(Channel.points[Selected]+nudge*.5f);
        }

        protected override void Panel()
        {
            Label(34,readout,16,Gold);
            Label(64,Rejected ? "EDIT BLOCKED   /   "+notice : Help,15,Rejected ? Coral : Color.white);
            if (Button(14,140,"Next station [Tab]")) Next();
            if (Button(164,115,"Narrow  [-]")) ChangeWidth(-.5f);
            if (Button(289,115,"Widen  [+]")) ChangeWidth(.5f);
            if (Button(414,165,grid ? "Hide triangles  [G]" : "Show triangles  [G]")) ToggleGrid();
            if (Button(589,140,"Reset reach  [R]")) ResetReach();
            if (Event.current.type != EventType.Repaint) return;
            var matrix = GUI.matrix; GUI.matrix = Matrix4x4.identity;
            if (number == null) number = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold, padding = new RectOffset(), clipping = TextClipping.Overflow };
            float scale = BadgeScale;
            for (int i = 0; i < Channel.points.Length; i++)
            {
                var p = cam.WorldToScreenPoint(Surface(Channel.points[i]));
                float x = p.x, y = Screen.height-p.y;
                bool end = i == 0 || i == Channel.points.Length-1;
                float radius = (end ? 12 : i == Selected ? 13 : 10)*scale;
                var rect = new Rect(x-radius,y-radius,2*radius,2*radius);
                GUI.color = i == Selected ? Gold : Color.white;
                GUI.DrawTexture(rect,disc);
                GUI.color = new Color32(25,54,59,255);
                float inset = (i == Selected ? 3 : 1.3f)*scale;
                GUI.DrawTexture(new Rect(rect.x+inset,rect.y+inset,rect.width-2*inset,rect.height-2*inset),disc);
                GUI.color = Color.white; number.fontSize = Mathf.RoundToInt((end ? 9 : 13)*scale);
                number.normal.textColor = i == Selected ? Gold : Color.white;
                GUI.Label(rect,Badges[i],number);
            }
            GUI.matrix = matrix;
        }
        protected override void OnDestroy()
        {
            Landscape?.Dispose();
            if (land) Destroy(land); if (flow) Destroy(flow); if (disc) Destroy(disc);
            base.OnDestroy();
        }
    }
}
