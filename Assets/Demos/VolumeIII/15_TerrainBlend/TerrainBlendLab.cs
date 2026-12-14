using System;
using TXYDome.VolumeII;
using UnityEngine;

namespace TXYDome.VolumeIII.TerrainBlend
{
    [RequireComponent(typeof(Camera))]
    public sealed class TerrainBlendLab : MonoBehaviour
    {
        [SerializeField] Shader surface;
        internal enum Mode { Weights, Pair, Error }
        internal const int Bank = 72, Fork = 168;
        internal Mode Current { get; private set; }
        internal bool Paused { get; private set; }
        internal int Step { get; private set; }
        internal Material Ground { get; private set; }
        readonly Vector3[] route = new Vector3[MeshResidencyLab.LastStep + 1];
        readonly Texture2D[] layers = new Texture2D[3];
        readonly Mesh[] meshes = new Mesh[PatrolTerrain.Columns * PatrolTerrain.Rows];
        Texture2D weights, pairs;
        Transform terrain;
        float clock;
        string full, compact, total, location;
        GUIStyle label, bold;
        static readonly Color Ink = new Color32(240,246,242,255), Muted = new Color32(178,199,202,255),
            Mint = new Color32(116,233,194,255), Gold = new Color32(255,189,98,255), Panel = new Color32(12,27,34,235);

        internal static int Bytes(Texture2D map) => map.GetRawTextureData<byte>().Length;
        static string Describe(Texture2D map) =>
            $"{map.width} x {map.height}   {map.graphicsFormat}   {map.mipmapCount} mip   {Bytes(map):N0} B";

        void Awake()
        {
            if (!surface || !surface.isSupported) throw new NotSupportedException("III15 terrain shader unavailable.");
            Ground = new Material(surface);
            (weights, pairs) = SurfaceMaps.Controls();
            Ground.SetTexture("_Weights",weights); Ground.SetTexture("_Pairs",pairs);
            Ground.SetVector("_WorldSize",new Vector4(SurfaceMaps.Width,SurfaceMaps.Depth,0,0));
            Ground.SetTexture("_Grass",layers[0] = SurfaceMaps.Layer(0));
            Ground.SetTexture("_Rock",layers[1] = SurfaceMaps.Layer(1));
            Ground.SetTexture("_Mud",layers[2] = SurfaceMaps.Layer(2));
            full = Describe(weights); compact = Describe(pairs);
            total = $"Both controls: {Bytes(weights)+Bytes(pairs):N0} B     /     Shared layers: {Bytes(layers[0])+Bytes(layers[1])+Bytes(layers[2]):N0} B";
            terrain = new GameObject("III15 / fixed fine terrain").transform;
            // 固定全部精细块；只在初始化时沿原路线测高，切换模式不重建网格也不移动相机。
            for (int z = 0; z < PatrolTerrain.Rows; z++)
            for (int x = 0; x < PatrolTerrain.Columns; x++)
            {
                var go = new GameObject($"Sector {x:D2}-{z:D2}");
                go.transform.SetParent(terrain, false);
                go.transform.localPosition = new Vector3(x*PatrolTerrain.Size,0,z*PatrolTerrain.Size);
                var mesh = PatrolTerrain.MakeMesh(x,z,PatrolTerrain.Detail.Fine);
                meshes[z*PatrolTerrain.Columns+x] = mesh;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = Ground;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
            Physics.SyncTransforms();
            for (int i = 0; i < route.Length; i++)
            {
                var p = MeshResidencyLab.Route(i);
                if (!Physics.Raycast(new Vector3(p.x,32,p.y),Vector3.down,out var hit,64) ||
                    hit.transform.parent != terrain) throw new InvalidOperationException($"Missing III15 terrain at {p}");
                route[i] = hit.point;
            }
            Jump(Fork);
        }

        internal void Select(Mode mode)
        {
            Current = mode;
            Ground.DisableKeyword("PAIR_ID"); Ground.DisableKeyword("BLEND_ERROR");
            if (mode == Mode.Pair) Ground.EnableKeyword("PAIR_ID");
            if (mode == Mode.Error) Ground.EnableKeyword("BLEND_ERROR");
        }
        internal void Jump(int step)
        {
            Paused = true;
            clock = step;
            Place();
        }
        void Place()
        {
            int next = Mathf.FloorToInt(clock);
            var focus = Vector3.Lerp(route[next],route[Mathf.Min(next+1,route.Length-1)],clock-next);
            transform.position = focus + new Vector3(1.6f,5.3f,-5.6f);
            transform.LookAt(focus);
            if (Step == next && location != null) return;
            Step = next;
            string name = Step == Bank ? "GRASS + MUD" : Step == Fork ? "THREE LAYERS" : "PATROL";
            location = $"{name}     /     {Step:D3} : {route.Length-1}";
        }
        internal void Toggle()
        {
            if (Step == route.Length-1) Jump(0);
            Paused = !Paused;
        }
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) Select(Mode.Weights);
            if (Input.GetKeyDown(KeyCode.Alpha2)) Select(Mode.Pair);
            if (Input.GetKeyDown(KeyCode.Alpha3)) Select(Mode.Error);
            if (Input.GetKeyDown(KeyCode.B)) Jump(Bank);
            if (Input.GetKeyDown(KeyCode.T)) Jump(Fork);
            if (Input.GetKeyDown(KeyCode.R)) Jump(0);
            if (Input.GetKeyDown(KeyCode.Space)) Toggle();
            if (Paused) return;
            clock = Mathf.Min(clock+24*Time.deltaTime,route.Length-1);
            Place();
            Paused = Step == route.Length-1;
        }

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color; GUI.color = c; GUI.DrawTexture(r,Texture2D.whiteTexture); GUI.color = old;
        }
        void Text(float x, float y, float w, string value, int size, Color color, bool heavy = false)
        {
            var s = heavy ? bold : label;
            s.fontSize = size; s.normal.textColor = color;
            GUI.Label(new Rect(x,y,w,size+9),value,s);
        }
        bool Tab(float x, float y, float w, string value, bool selected = false)
        {
            var rect = new Rect(x,y,w,38);
            bool click = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            Fill(rect, selected ? new Color32(38,84,78,255) : new Color32(36,53,62,255));
            if (selected) Fill(new Rect(x,y+36,w,2),Mint);
            Text(x+12,y+6,w-14,value,16,selected ? Mint : Ink,true);
            return click;
        }
        void OnGUI()
        {
            if (!Ground) return;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { padding = new RectOffset(), wordWrap = false };
                bold = new GUIStyle(label) { fontStyle = FontStyle.Bold };
            }
            float s = Mathf.Min(Screen.width/1160f,Screen.height/650f);
            float h = Screen.height/s;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width-1160*s)/2,0,0),Quaternion.identity,new Vector3(s,s,1));
            Fill(new Rect(24,22,346,92),Panel);
            Text(42,34,320,"TERRAIN   /   VOL. III      +      STUDY 15",14,Mint,true);
            Text(41,59,320,Current == Mode.Weights ? "Full weights" : Current == Mode.Pair ? "Material ID" : "Weight error",29,Ink,true);
            Fill(new Rect(810,22,326,92),Panel);
            Text(829,34,300,location,16,Gold,true);
            Text(829,64,302,Current == Mode.Error ? "Max channel error     0  to  1/3" : "Grass    /    Rock    /    Mud",16,Ink);
            if (Current == Mode.Error)
            {
                for (int i=0;i<72;i++) Fill(new Rect(830+i*4,91,4,6),
                    Color.Lerp(new Color(.047f,.097f,.126f),new Color(1,.55f,.15f),i/71f));
            }
            float y = h-163;
            Fill(new Rect(24,y,1112,143),Panel);
            Text(43,y+12,91,"A   FULL",15,Mint,true); Text(142,y+10,430,full,16,Ink);
            Text(599,y+12,91,"B   PAIR",15,Gold,true); Text(688,y+10,428,compact,16,Ink);
            Text(43,y+43,950,total+"     /     Texture payload only",15,Muted);
            Fill(new Rect(43,y+72,1074,2),new Color32(66,85,92,255));
            Fill(new Rect(43,y+72,1074*clock/(route.Length-1),2),Mint);
            if (Tab(43,y+87,152,"1   Weights",Current == Mode.Weights)) Select(Mode.Weights);
            if (Tab(203,y+87,152,"2   Material ID",Current == Mode.Pair)) Select(Mode.Pair);
            if (Tab(363,y+87,127,"3   Error",Current == Mode.Error)) Select(Mode.Error);
            if (Tab(514,y+87,139,"B   Two layers",Step == Bank)) Jump(Bank);
            if (Tab(661,y+87,162,"T   Three layers",Step == Fork)) Jump(Fork);
            if (Tab(831,y+87,107,"R   Start")) Jump(0);
            if (Tab(946,y+87,171,Paused ? "Space   Play" : "Space   Pause")) Toggle();
            GUI.matrix = old;
        }
        void OnDestroy()
        {
            if (terrain) Destroy(terrain.gameObject);
            foreach (var mesh in meshes) if (mesh) Destroy(mesh);
            foreach (var layer in layers) if (layer) Destroy(layer);
            if (Ground) Destroy(Ground);
            if (weights) Destroy(weights);
            if (pairs) Destroy(pairs);
        }
    }
}
