using System.Collections.Generic;
using UnityEngine;

namespace TXYDome.VolumeII.Racing
{
    // 静态路面和车身只造一次网格。车身按仿真姿态绘制，两辆影车不参与碰撞。
    internal sealed class CircuitDrawing
    {
        public static readonly Color32 Manual=new Color32(255,187,94,255), Learned=new Color32(69,224,195,255);
        readonly List<Vector3> vertices=new List<Vector3>();
        readonly List<Color32> colors=new List<Color32>();
        readonly List<int> indices=new List<int>();
        static Color32 C(byte r, byte g, byte b) => new Color32(r,g,b,255);
        void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 tint)
        {
            int n=vertices.Count;
            vertices.Add(World(a)); vertices.Add(World(b)); vertices.Add(World(c)); vertices.Add(World(d));
            for (int i=0;i<4;i++) colors.Add(tint);
            indices.Add(n); indices.Add(n+1); indices.Add(n+2);
            indices.Add(n); indices.Add(n+2); indices.Add(n+3);
        }
        static Vector3 World(Vector2 p) => new Vector3(p.x,0,p.y);
        void Box(float x,float y,float w,float h,Color32 tint) =>
            Quad(new Vector2(x,y),new Vector2(x+w,y),new Vector2(x+w,y+h),new Vector2(x,y+h),tint);
        Mesh Bake(string name)
        {
            var m=new Mesh { name=name };
            m.SetVertices(vertices); m.SetColors(colors); m.SetTriangles(indices,0);
            vertices.Clear(); colors.Clear(); indices.Clear();
            return m;
        }
        public Mesh Road(Circuit course)
        {
            var field=C(23,43,51); var grid=C(32,55,62);
            Box(-67,-33,134,66,field);
            for (int x=-65;x<=65;x+=5) Box(x,-33,.095f,66,grid);
            for (int y=-30;y<=30;y+=5) Box(-67,y,134,.095f,grid);
            for (int i=0;i<course.Count;i++)
            {
                int j=course.Wrap(i+1);
                Vector2 a=course.center[i], b=course.center[j], na=course.left[i], nb=course.left[j];
                void Strip(float l,float r,Color32 tint) => Quad(a+na*l,b+nb*l,b+nb*r,a+na*r,tint);
                float w=Circuit.HalfWidth;
                Strip(-w-1.1f,w+1.1f,C(17,34,41));
                Strip(-w,w,C(63,80,89));
                var curb=course.curvature[i]>.032f && (i%2==0) ? C(226,118,92) : C(172,192,190);
                Strip(-w,-w+.33f,curb); Strip(w-.33f,w,curb);
                if (i%3==1) Strip(-.08f,.08f,C(115,134,141));
            }
            var start=course.center[0]; var dir=course.tangent[0]; var left=course.left[0];
            for (int row=0; row<2; row++)
                for (int i=0;i<8;i++)
                {
                    Vector2 a=start+left*(i-4)*.8f+dir*(row-1)*.8f;
                    Quad(a,a+left*.8f,a+left*.8f+dir*.8f,a+dir*.8f,(i+row)%2==0?C(235,240,228):C(17,33,40));
                }
            return Bake("Circuit / lanes, kerbs & timing line");
        }
        public Mesh Car(Color32 tint,bool manual)
        {
            Color32 rubber=C(11,24,32), glass=C(33,62,77);
            Box(-2.25f,-1.03f,4.7f,2.1f,rubber);
            Box(-1.9f,-1.19f,1.05f,2.38f,rubber); Box(.93f,-1.19f,1.05f,2.38f,rubber);
            Quad(new Vector2(-2.16f,-.89f),new Vector2(1.62f,-.89f),new Vector2(2.42f,-.56f),new Vector2(2.42f,.56f),tint);
            Quad(new Vector2(-2.16f,-.89f),new Vector2(2.42f,.56f),new Vector2(1.62f,.89f),new Vector2(-2.16f,.89f),tint);
            Box(-.84f,-.64f,1.65f,1.28f,glass);
            Box(-.65f,-.54f,.82f,1.08f,tint); Box(-2.28f,-1.09f,.30f,2.18f,tint);
            Box(1.35f,-.66f,.62f,.2f,C(247,249,230)); Box(1.35f,.46f,.62f,.2f,C(247,249,230));
            if (manual) Box(-2.78f,-1.38f,.24f,2.76f,tint);
            return Bake("Ghost / "+(manual?"manual":"learned"));
        }
        public Mesh Brake()
        {
            var red=C(255,77,68);
            Box(-2.47f,-.88f,.47f,.54f,red); Box(-2.47f,.34f,.47f,.54f,red);
            return Bake("Brake lamps");
        }
        public static Matrix4x4 Pose(Lap lap) => Matrix4x4.TRS(World(lap.Position),
            Quaternion.AngleAxis(-Mathf.Atan2(lap.Forward.y,lap.Forward.x)*Mathf.Rad2Deg,Vector3.up),Vector3.one);
    }
}
