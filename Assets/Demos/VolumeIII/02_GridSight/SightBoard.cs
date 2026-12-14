using System.Collections.Generic;
using UnityEngine;

namespace TXYDome.VolumeIII.GridSight
{
    // 地形和棋子分层：记忆只着色地形纹理，不能把信标图案烙在地图上。
    internal sealed class SightBoard
    {
        internal const int Tile = 32;
        internal static readonly Color32 Unknown = RGB(0x192a38), Memory = RGB(0x465964), Live = RGB(0xa6c9b9);
        internal static readonly Color32 Amber = RGB(0xffcc66), Cyan = RGB(0x6fe3ed), Coral = RGB(0xff765c);
        static readonly Color32 Ink = RGB(0x112632), White = RGB(0xfff0cc);
        internal static Color32 RGB(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);

        readonly SightGrid grid;
        readonly Texture2D ground;
        readonly SpriteRenderer alpha, bravo;
        readonly List<Sprite> sprites = new List<Sprite>(4);
        internal readonly SpriteRenderer Beacon;
        readonly Color32[][] tiles = new Color32[18][];
        readonly int[] last;
        readonly GameObject root;

        internal SightBoard(SightGrid grid)
        {
            this.grid = grid;
            root = new GameObject("Passage / map and contacts");
            last = new int[grid.Width * grid.Height];
            for (int i = 0; i < last.Length; i++) last[i] = -1;
            for (int i = 0; i < tiles.Length; i++)
                tiles[i] = PaintTile((Fog)(i / 6), i % 6 >= 3, i % 3);
            ground = Texture(grid.Width * Tile, grid.Height * Tile);
            var surface = Renderer("Survey grid", ground, Vector2.zero, 0);
            surface.transform.position = new Vector3(-.5f, -.5f, 0);
            alpha = Renderer("Scout A", Token(0), Vector2.one * .5f, 2);
            bravo = Renderer("Scout B", Token(1), Vector2.one * .5f, 2);
            Beacon = Renderer("Relay beacon", Token(2), Vector2.one * .5f, 1);
            Beacon.transform.position = (Vector2)grid.Target;
        }

        static Texture2D Texture(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };

        SpriteRenderer Renderer(string name, Texture2D texture, Vector2 pivot, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), pivot, Tile, 0, SpriteMeshType.FullRect);
            sprites.Add(r.sprite);
            r.sortingOrder = order;
            return r;
        }

        static Color32[] PaintTile(Fog fog, bool wall, int seed)
        {
            var pixels = new Color32[Tile * Tile];
            bool known = fog != Fog.Unknown, live = fog == Fog.Live;
            Color32 fill = live ? Live : known ? Memory : Unknown;
            Color32 seam = live ? RGB(0x819f96) : known ? RGB(0x354854) : RGB(0x223542);
            Color32 detail = live ? RGB(0x8db0a1) : known ? RGB(0x52646b) : RGB(0x243542);
            for (int y = 0; y < Tile; y++)
            for (int x = 0; x < Tile; x++)
            {
                Color32 c = x == 0 || y == 0 ? seam : fill;
                if (!known)
                {
                    if (y == 16 && x >= 15 && x <= 17 || x == 16 && y >= 15 && y <= 17) c = detail;
                }
                else if (wall)
                {
                    // 墙面、砖缝和迎光边在记忆态保留轮廓，但降低亮度。
                    if (x >= 2 && x <= 29) c = live ? RGB(0x516a6b) : RGB(0x35434e);
                    if (x >= 4 && x <= 27 && y % 16 >= 2)
                        c = live ? RGB(0x738a83) : RGB(0x42525b);
                    if (x >= 4 && x <= 27 && y % 16 == 14 ||
                        x == (y < 16 ? 12 : 22) && y % 16 > 2)
                        c = live ? RGB(0x9ca99a) : RGB(0x5c6969);
                }
                else if ((x == 8 + seed * 4 || x == 9 + seed * 4) && y == 23 - seed * 2 ||
                         x == 22 - seed * 3 && y >= 8 && y <= 9)
                    c = detail;
                pixels[y * Tile + x] = c;
            }
            return pixels;
        }

        static Texture2D Token(int kind)
        {
            var tex = Texture(Tile, Tile);
            var px = new Color32[Tile * Tile];
            Color32 suit = kind == 0 ? Amber : kind == 1 ? Cyan : Coral;
            for (int y = 0; y < Tile; y++)
            for (int x = 0; x < Tile; x++)
            {
                int dx = Mathf.Abs(x - 16), dy = Mathf.Abs(y - 16);
                Color32 c = default;
                if (kind == 2)
                {
                    int d = dx + dy;
                    if (d <= 13) c = d >= 11 || d <= 7 && d >= 5 ? Ink : suit;
                    if (d <= 3) c = White;
                }
                else
                {
                    // 六边形标牌与 A/B 字形让队员不依赖颜色来区分。
                    if (dx <= 12 && dy <= 11 && dx + dy <= 18)
                        c = dx >= 10 || dy >= 9 || dx + dy > 15 ? Ink : suit;
                    int row = (20 - y) / 2, col = (x - 11) / 2;
                    if (x >= 11 && x < 21 && y > 10 && y <= 20)
                    {
                        const string a = "0111010001111111000110001";
                        const string b = "1111010001111101000111110";
                        if ((kind == 0 ? a : b)[row * 5 + col] == '1') c = Ink;
                    }
                }
                px[y * Tile + x] = c;
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            return tex;
        }

        internal void Refresh()
        {
            bool dirty = false;
            for (int y = 0; y < grid.Height; y++)
            for (int x = 0; x < grid.Width; x++)
            {
                var p = new Vector2Int(x, y);
                int index = (int)grid.State(p) * 6 + (grid.Blocked(p) ? 3 : 0) + (x * 2 + y) % 3;
                int i = y * grid.Width + x;
                if (last[i] == index) continue;
                last[i] = index;
                ground.SetPixels32(x * Tile, y * Tile, Tile, Tile, tiles[index]);
                dirty = true;
            }
            if (dirty) ground.Apply(false);
            alpha.transform.position = (Vector2)grid.Scout(0);
            bravo.transform.position = (Vector2)grid.Scout(1);
            Beacon.enabled = grid.State(grid.Target) == Fog.Live;
        }

        internal void Dispose()
        {
            foreach (var sprite in sprites)
            {
                Object.Destroy(sprite.texture);
                Object.Destroy(sprite);
            }
            if (root) Object.Destroy(root);
        }
    }
}
