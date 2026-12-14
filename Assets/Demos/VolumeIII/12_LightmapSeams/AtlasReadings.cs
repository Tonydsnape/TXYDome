using UnityEngine;

namespace TXYDome.VolumeIII.LightmapSeams
{
    internal sealed class AtlasReadings
    {
        internal float seamBefore, seamAfter, shadowBefore, shadowAfter, maxMidpointError;
        internal int outside, outsideChanged, bandChanged;

        static Color32[] Read(RenderTexture atlas)
        {
            var old = RenderTexture.active;
            var cpu = new Texture2D(atlas.width, atlas.height, TextureFormat.RGBA32, false, true);
            try
            {
                RenderTexture.active = atlas;
                cpu.ReadPixels(new Rect(0,0,atlas.width,atlas.height), 0,0, false);
                return cpu.GetPixels32();
            }
            finally { RenderTexture.active = old; Object.Destroy(cpu); }
        }

        internal static float Luma(Color32 c) => (.2126f*c.r + .7152f*c.g + .0722f*c.b) / 255f;

        internal static AtlasReadings Measure(Texture2D input, RenderTexture output, SeamTopology.Pair[] pairs)
        {
            var desc = output.descriptor; desc.enableRandomWrite = false;
            var tmp = RenderTexture.GetTemporary(desc);
            Color32[] raw;
            try { Graphics.CopyTexture(input,tmp); raw = Read(tmp); }
            finally { RenderTexture.ReleaseTemporary(tmp); }
            var fixedPixels = Read(output);
            var m = new AtlasReadings();
            var band = new bool[raw.Length];
            int Index(Vector2Int p) => p.y * output.width + p.x;
            float Jump(Color32[] map, Vector2Int a, Vector2Int b) => Mathf.Abs(Luma(map[Index(a)]) - Luma(map[Index(b)]));
            foreach (var pair in pairs)
            {
                m.seamBefore += Jump(raw,pair.a,pair.b); m.seamAfter += Jump(fixedPixels,pair.a,pair.b);
                float target = (Luma(raw[Index(pair.a)]) + Luma(raw[Index(pair.b)]))*.5f;
                m.maxMidpointError = Mathf.Max(m.maxMidpointError, Mathf.Max(
                    Mathf.Abs(Luma(fixedPixels[Index(pair.a)])-target), Mathf.Abs(Luma(fixedPixels[Index(pair.b)])-target)));
                for (int j = 0; j < SeamTopology.Band; j++)
                    band[Index(pair.a + j*pair.stepA)] = band[Index(pair.b + j*pair.stepB)] = true;
            }
            m.seamBefore /= pairs.Length; m.seamAfter /= pairs.Length;
            int shadow = Mathf.CeilToInt(FloorFixture.ShadowX / FloorFixture.HalfWidth * FloorFixture.Across);
            for (int v = 0; v <= FloorFixture.Along; v++)
            {
                var a = FloorFixture.Pixel(1, shadow-1,v); var b = FloorFixture.Pixel(1,shadow,v);
                m.shadowBefore += Jump(raw,a,b); m.shadowAfter += Jump(fixedPixels,a,b);
            }
            m.shadowBefore /= FloorFixture.Along+1; m.shadowAfter /= FloorFixture.Along+1;
            for (int i = 0; i < raw.Length; i++)
            {
                Color32 a = raw[i], b = fixedPixels[i];
                bool changed = a.r != b.r || a.g != b.g || a.b != b.b || a.a != b.a;
                if (!band[i]) { m.outside++; if (changed) m.outsideChanged++; }
                else if (changed) m.bandChanged++;
            }
            return m;
        }
    }
}
