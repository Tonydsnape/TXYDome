using System;
using System.Collections.Generic;
using UnityEngine;

namespace TXYDome.AthleteKit
{
    internal enum Shape { HeadNarrow, HeadWide, Crop, Curls, Shirt, Sleeve, Limb, Shorts, Sock, Boot, Oval, Band }

    internal static class KitGeometry
    {
        // 每行是 (高度、横半径、纵深半径)。截面变化表达下颌、球衣下摆、鞋头；
        // 缝合首尾一圈，不复制接缝。上下盖各用一个顶点，不生成退化的极点四边形。
        static Vector3[] Profile(Shape shape)
        {
            Vector3 R(float y, float x, float z) => new Vector3(y,x,z);
            switch (shape)
            {
                case Shape.HeadNarrow: return new[] {R(-.5f,.19f,.32f),R(-.29f,.38f,.46f),R(.06f,.49f,.5f),R(.33f,.46f,.46f),R(.5f,.25f,.31f)};
                case Shape.HeadWide: return new[] {R(-.5f,.32f,.36f),R(-.28f,.48f,.47f),R(.12f,.52f,.5f),R(.36f,.46f,.45f),R(.5f,.28f,.30f)};
                case Shape.Crop: return new[] {R(-.5f,.48f,.47f),R(.02f,.51f,.51f),R(.5f,.32f,.36f)};
                case Shape.Curls: return new[] {R(-.5f,.42f,.47f),R(-.2f,.55f,.52f),R(.22f,.53f,.52f),R(.5f,.33f,.38f)};
                case Shape.Shirt: return new[] {R(-.5f,.40f,.43f),R(-.12f,.36f,.39f),R(.25f,.48f,.50f),R(.39f,.50f,.47f),R(.50f,.23f,.34f)};
                case Shape.Sleeve: return new[] {R(-.5f,.46f,.45f),R(.10f,.5f,.5f),R(.5f,.35f,.38f)};
                case Shape.Limb: return new[] {R(-.5f,.32f,.33f),R(-.18f,.39f,.39f),R(.18f,.50f,.48f),R(.5f,.39f,.40f)};
                case Shape.Shorts: return new[] {R(-.5f,.48f,.5f),R(.12f,.47f,.48f),R(.5f,.38f,.38f)};
                case Shape.Sock: return new[] {R(-.5f,.31f,.38f),R(-.1f,.40f,.43f),R(.25f,.5f,.50f),R(.5f,.46f,.45f)};
                case Shape.Boot: return new[] {R(-.5f,.48f,.49f),R(-.25f,.50f,.50f),R(.15f,.47f,.45f),R(.5f,.32f,.27f)};
                case Shape.Oval: return new[] {R(-.5f,.12f,.12f),R(-.30f,.40f,.4f),R(0,.5f,.5f),R(.30f,.4f,.4f),R(.5f,.12f,.12f)};
                case Shape.Band: return new[] {R(-.5f,.5f,.5f),R(.5f,.5f,.5f)};
                default: throw new ArgumentOutOfRangeException(nameof(shape));
            }
        }

        internal static Mesh Build(Shape shape)
        {
            const int sides = 16;
            var profile = Profile(shape);
            int bottom = profile.Length*sides, top = bottom+1;
            var vertices = new Vector3[top+1];
            var indices = new List<int>(6*sides*profile.Length);
            void Tri(int a, int b, int c) { indices.Add(a); indices.Add(b); indices.Add(c); }
            for (int r = 0; r < profile.Length; r++)
            for (int j = 0; j < sides; j++)
            {
                int a = r*sides+j, b = r*sides+(j+1)%sides;
                float t = 2*Mathf.PI*j/sides;
                var p = profile[r];
                vertices[a] = new Vector3(p.y*Mathf.Cos(t),p.x,p.z*Mathf.Sin(t));
                if (r == 0) Tri(bottom,a,b);
                if (r+1 < profile.Length) { Tri(a,a+sides,b); Tri(b,a+sides,b+sides); }
                else Tri(top,b,a);
            }
            vertices[bottom] = Vector3.up*profile[0].x;
            vertices[top] = Vector3.up*profile[profile.Length-1].x;
            var mesh = new Mesh { name = shape.ToString(), vertices = vertices };
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
