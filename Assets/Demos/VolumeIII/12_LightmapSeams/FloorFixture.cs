using UnityEngine;

namespace TXYDome.VolumeIII.LightmapSeams
{
    static class FloorFixture
    {
        internal const int Size = 128, Across = 48, Along = 64;
        internal const float HalfWidth = 2f, HalfDepth = 1.06f, ShadowX = 1.10f;

        // 坐标指向 texel 中心；右岛旋转四分之一圈，共边在图集上分别是竖边和横边。
        internal static Vector2Int Pixel(int chart, int u, int v) => chart == 0
            ? new Vector2Int(7 + u, 8 + v) : new Vector2Int(60 + v, 115 - u);

        internal static Mesh MakeMesh()
        {
            var vertices = new Vector3[8];
            var uv2 = new Vector2[8];
            for (int c = 0; c < 2; c++)
                for (int k = 0; k < 4; k++)
                {
                    int u = k % 2, v = k / 2;
                    vertices[4*c+k] = new Vector3((c + u - 1) * HalfWidth, 0, (2*v-1) * HalfDepth);
                    uv2[4*c+k] = ((Vector2)Pixel(c, u*Across, v*Along) + Vector2.one*.5f) / Size;
                }
            return new Mesh { name = "Two floor panels / disjoint UV2", vertices = vertices, uv2 = uv2,
                triangles = new[] { 0,2,1, 1,2,3, 4,6,5, 5,6,7 } };
        }

        internal static Texture2D MakeSource()
        {
            var pixels = new Color32[Size*Size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(23, 31, 40, 255);
            for (int c = 0; c < 2; c++)
                for (int v = 0; v <= Along; v++)
                    for (int u = 0; u <= Across; u++)
                    {
                        float x = HalfWidth * (c-1 + (float)u/Across), z = 2f*v/Along-1;
                        // 确定性的教学合成烘焙：斜向窗影连续越过拼板；右侧另有必须保留的遮挡边。
                        float rail = Mathf.Abs(Mathf.Repeat(z*.86f - x*.29f + .5f, 1f) - .5f);
                        float light = .51f + .14f * Mathf.Cos(x*1.1f-z*.7f)
                            + .10f*z - .12f*(1-Mathf.SmoothStep(0, 1, (rail-.032f)/.075f));
                        if (x >= ShadowX) light -= .27f;
                        // 模拟两个岛独立估计时边界一侧偏亮、一侧偏暗；修复器不知道这个误差函数。
                        float d = (c == 0 ? Across-u : u) / 3.7f;
                        light += (c == 0 ? .19f : -.16f) * (.90f + .10f*Mathf.Sin(3*z)) * Mathf.Exp(-d*d);
                        Vector2Int p = Pixel(c,u,v);
                        pixels[p.y*Size+p.x] = new Color(light*1.05f, light*.94f, light*.76f, 1);
                    }
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true) {
                name = "Synthetic baked irradiance (linear)", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear };
            texture.SetPixels32(pixels); texture.Apply(false);
            return texture;
        }
    }
}
