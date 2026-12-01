using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TXYDome.AthleteKit
{
    public sealed class AthleteRoster : IDisposable
    {
        public const int Count = 6;
        public readonly GameObject Root;
        readonly List<Object> owned = new List<Object>();
        static readonly Color32[] Palette = {
            new Color32(243,192,145,255), new Color32(175,111,75,255), new Color32(108,69,55,255),
            new Color32(47,30,30,255), new Color32(122,73,43,255), new Color32(19,177,175,255),
            new Color32(237,102,71,255), new Color32(35,58,79,255), new Color32(248,226,164,255)
        };
        public static float Lane(int i) => (i-(Count-1)*.5f)*1.02f;

        public AthleteRoster(Scene scene, Shader shader, bool shared)
        {
            Root = new GameObject(shared ? "B - shared kit" : "A - private kits");
            SceneManager.MoveGameObjectToScene(Root,scene);
            var meshes = new Dictionary<Shape,Mesh>();
            var materials = new Dictionary<int,Material>();
            for (int i = 0; i < Count; i++)
            {
                // A 里同一人的左右袜也可复用；B 唯一的算法变化，是让字典跨越球员边界。
                // 个体信息（部件选择、体型、肤色、队服）不进入几何数据，也不会被字典覆盖。
                if (!shared) { meshes.Clear(); materials.Clear(); }
                var player = new GameObject("Athlete " + (i+1)).transform;
                player.SetParent(Root.transform,false);
                player.localPosition = Vector3.right*Lane(i);
                player.localScale = new Vector3(.94f+.055f*(i%3), .94f+.029f*((i*5)%6),1);
                int skin = i%3, hair = 3+i%2, jersey = 5+i/3, trim = 8;
                void Part(string name, Shape shape, int color, float x, float y, float z, float w, float h, float d, float lean = 0)
                {
                    if (!meshes.TryGetValue(shape,out var mesh))
                    { mesh = KitGeometry.Build(shape); meshes.Add(shape,mesh); owned.Add(mesh); }
                    if (!materials.TryGetValue(color,out var mat))
                    { mat = new Material(shader) { name = "Swatch "+color, color = Palette[color] }; materials.Add(color,mat); owned.Add(mat); }
                    var part = new GameObject(name);
                    part.transform.SetParent(player,false);
                    part.transform.localPosition = new Vector3(x,y,z);
                    part.transform.localRotation = Quaternion.Euler(0,0,lean);
                    part.transform.localScale = new Vector3(w,h,d);
                    // mesh/material 的实例访问器会悄悄克隆资源，破坏对照；这里始终用 shared 引用。
                    part.AddComponent<MeshFilter>().sharedMesh = mesh;
                    part.AddComponent<MeshRenderer>().sharedMaterial = mat;
                }

                Part("Jersey",Shape.Shirt,jersey,0,1.30f,0,.72f,.62f,.42f);
                Part("Hem",Shape.Band,trim,0,1.03f,0,.587f,.045f,.373f);
                Part("Badge",Shape.Oval,trim,-.15f,1.45f,-.185f,.073f,.09f,.05f);
                Part("Neck",Shape.Limb,skin,0,1.63f,0,.20f,.22f,.20f);
                Part("Face",i%2==0?Shape.HeadNarrow:Shape.HeadWide,skin,0,1.84f,-.013f,.41f,.47f,.38f);
                Part("Hair",i%2==0?Shape.Crop:Shape.Curls,hair,0,2.035f,-.004f,.40f,i%2==0?.14f:.20f,.39f);
                Part("Nose",Shape.Oval,skin,0,1.82f,-.195f,.076f,.10f,.08f);
                foreach (int side in new[] {-1,1})
                {
                    Part("Eye "+side,Shape.Oval,3,side*.084f,1.89f,-.183f,.041f,.029f,.022f);
                    Part("Ear "+side,Shape.Oval,skin,side*.192f,1.84f,0,.06f,.10f,.08f);
                    Part("Sleeve "+side,Shape.Sleeve,jersey,side*.312f,1.42f,0,.24f,.27f,.27f,side*18);
                    Part("Forearm "+side,Shape.Limb,skin,side*.389f,1.16f,-.015f,.17f,.36f,.18f,side*10);
                    Part("Hand "+side,Shape.Oval,skin,side*.42f,.945f,-.02f,.13f,.19f,.14f);
                    Part("Shorts "+side,Shape.Shorts,7,side*.153f,.90f,0,.33f,.29f,.37f);
                    Part("Knee "+side,Shape.Limb,skin,side*.159f,.66f,-.006f,.21f,.29f,.23f);
                    Part("Sock "+side,Shape.Sock,jersey,side*.162f,.36f,0,.207f,.37f,.22f);
                    Part("Cuff "+side,Shape.Band,trim,side*.162f,.508f,0,.207f,.043f,.222f);
                    Part("Boot "+side,Shape.Boot,7,side*.164f,.12f,-.046f,.23f,.20f,.40f);
                }
            }
        }

        public struct Stats { public int Meshes, Materials, Parts, Triangles; public long Bytes; }
        public Stats Measure()
        {
            var unique = new HashSet<Mesh>();
            var swatches = new HashSet<Material>();
            var s = new Stats();
            foreach (var f in Root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = f.sharedMesh;
                swatches.Add(f.GetComponent<MeshRenderer>().sharedMaterial);
                s.Parts++;
                s.Triangles += (int)mesh.GetIndexCount(0)/3;
                if (!unique.Add(mesh)) continue;
                // 按唯一对象累加真实缓冲布局。只是有效载荷，不含 Mesh 对象头、驱动副本等。
                for (int i = 0; i < mesh.vertexBufferCount; i++)
                    s.Bytes += mesh.vertexCount*mesh.GetVertexBufferStride(i);
                s.Bytes += (long)mesh.GetIndexCount(0)*(mesh.indexFormat == IndexFormat.UInt16 ? 2 : 4);
            }
            s.Meshes = unique.Count; s.Materials = swatches.Count;
            return s;
        }

        public void Dispose()
        {
            Release(Root);
            foreach (var obj in owned) Release(obj);
        }
        static void Release(Object obj)
        {
            if (Application.isPlaying) Object.Destroy(obj); else Object.DestroyImmediate(obj);
        }
    }
}
