using UnityEngine;

namespace TXYDome.VolumeII
{
    internal sealed class RiverLandscape
    {
        // 横向从左岸到右岸。相邻条带直接复制同一断面边点，河床位置不铺原山地。
        internal sealed class Strip
        {
            public readonly Mesh mesh;
            public readonly Vector3[] vertices;
            public readonly Vector2[] uv;
            public readonly Color[] colors;
            public readonly int cols;
            public Strip(Transform root, string name, Material mat, int cols)
            {
                this.cols = cols;
                int n = RiverChannel.Count*cols;
                vertices = new Vector3[n]; uv = new Vector2[n]; colors = new Color[n];
                int[] tris = new int[(RiverChannel.Count-1)*(cols-1)*6];
                for (int r = 0, k = 0; r < RiverChannel.Count-1; r++)
                for (int c = 0; c < cols-1; c++)
                {
                    int a = r*cols+c, b = a+cols;
                    tris[k++] = a; tris[k++] = b; tris[k++] = b+1;
                    tris[k++] = a; tris[k++] = b+1; tris[k++] = a+1;
                }
                var go = new GameObject(name); go.transform.SetParent(root,false);
                mesh = new Mesh { name = name }; mesh.MarkDynamic();
                mesh.vertices = vertices; mesh.triangles = tris;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            public void Upload()
            {
                mesh.vertices = vertices; mesh.uv = uv; mesh.colors = colors;
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
            }
        }

        internal readonly Strip water, northBank, southBank, northLand, southLand;
        readonly Transform root;
        const int SamplesX = 161, SamplesZ = 93;
        readonly float[,] mountain = new float[SamplesX,SamplesZ];
        static readonly Color Sand = new Color32(221,199,139,255), Clay = new Color32(173,150,102,255),
            Meadow = new Color32(104,151,106,255), Ridge = new Color32(63,101,90,255);
        public RiverLandscape(Material land, Material flow)
        {
            // 直接读取第 14 章 Fine 地块的原始顶点（第 13 章也用它），无需改动原高度函数。
            for (int z = 0; z < 6; z++)
            for (int x = 0; x < 10; x++)
            {
                var tile = PatrolTerrain.MakeMesh(x,z,PatrolTerrain.Detail.Fine);
                var heights = tile.vertices;
                for (int j = 0; j <= 16 && z*16+j < SamplesZ; j++)
                for (int i = 0; i <= 16; i++) mountain[x*16+i,z*16+j] = heights[j*17+i].y;
                Object.Destroy(tile);
            }
            root = new GameObject("II21 | valley cross sections").transform;
            water = new Strip(root,"Water",flow,2);
            northBank = new Strip(root,"Left bank",land,3); southBank = new Strip(root,"Right bank",land,3);
            northLand = new Strip(root,"North hills",land,24); southLand = new Strip(root,"South hills",land,24);
        }

        float Altitude(Vector2 p)
        {
            float x = Mathf.Clamp(p.x*2,0,SamplesX-1), z = Mathf.Clamp(p.y*2,0,SamplesZ-1);
            int i = Mathf.Min((int)x,SamplesX-2), j = Mathf.Min((int)z,SamplesZ-2);
            return Mathf.Lerp(Mathf.Lerp(mountain[i,j],mountain[i+1,j],x-i),
                Mathf.Lerp(mountain[i,j+1],mountain[i+1,j+1],x-i),z-j);
        }

        public void Rebuild(RiverChannel.Section[] rows)
        {
            for (int i = 0; i < rows.Length; i++)
            {
                var r = rows[i]; float half = r.width*.5f, v = r.distance/RiverChannel.Repeat;
                for (int s = 0; s < 2; s++)
                {
                    int side = 1-2*s;
                    var lip = r.At(side*half);
                    var wet = RiverChannel.World(lip,RiverChannel.WaterY(lip.x));
                    water.vertices[i*2+s] = wet;
                    water.uv[i*2+s] = new Vector2(s,v); water.colors[i*2+s] = Color.white;
                    var bank = s == 0 ? northBank : southBank;
                    var land = s == 0 ? northLand : southLand;
                    var rim = r.Rim(side);
                    float crest = RiverChannel.WaterY(rim.x)+.8f;
                    for (int c = 0; c < bank.cols; c++)
                    {
                        float t = (side > 0 ? 2-c : c)*.5f;
                        int k = i*bank.cols+c; var p = Vector2.Lerp(lip,rim,t);
                        bank.vertices[k] = RiverChannel.World(p,Mathf.Lerp(wet.y,crest,t));
                        bank.colors[k] = t == 0 ? Sand : t < 1 ? Clay : Meadow;
                    }
                    // 山坡按外岸的 x 回填到固定地图边界。近岸缓接，远岸恢复原山形。
                    for (int c = 0; c < land.cols; c++)
                    {
                        float t = (side > 0 ? land.cols-1-c : c)/(float)(land.cols-1);
                        var p = new Vector2(rim.x,Mathf.Lerp(rim.y,side > 0 ? RiverChannel.Depth : 0,t));
                        float h = Mathf.Lerp(crest,2.8f + Altitude(p),Mathf.SmoothStep(0,1,Mathf.Abs(p.y-rim.y)/7f));
                        int k = i*land.cols+c;
                        land.vertices[k] = RiverChannel.World(p,h);
                        land.colors[k] = Color.Lerp(Meadow,Ridge,Mathf.InverseLerp(crest,8,h));
                    }
                }
            }
            water.Upload(); northBank.Upload(); southBank.Upload(); northLand.Upload(); southLand.Upload();
        }

        public void Dispose()
        {
            foreach (var s in new[] { water,northBank,southBank,northLand,southLand }) Object.Destroy(s.mesh);
            if (root) Object.Destroy(root.gameObject);
        }
    }
}
