using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TXYDome.Caldera.Editor
{
    // 离线端刻意从三角形汤开始；Player 不包含生成公式或任意一层预制 Mesh。
    public static class CalderaSource
    {
        public const string AssetPath = "Assets/Demos/07_CalderaStream/Caldera.bytes";
        public const int Cells = 64;
        public const float Width = 8, Ceiling = 4;
        const int Base = 8, Stages = 4;

        static Vector3 Sample(int i, int j)
        {
            float x = Width*((float)i/Cells-.5f), z = Width*((float)j/Cells-.5f);
            float u = (x+.26f*z)/2.6f, v = (z-.15f*x)/2.12f;
            float r = Mathf.Sqrt(u*u+v*v), t = Mathf.Atan2(v,u);
            float rim = .74f+.095f*Mathf.Cos(3*t)+.06f*Mathf.Sin(5*t);
            float d = (r-rim)/.19f;
            float ridge = Mathf.Exp(-d*d);
            float apron = 1.14f*Mathf.Exp(-1.85f*r*r);
            float fissures = .16f*Mathf.Sin(8*t+3*r)+.11f*Mathf.Cos(13*t-4*r);
            float h = .07f + apron + ridge*(1.63f+fissures+.38f*Mathf.Sin(t)) +
                .39f*Mathf.Exp(-((x-1.6f)*(x-1.6f)+(z+1)*(z+1))*3);
            return new Vector3(x,h,z);
        }

        public static Vector3[] TriangleSoup()
        {
            var grid = new Vector3[(Cells+1)*(Cells+1)];
            for (int z = 0; z <= Cells; z++)
            for (int x = 0; x <= Cells; x++) grid[z*(Cells+1)+x] = Sample(x,z);
            var soup = new Vector3[Cells*Cells*6];
            int k = 0;
            for (int z = 0; z < Cells; z++)
            for (int x = 0; x < Cells; x++)
            {
                int a = z*(Cells+1)+x, right = a+1, far = a+Cells+1;
                soup[k++] = grid[a]; soup[k++] = grid[far]; soup[k++] = grid[right];
                soup[k++] = grid[right]; soup[k++] = grid[far]; soup[k++] = grid[far+1];
            }
            return soup;
        }

        public static byte[] Encode(Vector3[] soup, out int unique)
        {
            if (soup.Length != Cells*Cells*6) throw new InvalidDataException("Expected two triangles per cell.");
            var heights = new Dictionary<Vector2Int,float>();
            // 用格坐标焊接三角角点。只有预期的对角线/绕序才能省略索引；
            // 冲突高度、非格点或不匹配的拓扑都拒绝，而不是悄悄“修复”输入。
            int[] dx = {0,0,1,1,0,1}, dz = {0,1,0,0,1,1};
            for (int k = 0; k < soup.Length; k++)
            {
                var p = soup[k];
                int x = k/6%Cells+dx[k%6], z = k/6/Cells+dz[k%6];
                if (p.x != Width*((float)x/Cells-.5f) || p.z != Width*((float)z/Cells-.5f) || !(p.y >= 0 && p.y <= Ceiling))
                    throw new InvalidDataException("Not a canonical CAL1 triangle.");
                var key = new Vector2Int(x,z);
                if (heights.TryGetValue(key,out var h) && h != p.y) throw new InvalidDataException("Conflicting shared height.");
                heights[key] = p.y;
            }
            unique = heights.Count;
            using (var output = new MemoryStream())
            using (var w = new BinaryWriter(output))
            {
                w.Write(CalderaStream.Magic); w.Write((byte)Base); w.Write((byte)Stages); w.Write(Width); w.Write(Ceiling);
                for (int cells = Base; cells <= Cells; cells *= 2)
                for (int z = 0; z <= cells; z++)
                for (int x = 0; x <= cells; x++)
                {
                    if (cells > Base && x%2 == 0 && z%2 == 0) continue;
                    float h = heights[new Vector2Int(x*Cells/cells,z*Cells/cells)];
                    w.Write((ushort)Mathf.RoundToInt(h/Ceiling*65535));
                }
                return output.ToArray();
            }
        }

        [MenuItem("Demo Lab/07 Caldera stream/Rebake packet")]
        public static void Bake()
        {
            byte[] data = Encode(TriangleSoup(),out int unique);
            File.WriteAllBytes(AssetPath,data);
            AssetDatabase.ImportAsset(AssetPath,ImportAssetOptions.ForceSynchronousImport);
            Debug.Log($"[CAL1] Baked {unique} vertices to {data.Length} bytes.");
        }
    }
}
