using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace TXYDome.VolumeII
{
    // 第 13 章隔离“每帧复杂度”，不是重测第 14 章的分配/卸载峰值。开场预建两套 LOD。
    internal sealed class SurveyTerrain
    {
        const int W = PatrolTerrain.Columns, H = PatrolTerrain.Rows, S = PatrolTerrain.Size;
        public const int OuterRadius = 22, Dense = 64, Sparse = 4;
        static readonly ProfilerMarker ScanMarker = new ProfilerMarker("II13.SampleTerrainReturns");
        sealed class Tile
        {
            public Mesh fine, coarse;
            public MeshFilter filter;
            public MeshRenderer renderer;
            public MeshCollider floor;
            public PatrolTerrain.Detail detail;
        }
        readonly Tile[] tiles = new Tile[W * H];
        readonly Transform root;
        readonly Material fineMaterial, coarseMaterial, returnMaterial;
        readonly Mesh returns;
        readonly MeshRenderer returnRenderer;
        // 半径 15 m 的圆，其投影在每轴最多触及 5 个 8 m 块（含边界）；另留一块余量。
        const int Capacity = 6 * 6 * Dense * Dense + W * H * Sparse * Sparse;
        readonly Vector3[] hits = new Vector3[Capacity];
        readonly int[] indices = new int[Capacity];
        public int FineTiles { get; private set; }
        public int CoarseTiles { get; private set; }
        public int Triangles { get; private set; }
        public int ReturnCount { get; private set; }

        public SurveyTerrain(Material fine, Material coarse)
        {
            root = new GameObject("II13 - survey sectors").transform;
            fineMaterial = fine; coarseMaterial = coarse;
            for (int z = 0; z < H; z++)
            for (int x = 0; x < W; x++)
            {
                var go = new GameObject($"Survey sector {x:D2}-{z:D2}");
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(x * S, 0, z * S);
                var t = tiles[z * W + x] = new Tile {
                    fine = PatrolTerrain.MakeMesh(x, z, PatrolTerrain.Detail.Fine),
                    coarse = PatrolTerrain.MakeMesh(x, z, PatrolTerrain.Detail.Coarse),
                    filter = go.AddComponent<MeshFilter>(), renderer = go.AddComponent<MeshRenderer>(),
                    floor = go.AddComponent<MeshCollider>()
                };
                // 降渲染细节不能让机体下沉，也不能把物理烹制尖峰误当成几何绘制成本。
                t.floor.sharedMesh = t.fine;
                go.SetActive(false);
            }
            var cloud = new GameObject("Live survey returns");
            cloud.transform.SetParent(root, false);
            returns = new Mesh { name = "II13 scan points", indexFormat = IndexFormat.UInt32 };
            returns.MarkDynamic();
            cloud.AddComponent<MeshFilter>().sharedMesh = returns;
            returnRenderer = cloud.AddComponent<MeshRenderer>();
            returnMaterial = new Material(Shader.Find("Sprites/Default")) {color = new Color(.93f, .85f, .32f)};
            returnRenderer.sharedMaterial = returnMaterial;
            returnRenderer.shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < indices.Length; i++) indices[i] = i;
            // 顶点流容量固定，之后只更新前缀，不因回波数量下降而留下越界索引。
            returns.SetVertices(hits);
            returns.bounds = new Bounds(new Vector3(W*S*.5f, 4, H*S*.5f), new Vector3(W*S, 32, H*S));
        }

        public void SetRadius(Vector2 p, int radius)
        {
            FineTiles = CoarseTiles = Triangles = 0;
            for (int i = 0; i < tiles.Length; i++)
            {
                var t = tiles[i];
                float dx = Mathf.Max(Mathf.Abs(p.x - (i % W + .5f) * S) - S*.5f, 0);
                float dz = Mathf.Max(Mathf.Abs(p.y - (i / W + .5f) * S) - S*.5f, 0);
                float d2 = dx*dx + dz*dz;
                var next = d2 <= radius*radius ? PatrolTerrain.Detail.Fine :
                    d2 <= OuterRadius*OuterRadius ? PatrolTerrain.Detail.Coarse : PatrolTerrain.Detail.Off;
                if (next != t.detail)
                {
                    t.detail = next;
                    t.filter.sharedMesh = next == PatrolTerrain.Detail.Off ? null :
                        next == PatrolTerrain.Detail.Fine ? t.fine : t.coarse;
                    t.renderer.sharedMaterial = next == PatrolTerrain.Detail.Fine ? fineMaterial : coarseMaterial;
                    t.filter.gameObject.SetActive(next != PatrolTerrain.Detail.Off);
                }
                if (next == PatrolTerrain.Detail.Off) continue;
                if (next == PatrolTerrain.Detail.Fine) FineTiles++; else CoarseTiles++;
                Triangles += (int)t.filter.sharedMesh.GetIndexCount(0) / 3;
            }
            Physics.SyncTransforms();
        }

        public void Scan(bool active, int frame)
        {
            ReturnCount = 0;
            returnRenderer.enabled = active;
            if (!active) return;
            using (ScanMarker.Auto())
            {
                // 固定子格抖动随路线帧号变化；两策略同一帧面对同一传感器事件。
                // 每条射线只询问它所覆盖的块；命中点直接成为画面上的金色点云，不空转、不等待。
                float jitter = .2f + .2f * (frame % 4);
                for (int i = 0; i < tiles.Length; i++)
                {
                    var t = tiles[i];
                    if (t.detail == PatrolTerrain.Detail.Off) continue;
                    int n = t.detail == PatrolTerrain.Detail.Fine ? Dense : Sparse;
                    float spacing = (float)S / n, ox = i % W * S, oz = i / W * S;
                    for (int z = 0; z < n; z++)
                    for (int x = 0; x < n; x++)
                    {
                        var ray = new Ray(new Vector3(ox + (x+jitter)*spacing, 24, oz + (z+1-jitter)*spacing), Vector3.down);
                        if (!t.floor.Raycast(ray, out var hit, 48))
                            throw new System.InvalidOperationException("Survey ray missed sector "+i);
                        hits[ReturnCount++] = hit.point + Vector3.up*.085f;
                    }
                }
                returns.SetVertexBufferData(hits, 0, 0, ReturnCount);
                returns.SetIndices(indices, 0, ReturnCount, MeshTopology.Points, 0, false);
            }
        }

        public void Dispose()
        {
            foreach (var t in tiles) { Object.Destroy(t.fine); Object.Destroy(t.coarse); }
            Object.Destroy(returns); Object.Destroy(returnMaterial); Object.Destroy(root.gameObject);
        }
    }
}
