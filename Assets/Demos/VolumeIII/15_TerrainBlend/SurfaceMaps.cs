using System;
using TXYDome.VolumeII;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace TXYDome.VolumeIII.TerrainBlend
{
    internal static class SurfaceMaps
    {
        internal const int Width = PatrolTerrain.Columns * PatrolTerrain.Size;
        internal const int Depth = PatrolTerrain.Rows * PatrolTerrain.Size;
        const int Density = 4;

        // 世界空间的泥带穿过草坡和岩脊。两个观察点恰好跨过 8 m 地块的边界。
        static Vector2 Distribution(float x, float z)
        {
            float dx = x - 48;
            float bend = Mathf.Sin(dx * Mathf.PI / 12);
            float rough = Mathf.PerlinNoise(x * .58f, z * .58f) - .5f;
            float offset = z - 22.8f + .025f*dx - 2.1f*bend + .85f*rough*bend;
            float mud = Mathf.Clamp01(1 - Mathf.Abs(offset) / 3);
            float ridge = .5f + .47f * Mathf.Sin(.31f * dx + .5f * (z - 24.8f)) +
                .14f * dx + .65f * rough * bend;
            // 山脊以外也保留草、石斑块，不把路线两端涂成单色。
            float rock = Mathf.Lerp(Mathf.Clamp01(ridge), Mathf.Clamp01(.5f + 2.7f *
                (Mathf.PerlinNoise(x * .17f, z * .17f) - .5f)), Mathf.InverseLerp(25, 33, Mathf.Abs(dx)));
            return new Vector2((1 - rock) * (1 - mud), rock * (1 - mud));
        }

        // 高两位是材质对 ID：0 草石、1 草泥、2 石泥；低六位是第二种材质的占比。
        // 从已经量化的完整权重取前两层，避免把两个不同的生成器误差算到压缩头上。
        static byte Pack(int grass, int rock)
        {
            int mud = 255 - grass - rock;
            if (mud <= grass && mud <= rock) return (byte)Mathf.RoundToInt(63f * rock / (grass + rock));
            if (rock <= grass) return (byte)(64 + Mathf.RoundToInt(63f * mud / (grass + mud)));
            return (byte)(128 + Mathf.RoundToInt(63f * mud / (rock + mud)));
        }

        internal static (Texture2D weights, Texture2D pairs) Controls()
        {
            const int w = Width * Density, h = Depth * Density;
            if (!SystemInfo.IsFormatSupported(GraphicsFormat.R8G8_UNorm, FormatUsage.Linear) ||
                !SystemInfo.IsFormatSupported(GraphicsFormat.R8_UNorm, FormatUsage.Sample))
                throw new NotSupportedException("III15 needs filterable linear RG8 and readable R8 on the GPU.");
            var weights = new Texture2D(w, h, TextureFormat.RG16, false, true) {
                name = "Grass, rock (mud implicit)", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pairs = new Texture2D(w, h, TextureFormat.R8, false, true) {
                name = "Pair ID + mix", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            var rg = weights.GetRawTextureData<byte>();
            var ids = pairs.GetRawTextureData<byte>();
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                var v = Distribution((x + .5f) / Density, (y + .5f) / Density);
                rg[2*i] = (byte)Mathf.RoundToInt(255 * v.x);
                rg[2*i+1] = (byte)Mathf.Min(255 - rg[2*i], Mathf.RoundToInt(255 * v.y));
                ids[i] = Pack(rg[2*i], rg[2*i+1]);
            }
            weights.Apply(false); pairs.Apply(false);
            return (weights, pairs);
        }

        // 周期噪声让重复铺设的细节贴图在首尾也连续。石块使用最近两颗种子的距离差刻出裂隙。
        static float Noise(float u, float v, int w, int h)
        {
            float Hash(int i, int j)
            {
                uint n = (uint)(i%w + (j%h)*137);
                n = (n ^ (n >> 7)) * 2654435761u;
                return ((n ^ (n >> 16)) & 65535) / 65535f;
            }
            int x = Mathf.FloorToInt(u), y = Mathf.FloorToInt(v);
            float s = Mathf.SmoothStep(0,1,u-x), t = Mathf.SmoothStep(0,1,v-y);
            return Mathf.Lerp(Mathf.Lerp(Hash(x,y),Hash(x+1,y),s), Mathf.Lerp(Hash(x,y+1),Hash(x+1,y+1),s),t);
        }

        static float Stone(float u, float v)
        {
            float a = 10, b = 10;
            int x = Mathf.FloorToInt(u), y = Mathf.FloorToInt(v);
            for (int j = y-1; j <= y+1; j++)
            for (int i = x-1; i <= x+1; i++)
            {
                int ix = (i+8)%8, iy = (j+8)%8;
                float dx = i + .15f + .7f * Mathf.Repeat(ix*.781f + iy*.431f,1) - u;
                float dy = j + .15f + .7f * Mathf.Repeat(iy*.612f - ix*.537f,1) - v;
                float d = dx*dx + dy*dy;
                if (d < a) { b = a; a = d; }
                else if (d < b) b = d;
            }
            return Mathf.SmoothStep(0,1, (b-a)*6) - .48f*a;
        }

        internal static Texture2D Layer(int layer)
        {
            const int size = 256;
            var map = new Texture2D(size, size, TextureFormat.RGBA32, true) {
                name = new[] { "Grass", "Rock", "Mud" }[layer], filterMode = FilterMode.Trilinear };
            var grain = new System.Random(1500 + layer);
            var texels = map.GetPixelData<Color32>(0);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                float n = Noise(u*16, v*16, 16,16), grit = (float)grain.NextDouble() - .5f;
                Color c;
                if (layer == 0)
                {
                    float blades = Noise(104*(1+u) + 3*Mathf.Sin(6.283185f*v), 27*v, 104,27);
                    c = Color.Lerp(new Color32(41,73,40,255), new Color32(183,195,81,255),
                        .48f*n + .52f*blades + .44f*grit);
                }
                else if (layer == 1)
                {
                    float rock = Stone(8*u + .24f*n, 8*v + .2f*n);
                    c = Color.Lerp(new Color32(60,67,81,255), new Color32(201,208,212,255),
                        .58f*rock + .46f*n + .27f*grit);
                }
                else
                    c = Color.Lerp(new Color32(85,41,27,255), new Color32(197,125,65,255),
                        .66f*n + .34f*Noise(53*u,53*v,53,53) + .38f*grit);
                texels[y*size+x] = c;
            }
            map.Apply(true);
            return map;
        }
    }
}
