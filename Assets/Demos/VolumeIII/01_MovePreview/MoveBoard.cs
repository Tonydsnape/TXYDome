using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TXYDome.VolumeIII.MovePreview
{
    internal sealed class MoveBoard : IDisposable
    {
        internal static Color32 RGB(int c) => new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
        internal static readonly Color32 Amber = RGB(0xffc875), Mint = RGB(0x64e4c2), Coral = RGB(0xff856f);
        const int Tile = 40;
        internal const float Spacing = 14;
        readonly GameObject root;
        readonly List<Sprite> sprites = new List<Sprite>();
        readonly Sprite open, shut;
        readonly SpriteRenderer[] doors = new SpriteRenderer[2];
        internal readonly SpriteRenderer[] Actors = new SpriteRenderer[2];
        readonly SpriteRenderer anchor, missed, vector;
        internal MoveBoard(Passage map)
        {
            root = new GameObject("Passage / two client views");
            var terrain = Paint(map.Width * Tile, map.Height * Tile, (x, y) =>
            {
                int u = x % Tile, v = y % Tile, cx = x / Tile, cy = y / Tile;
                if (map.Wall(cx, cy))
                {
                    if (u < 3 || u > 36 || v < 2) return RGB(0x243b4b);
                    return v == 2 || u == 3 || v == 21 || (u + (v > 21 ? 9 : 0)) % 20 == 6 ? RGB(0x75939d) : RGB(0x526d7b);
                }
                if (u == 0 || v == 0) return RGB(0x324a59);
                if (cy == 4 && v >= 18 && v <= 20 && u < 9) return RGB(0x557c7e);
                if ((u == 19 || v == 19) && u >= 17 && u <= 21 && v >= 17 && v <= 21) return RGB(0x395263);
                return (cx + cy) % 2 == 0 ? RGB(0x283e4e) : RGB(0x2a4151);
            });
            open = Paint(Tile, Tile, (x, y) => (y < 3 || y > 36) && x > 3 && x < 36 ? Mint : default);
            shut = Paint(Tile, Tile, (x, y) => x < 3 || x > 36 ? RGB(0x522f37) :
                (x + y) % 14 < 6 ? RGB(0xc3685e) : RGB(0x794854));
            var ring = Paint(Tile, Tile, (x, y) => {
                float d = new Vector2(x - 19.5f, y - 19.5f).magnitude;
                return d > 15 && d < 17 ? RGB(0xe4eff0) : default;
            });
            for (int i = 0; i < 2; i++)
            {
                Place("Passage " + i, terrain, i, new Vector2((map.Width - 1) / 2f, (map.Height - 1) / 2f), 0);
                doors[i] = Place("Client-known gate " + i, open, i, Passage.Gate, 1);
                Color32 color = i == 0 ? Amber : Mint;
                var token = Paint(Tile, Tile, (x, y) => {
                    int dx = Mathf.Abs(x - 20), dy = Mathf.Abs(y - 20);
                    if (dx * dx + dy * dy > 165) return default;
                    if (dx * dx + dy * dy > 104) return RGB(0x11232f);
                    return dx + dy < 5 ? RGB(0xfff4da) : color;
                });
                Actors[i] = Place(i == 0 ? "Wait / visible pawn" : "Predict / visible pawn", token, i, Vector2.zero, 5);
            }
            anchor = Place("Confirmed anchor", ring, 1, Vector2.zero, 3);
            var cross = Paint(Tile, Tile, (x, y) => {
                int a = Mathf.Abs(x - 20), b = Mathf.Abs(y - 20);
                return a < 12 && Mathf.Abs(a - b) <= 2 ? Coral : default;
            });
            missed = Place("Last rejected pose", cross, 1, Vector2.zero, 4);
            vector = Place("Measured correction", Paint(1, 1, (x, y) => Coral), 1, Vector2.zero, 2);
            ResetMark();
        }

        Sprite Paint(int w, int h, Func<int, int, Color32> pixel)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var colors = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) colors[y * w + x] = pixel(x, y);
            tex.SetPixels32(colors); tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.one * .5f, Tile, 0, SpriteMeshType.FullRect);
            sprites.Add(sprite);
            return sprite;
        }

        SpriteRenderer Place(string name, Sprite sprite, int lane, Vector2 p, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.position = p + Vector2.right * (lane * Spacing);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite; r.sortingOrder = order;
            return r;
        }

        static Vector2 Position(int lane, Vector2Int p) => (Vector2)p / Passage.Units + Vector2.right * (lane * Spacing);
        internal Vector2 Pose(int lane) => (Vector2)Actors[lane].transform.position - Vector2.right * (lane * Spacing);
        internal void SetLocal(Vector2Int p) => Actors[1].transform.position = Position(1, p);
        internal void Draw(MoveFrames f)
        {
            Actors[0].transform.position = Position(0, f.Wait.Display); SetLocal(f.Local.Display);
            doors[0].sprite = f.Wait.Closed ? shut : open; doors[1].sprite = f.Local.Closed ? shut : open;
            anchor.transform.position = Position(1, f.Local.Logic);
        }
        internal void Mark(Vector2 from, Vector2 to)
        {
            from += Vector2.right * Spacing; to += Vector2.right * Spacing;
            missed.enabled = vector.enabled = true;
            missed.transform.position = from; vector.transform.position = (from + to) * .5f;
            Vector2 d = to - from;
            vector.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            vector.transform.localScale = new Vector3(d.magnitude * Tile, 2, 1);
        }
        internal void ResetMark() => missed.enabled = vector.enabled = false;
        public void Dispose()
        {
            Object.Destroy(root);
            foreach (var sprite in sprites) { Object.Destroy(sprite.texture); Object.Destroy(sprite); }
        }
    }
}
