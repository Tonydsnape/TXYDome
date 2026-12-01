using UnityEngine;
using TXYDome.PhysicsLab;
using static TXYDome.PhysicsLab.LabCanvas;

namespace TXYDome.VoxelColumns
{
    public sealed class VoxelColumnLab : MonoBehaviour
    {
        [SerializeField] int width = 24, depth = 10;
        [SerializeField] SolidBox[] solids;
        [SerializeField] Vector3Int[] probes;
        readonly LabCanvas canvas = new LabCanvas();
        VoxelMap map;
        Vector3Int origin;
        int preset, denseHit, packedHit;
        string coords, denseResult, packedResult, memory, agreement;
        public VoxelMap CreateMap() => new VoxelMap(width, depth, solids);
        public Vector3Int Probe(int index) => probes[index];
        public VoxelMap Map => map;

        void Awake()
        {
            map = CreateMap();
            memory = $"Array payload     {map.DenseBytes:N0} B   /   {map.PackedBytes:N0} B       |       {width} x {VoxelMap.Height} x {depth} cells";
            origin = probes[0]; Query();
        }

        void Update()
        {
            Vector3Int p = origin;
            if (Input.GetKeyDown(KeyCode.R)) { preset = 0; p = probes[0]; }
            if (Input.GetKeyDown(KeyCode.Space)) { preset = (preset+1)%probes.Length; p = probes[preset]; }
            if (Input.GetKeyDown(KeyCode.LeftArrow)) p.x--;
            if (Input.GetKeyDown(KeyCode.RightArrow)) p.x++;
            if (Input.GetKeyDown(KeyCode.UpArrow)) p.z++;
            if (Input.GetKeyDown(KeyCode.DownArrow)) p.z--;
            if (Input.GetKeyDown(KeyCode.PageUp)) p.y++;
            if (Input.GetKeyDown(KeyCode.PageDown)) p.y--;
            p.Clamp(Vector3Int.zero, new Vector3Int(width-1, VoxelMap.Height-1, depth-1));
            if (p != origin) { origin = p; Query(); }
        }

        void Query()
        {
            denseHit = map.CastDense(origin.x, origin.y, origin.z, out int bytes);
            packedHit = map.CastPacked(origin.x, origin.y, origin.z, out int words);
            string Result(int h) => h < 0 ? "MISS" : "HIT y=" + h;
            coords = $"Downward probe    ({origin.x}, {origin.y}, {origin.z})      |      XY slice at z = {origin.z}";
            denseResult = $"{Result(denseHit)}     /     {bytes} byte reads";
            packedResult = $"{Result(packedHit)}     /     {words} word read     /     0x{map.Column(origin.x, origin.z):X4}";
            agreement = denseHit == packedHit ? "MATCH" : "MISMATCH";
        }

        void Slice(float left, bool packed)
        {
            Fill(left, 98, 409, 257, Panel);
            canvas.Text(left+10, 102, 390, 26, packed ? "B   /   16-bit column masks" : "A   /   Dense byte grid", 19, packed ? Mint : Gold, true);
            float cell = Mathf.Min(385f/width, 172f/VoxelMap.Height), baseY = 312, startX = left+(409-width*cell)/2;
            Fill(startX+origin.x*cell, baseY-cell*VoxelMap.Height, cell, cell*VoxelMap.Height, GridInk);
            for (int x = 0; x < width; x++)
            {
                if (!packed)
                {
                    for (int y = 0; y < VoxelMap.Height; y++)
                        if (map.DenseCell(x, y, origin.z)) Fill(startX+x*cell, baseY-(y+1)*cell, cell-1, cell-1, Muted);
                }
                else
                {
                    // 图上合并相邻的置位仅为读图；查询直接使用原始列掩码，不分配区间表。
                    int bits = map.Column(x, origin.z), first = 0;
                    while (first < VoxelMap.Height)
                    {
                        if ((bits & (1 << first)) == 0) { first++; continue; }
                        int end = first + 1;
                        while (end < VoxelMap.Height && (bits & (1 << end)) != 0) end++;
                        Fill(startX+x*cell, baseY-end*cell, cell-1, (end-first)*cell-1, Muted);
                        first = end;
                    }
                }
            }
            int hit = packed ? packedHit : denseHit;
            float px = startX + (origin.x+.5f)*cell, py = baseY-(origin.y+.5f)*cell;
            float endY = hit < 0 ? baseY+5 : baseY-(hit+.5f)*cell;
            Color c = packed ? Mint : Gold;
            Line(new Vector2(px, py), new Vector2(px, endY), 2, c);
            Fill(px-4, py-2, 8, 4, Paper); Fill(px-4, endY-3, 8, 6, c);
            canvas.Text(left+10, 320, 392, 28, packed ? packedResult : denseResult, 17, c, true);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            canvas.Begin("005", "A collision map in sixteen bits");
            canvas.Text(28, 67, 820, 28, coords, 16, Muted);
            Slice(20, false); Slice(451, true);
            canvas.Text(27, 370, 140, 35, agreement, 23, denseHit == packedHit ? Mint : Gold, true);
            canvas.Text(170, 370, 684, 35, memory, 19, Paper, true);
            canvas.Text(27, 419, 826, 28, "White = start. Colored tip = first occupied cell, or below the map for a miss.", 16, Muted);
            canvas.Text(27, 461, 835, 26, "Space next example    |    Left/Right X    Up/Down Z    PgUp/PgDn Y    R reset", 16, Mint);
            canvas.End();
        }
    }
}
