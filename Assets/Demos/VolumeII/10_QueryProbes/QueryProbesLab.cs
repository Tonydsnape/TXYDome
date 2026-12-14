using UnityEngine;

namespace TXYDome.VolumeII
{
    public sealed class QueryProbesLab : CourseLab
    {
        const float Height = 1.42f, Skin = .08f;
        [SerializeField, Range(.18f,.6f)] float radius = .38f;
        static readonly string[] Names = { "Edge", "Centre", "Free", "Start inside", "Goal inside" };
        public int Preset { get; private set; }
        public bool RayHit { get; private set; }
        public bool SweepHit { get; private set; }
        public bool StartOccupied { get; private set; }
        public bool GoalOccupied { get; private set; }
        public float SweepDistance { get; private set; }
        LineRenderer axis, left, right, normal;
        CapsuleWire startWire, goalWire, hitWire;

        // 两个水平圆环 + 两条正交的胶囊经线。形状用与 PhysX 完全相同的端球心和半径绘制。
        sealed class CapsuleWire
        {
            readonly LineRenderer[] lines = new LineRenderer[4];
            const int Sides = 32;
            public CapsuleWire(QueryProbesLab lab, string label, Color tint)
            {
                for (int i=0;i<4;i++)
                {
                    lines[i]=lab.Stroke(label, tint, .022f, i<2 ? Sides : Sides+2);
                    lines[i].loop=true;
                }
            }
            public void Draw(Vector3 lo, Vector3 hi, float r, bool visible = true)
            {
                for (int i=0;i<4;i++)
                {
                    var line=lines[i]; line.enabled=visible;
                    if (!visible) continue;
                    for (int k=0;k<line.positionCount;k++)
                    {
                        if (i<2)
                        {
                            float a=k*2*Mathf.PI/Sides;
                            line.SetPosition(k, (i==0 ? lo : hi)+r*new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)));
                        }
                        else
                        {
                            bool top=k<=Sides/2;
                            float a=(top ? k : k-1)*2*Mathf.PI/Sides;
                            line.SetPosition(k,(top ? hi : lo)+r*((i==2 ? Vector3.right : Vector3.forward)*Mathf.Cos(a)+Vector3.up*Mathf.Sin(a)));
                        }
                    }
                }
            }
        }

        protected override string Heading => "VOLUME II   /   10      |      One path, three physics queries";
        protected override void Awake()
        {
            base.Awake();
            axis=Stroke("Centre ray",Mint,.038f);
            left=Stroke("Swept radius L",Blue,.018f); right=Stroke("Swept radius R",Blue,.018f);
            normal=Stroke("Contact normal",Coral,.065f);
            startWire=new CapsuleWire(this,"Start",Blue); goalWire=new CapsuleWire(this,"Goal",Gold);
            hitWire=new CapsuleWire(this,"At first contact",Coral);
        }

        void Start() => Select(0);
        public void Select(int preset) { Preset=preset; Sample(); }
        public void ToggleObstacle()
        {
            course.removableObstacle.SetActive(!course.removableObstacle.activeSelf);
            Sample();
        }
        void Update()
        {
            for (int i=0;i<Names.Length;i++) if (Input.GetKeyDown(KeyCode.Alpha1+i)) Preset=i;
            if (Input.GetKeyDown(KeyCode.O)) ToggleObstacle();
            Sample();
        }

        void Sample()
        {
            Physics.SyncTransforms();
            Transform station=course.laneStarts[0];
            Vector3 foot=station.position+Vector3.up*Skin;
            Vector3 f=station.forward, r=station.right;
            float length=4.2f;
            if (Preset==0) foot+=r*1.45f;
            if (Preset==2) foot+=r*1.95f;
            if (Preset==3) { foot+=f*2.0f; length=2.2f; }
            if (Preset==4) length=2.0f;
            Vector3 lo=foot+Vector3.up*radius, hi=foot+Vector3.up*(Height-radius);
            Vector3 mid=(lo+hi)*.5f, delta=f*length;

            // 初始交叠不是 sweep 的零距离命中。先单独检查占用，再决定扫掠是否有意义。
            StartOccupied=Physics.CheckCapsule(lo,hi,radius,TraversalCourse.Solid,TraversalCourse.Triggers);
            GoalOccupied=Physics.CheckCapsule(lo+delta,hi+delta,radius,TraversalCourse.Solid,TraversalCourse.Triggers);
            RayHit=Physics.Raycast(mid,f,out var ray,length,TraversalCourse.Solid,TraversalCourse.Triggers);
            RaycastHit sweep=default;
            SweepHit=!StartOccupied && Physics.CapsuleCast(lo,hi,radius,f,out sweep,length,TraversalCourse.Solid,TraversalCourse.Triggers);
            SweepDistance=SweepHit ? sweep.distance : 0;

            Segment(axis,mid,RayHit ? ray.point : mid+delta);
            Segment(left,mid-r*radius,mid-r*radius+delta); Segment(right,mid+r*radius,mid+r*radius+delta);
            startWire.Draw(lo,hi,radius); goalWire.Draw(lo+delta,hi+delta,radius);
            hitWire.Draw(lo+f*SweepDistance,hi+f*SweepDistance,radius,SweepHit);
            normal.enabled=SweepHit;
            if (SweepHit) Segment(normal,sweep.point,sweep.point+sweep.normal*.55f);
            Frame(station.position+f*2.1f+r*.8f+Vector3.up*.62f,new Vector3(5,5,-4),2.75f);
        }

        protected override void Panel()
        {
            Label(34,$"{Names[Preset]}    |    Centre ray: {(RayHit ? "HIT" : "clear")}    |    Capsule: {(StartOccupied ? "not cast (start occupied)" : SweepHit ? $"HIT at {SweepDistance:F2} m" : "clear")}    |    Radius {radius:F2} m");
            Label(62,$"Blue start: {(StartOccupied ? "OCCUPIED" : "free")}     Gold goal: {(GoalOccupied ? "OCCUPIED" : "free")}     |     Green: centre ray     Red: first sweep contact + normal");
            for(int i=0;i<Names.Length;i++) if(Button(14+132*i,126,$"{i+1}   {Names[i]}")) Select(i);
            if(Button(674,212,course.removableObstacle.activeSelf ? "O   Remove obstacle" : "O   Restore obstacle")) ToggleObstacle();
        }
    }
}
