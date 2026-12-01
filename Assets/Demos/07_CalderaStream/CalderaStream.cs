using System;
using System.IO;
using UnityEngine;

namespace TXYDome.Caldera
{
    // CAL1：规则单值高度场专用。头部之后的一块只含本层新增的高度，
    // 既不保存旧顶点，也不保存可从规则格推导的 X、Z 和三角索引。
    public sealed class CalderaStream
    {
        public const int HeaderSize = 14;
        public const uint Magic = 0x314C4143; // "CAL1"，小端
        readonly Mesh target;
        byte[] pending = new byte[HeaderSize];
        int filled;
        Vector3[] points;
        int baseCells;
        float width, ceiling;
        public int Received { get; private set; }
        public int CommittedBytes { get; private set; }
        public int Stage { get; private set; }
        public int Stages { get; private set; }
        public int Cells { get; private set; }
        public int FinalCells => Stages == 0 ? 0 : baseCells << (Stages-1);
        public int BytesNeeded => pending.Length-filled;
        public bool Complete => Stages > 0 && Stage == Stages;
        public CalderaStream(Mesh target) { this.target = target; target.Clear(); }
        static int Points(int cells) => (cells+1)*(cells+1);

        public void Push(byte[] source, int offset, int count)
        {
            if (source == null || offset < 0 || count < 0 || offset > source.Length-count)
                throw new ArgumentOutOfRangeException(nameof(count));
            while (count > 0)
            {
                if (Complete) throw new InvalidDataException("Bytes after the last CAL1 block.");
                // 模拟运输边界：只复制调用方交付的区间。即使数组后面还有数据，
                // 解码器也不保留源引用；半个块不能让渲染状态前进一步。
                int n = Math.Min(BytesNeeded,count);
                Buffer.BlockCopy(source,offset,pending,filled,n);
                offset += n; count -= n; Received += n; filled += n;
                if (filled != pending.Length) continue;
                if (Stages == 0) ReadHeader(); else CommitBlock();
                filled = 0;
                if (Complete) pending = Array.Empty<byte>();
                else
                {
                    int next = Stage == 0 ? baseCells : Cells*2;
                    pending = new byte[2*(Points(next)-(Stage == 0 ? 0 : Points(Cells)))];
                }
            }
        }

        void ReadHeader()
        {
            using (var r = new BinaryReader(new MemoryStream(pending,false)))
            {
                if (r.ReadUInt32() != Magic) throw new InvalidDataException("Expected CAL1 header.");
                baseCells = r.ReadByte(); Stages = r.ReadByte();
                width = r.ReadSingle(); ceiling = r.ReadSingle();
                if (baseCells == 0 || Stages < 1 || Stages > 8 || (baseCells << (Stages-1)) > 128 ||
                    !(width > 0 && width <= 10000 && ceiling > 0 && ceiling <= 10000))
                    throw new InvalidDataException("Unsupported CAL1 dimensions or range.");
            }
        }

        void CommitBlock()
        {
            int cells = Stage == 0 ? baseCells : 2*Cells, row = cells+1;
            var next = new Vector3[row*row];
            int k = 0;
            for (int z = 0; z <= cells; z++)
            for (int x = 0; x <= cells; x++)
            {
                int i = z*row+x;
                if (Stage > 0 && (x%2 == 0 && z%2 == 0))
                {
                    // 边长翻倍后，偶行偶列就是旧格点；其余格点依次消费两个字节。
                    next[i] = points[(z/2)*(Cells+1)+x/2];
                    continue;
                }
                int q = pending[k] | (pending[k+1]<<8); k += 2;
                next[i] = new Vector3(width*((float)x/cells-.5f),ceiling*q/65535f,width*((float)z/cells-.5f));
            }
            var indices = new int[cells*cells*6];
            k = 0;
            for (int z = 0; z < cells; z++)
            for (int x = 0; x < cells; x++)
            {
                int a = z*row+x, b = a+row, c = a+1, d = b+1;
                indices[k++] = a; indices[k++] = b; indices[k++] = c;
                indices[k++] = c; indices[k++] = b; indices[k++] = d;
            }
            target.Clear(); target.vertices = next; target.triangles = indices;
            target.RecalculateNormals();
            points = next; Cells = cells; Stage++; CommittedBytes = Received;
        }

        public void Finish()
        {
            if (!Complete) throw new EndOfStreamException($"Incomplete CAL1 stream: {Received} bytes, stage {Stage}.");
        }
    }
}
