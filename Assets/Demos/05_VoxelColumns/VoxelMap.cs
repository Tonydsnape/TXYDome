using System;
using UnityEngine;

namespace TXYDome.VoxelColumns
{
    [Serializable]
    public struct SolidBox { public Vector3Int min, max; } // 两端都包含。

    public sealed class VoxelMap
    {
        public const int Height = 16;
        public readonly int Width, Depth;
        readonly byte[] dense;
        readonly ushort[] columns;
        public int DenseBytes => dense.Length;
        public int PackedBytes => columns.Length * sizeof(ushort);

        public VoxelMap(int width, int depth, SolidBox[] solids)
        {
            if (width <= 0 || depth <= 0 || solids == null) throw new ArgumentException("Missing voxel map dimensions or solids.");
            Width = width; Depth = depth;
            columns = new ushort[checked(width*depth)];
            dense = new byte[checked(columns.Length*Height)];
            foreach (SolidBox box in solids)
            {
                if (box.min.x < 0 || box.min.y < 0 || box.min.z < 0 || box.max.x >= Width || box.max.y >= Height || box.max.z >= Depth
                    || box.min.x > box.max.x || box.min.y > box.max.y || box.min.z > box.max.z)
                    throw new ArgumentOutOfRangeException(nameof(solids), "Solid box outside map or reversed.");
                for (int z = box.min.z; z <= box.max.z; z++)
                    for (int x = box.min.x; x <= box.max.x; x++)
                        for (int y = box.min.y; y <= box.max.y; y++) dense[(z*Width + x)*Height + y] = 1;
            }
            // 只从已烘焙的同一张地图压缩，不在优化分支重画一遍地形。位图保留桥下的空洞。
            for (int i = 0; i < columns.Length; i++)
                for (int y = 0; y < Height; y++)
                    if (dense[i*Height + y] != 0) columns[i] |= (ushort)(1 << y);
        }

        public bool DenseCell(int x, int y, int z) => dense[(z*Width+x)*Height+y] != 0;
        public ushort Column(int x, int z) => columns[z*Width+x];
        bool Outside(int x, int y, int z) => x < 0 || x >= Width || y < 0 || z < 0 || z >= Depth;

        public int CastDense(int x, int y, int z, out int reads)
        {
            reads = 0;
            if (Outside(x, y, z)) return -1;
            for (int h = Mathf.Min(y, Height-1); h >= 0; h--)
            {
                reads++;
                if (DenseCell(x, h, z)) return h;
            }
            return -1;
        }

        public int CastPacked(int x, int y, int z, out int reads)
        {
            reads = 0;
            if (Outside(x, y, z)) return -1;
            reads = 1;
            // 只保留起点及以下的层；用 32 位临时数，y=15 时左移 16 仍然有效。
            int bits = Column(x, z) & ((1 << (Mathf.Min(y, Height-1)+1))-1);
            if (bits == 0) return -1;
            // 最高置位就是沿 -Y 第一次碰到的层。四次半区判定不用逐个访问空单元。
            int hit = 0;
            if (bits >= 256) { bits >>= 8; hit += 8; }
            if (bits >= 16) { bits >>= 4; hit += 4; }
            if (bits >= 4) { bits >>= 2; hit += 2; }
            return hit + (bits >= 2 ? 1 : 0);
        }
    }
}
