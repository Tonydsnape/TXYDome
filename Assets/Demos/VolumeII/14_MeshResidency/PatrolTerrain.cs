using System.Collections.Generic;
using UnityEngine;

namespace TXYDome.VolumeII
{
    // 地块坐标是元数据，不等于资源。离线状态没有 Mesh、没有生效的 Collider，也不占用绘制槽位。
    public sealed class PatrolTerrain
    {
        public const int Columns = 12, Rows = 8, Size = 8;
        public const string MeshPrefix = "II14 terrain ";
        public enum Detail { Off, Coarse, Fine }
        public struct Counts
        {
            public int vertices, indices;
            public long bytes;
            public override string ToString() => $"{bytes:N0} B ({vertices:N0} v / {indices:N0} i)";

            public static Counts Measure(Mesh mesh)
            {
                var counts = new Counts { vertices = mesh.vertexCount, indices = (int)mesh.GetIndexCount(0) };
                int indexWidth = mesh.indexFormat == UnityEngine.Rendering.IndexFormat.UInt16 ? 2 : 4;
                counts.bytes = (long)counts.indices * indexWidth;
                for (int stream = 0; stream < mesh.vertexBufferCount; stream++)
                    counts.bytes += (long)counts.vertices * mesh.GetVertexBufferStride(stream);
                return counts;
            }
        }

        sealed class Slot
        {
            public MeshFilter filter;
            public MeshRenderer renderer;
            public MeshCollider collider;
            public Mesh mesh;
            public Detail detail;
        }

        struct Retired { public Mesh mesh; public Counts counts; }
        readonly Slot[,] tiles = new Slot[Columns, Rows];
        readonly Stack<Slot> empty = new Stack<Slot>();
        readonly List<Retired> retired = new List<Retired>();
        readonly Transform root;
        readonly Material fine, coarse;
        readonly MaterialPropertyBlock tint = new MaterialPropertyBlock();
        Counts live, peak;
        public Counts Live => live;
        public Counts Peak => peak;
        public int FineTiles { get; private set; }
        public int CoarseTiles { get; private set; }
        public Detail At(int x, int z) => tiles[x,z]?.detail ?? Detail.Off;

        public PatrolTerrain(Transform root, Material fine, Material coarse)
        {
            this.root = root; this.fine = fine; this.coarse = coarse;
        }

        // 对矩形的最近距离，而非对块中心：脚下或跨界两侧一定落在精细圈内。
        static Detail Target(Detail old, float d2)
        {
            if (d2 <= 5*5 || (old == Detail.Fine && d2 < 7*7)) return Detail.Fine;
            if (d2 <= 15*15 || (old != Detail.Off && d2 < 18*18)) return Detail.Coarse;
            return Detail.Off;
        }

        public void Apply(Vector2 patrol, bool allFine)
        {
            for (int z = 0; z < Rows; z++)
            for (int x = 0; x < Columns; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(patrol.x - (x+.5f)*Size) - Size*.5f, 0);
                float dz = Mathf.Max(Mathf.Abs(patrol.y - (z+.5f)*Size) - Size*.5f, 0);
                var target = allFine ? Detail.Fine : Target(At(x,z), dx*dx + dz*dz);
                if (target != At(x,z)) Replace(x, z, target);
            }
            Physics.SyncTransforms();
        }

        Slot Take()
        {
            if (empty.Count != 0) return empty.Pop();
            var go = new GameObject();
            go.transform.SetParent(root, false);
            return new Slot { filter = go.AddComponent<MeshFilter>(), renderer = go.AddComponent<MeshRenderer>(),
                collider = go.AddComponent<MeshCollider>() };
        }

        void Replace(int x, int z, Detail next)
        {
            var slot = tiles[x,z] ?? Take();
            var old = slot.mesh;
            if (slot.detail == Detail.Fine) FineTiles--;
            if (slot.detail == Detail.Coarse) CoarseTiles--;
            if (next != Detail.Off)
            {
                // 先做完新网格，再一次提交给渲染和物理；不在两次提交之间移动机甲。
                var mesh = MakeMesh(x, z, next);
                var added = Counts.Measure(mesh);
                live.vertices += added.vertices; live.indices += added.indices; live.bytes += added.bytes;
                peak.vertices = Mathf.Max(peak.vertices, live.vertices);
                peak.indices = Mathf.Max(peak.indices, live.indices);
                // 先合计同一时刻全部活网格的字节，再取峰值；不能把不同采样时刻的分项峰值相加。
                peak.bytes = System.Math.Max(peak.bytes, live.bytes);
                slot.filter.transform.localPosition = new Vector3(x*Size, 0, z*Size);
                slot.filter.gameObject.name = $"Sector {x:D2}-{z:D2}";
                slot.mesh = slot.filter.sharedMesh = slot.collider.sharedMesh = mesh;
                var material = next == Detail.Fine ? fine : coarse;
                slot.renderer.sharedMaterial = material;
                tint.SetColor("_Color", material.color * (((x+z)%2 == 0) ? 1f : .86f));
                slot.renderer.SetPropertyBlock(tint);
                slot.filter.gameObject.SetActive(true);
                tiles[x,z] = slot;
                if (next == Detail.Fine) FineTiles++; else CoarseTiles++;
            }
            else
            {
                slot.mesh = slot.filter.sharedMesh = slot.collider.sharedMesh = null;
                slot.filter.gameObject.SetActive(false);
                empty.Push(slot);
                tiles[x,z] = null;
            }
            slot.detail = next;
            if (old)
            {
                retired.Add(new Retired { mesh = old, counts = Counts.Measure(old) });
                Object.Destroy(old);
            }
        }

        // Destroy 在帧末才释放。换绑不等于网格已经死亡，不能在 Replace 时立刻减去旧资源。
        public void CollectDestroyed()
        {
            for (int i = retired.Count-1; i >= 0; i--)
            {
                var item = retired[i];
                if (item.mesh) continue;
                live.vertices -= item.counts.vertices; live.indices -= item.counts.indices; live.bytes -= item.counts.bytes;
                retired.RemoveAt(i);
            }
        }

        public void Clear()
        {
            for (int z = 0; z < Rows; z++)
            for (int x = 0; x < Columns; x++)
                if (tiles[x,z] != null) Replace(x, z, Detail.Off);
        }

        public void BeginRun()
        {
            if (live.vertices != 0) throw new System.InvalidOperationException("Previous terrain is still live.");
            peak = default;
        }

        public void Dispose()
        {
            foreach (var slot in tiles)
                if (slot != null && slot.mesh) Object.Destroy(slot.mesh);
            if (root) Object.Destroy(root.gameObject);
        }

        // 世界坐标采样，同一条坡不会随地块或策略重新起算。法线也用同一高度场，兼顾块边光照。
        static float Height(float x, float z) => .045f*x + 1.8f*Mathf.Sin(x*.14f) +
            1.4f*Mathf.Cos(z*.20f) + .36f*Mathf.Sin(.71f*x + .37f*z);

        internal static Mesh MakeMesh(int tx, int tz, Detail detail)
        {
            const int rim = 16;
            int n = detail == Detail.Fine ? rim : 4;
            int row = n+1;
            var vertices = new List<Vector3>(row*row+60);
            var normals = new List<Vector3>(vertices.Capacity);
            var indices = new List<int>(n*n*6+240);
            int Add(float x, float z)
            {
                float wx = tx*Size+x, wz = tz*Size+z;
                vertices.Add(new Vector3(x, Height(wx,wz), z));
                const float e = .02f;
                normals.Add(new Vector3(Height(wx-e,wz)-Height(wx+e,wz), 2*e,
                    Height(wx,wz-e)-Height(wx,wz+e)).normalized);
                return vertices.Count-1;
            }
            void Tri(int a, int b, int c) { indices.Add(a); indices.Add(b); indices.Add(c); }
            float step = (float)Size/n;
            for (int z = 0; z <= n; z++)
            for (int x = 0; x <= n; x++) Add(x*step, z*step);
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int a = z*row+x, b = a+row, c = b+1, d = a+1;
                if (n == rim || (x != 0 && z != 0 && x != n-1 && z != n-1))
                { Tri(a,b,c); Tri(a,c,d); continue; }

                // 粗块内部降采样，外圈仍与精细块共用 16 段。边格用中心扇形接回粗格，
                // 两边不仅端点高度相同，每条边的整段折线也相同，不依赖裙边遮住裂缝。
                int center = Add((x+.5f)*step, (z+.5f)*step);
                void Edge(int start, int end, bool boundary)
                {
                    int last = start, segments = boundary ? rim/n : 1;
                    for (int k = 1; k < segments; k++)
                    {
                        var p = Vector3.Lerp(vertices[start], vertices[end], (float)k/segments);
                        int v = Add(p.x, p.z);
                        Tri(center, last, v); last = v;
                    }
                    Tri(center, last, end);
                }
                Edge(a,b,x == 0); Edge(b,c,z == n-1); Edge(c,d,x == n-1); Edge(d,a,z == 0);
            }
            var mesh = new Mesh { name = $"{MeshPrefix}{tx}-{tz} {detail}" };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetTriangles(indices, 0);
            return mesh;
        }
    }
}
