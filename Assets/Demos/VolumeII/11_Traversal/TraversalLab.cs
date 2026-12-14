using UnityEngine;

namespace TXYDome.VolumeII
{
    public sealed class TraversalLab : CourseLab
    {
        public enum Move { Rejected, Vault, Mantle }
        public enum Block { None, NoFace, NoTop, TooHigh, TooWide, UnsafeLanding, NoClearance }
        const float Height=1.62f, Radius=.30f, Skin=.035f;
        [SerializeField] float reach=2.15f, vaultHeight=1.05f, mantleHeight=2.05f;
        static readonly string[] Stations={"Hurdle","Platform","Canopy","Gap"};
        static readonly string[] Reasons={"ready","no face in reach","no walkable top","too high","too wide to vault","no safe landing footprint","body / head clearance"};
        public Move Decision { get; private set; }
        public Block Reason { get; private set; }
        public bool Moving { get; private set; }
        public bool Completed { get; private set; }
        public Vector3 Feet => actor.position;
        public Vector3 Destination => path[3];
        public int Station { get; private set; }
        readonly Vector3[] path=new Vector3[4];
        Transform actor, landing;
        LineRenderer route, faceLine;
        float progress, measuredHeight;
        int segment;
        bool attempted;

        protected override string Heading => "VOLUME II   /   11      |      Read the ledge before moving";

        protected override void Awake()
        {
            base.Awake();
            actor=Shape("Boot origin",PrimitiveType.Sphere,Vector3.one,Gold);
            actor.GetComponent<Renderer>().enabled=false;
            Part("Trunk",PrimitiveType.Cylinder,Vector3.up*(Height/2),new Vector3(2*Radius,(Height-2*Radius)/2,2*Radius),Mint);
            Part("Boot",PrimitiveType.Sphere,Vector3.up*Radius,Vector3.one*2*Radius,Mint);
            Part("Helmet",PrimitiveType.Sphere,Vector3.up*(Height-Radius),Vector3.one*2*Radius,Gold);
            Part("Visor",PrimitiveType.Cube,new Vector3(0,Height-Radius,.26f),new Vector3(.35f,.13f,.12f),Blue);
            landing=Shape("Projected landing",PrimitiveType.Cylinder,new Vector3(.62f,.016f,.62f),Gold);
            route=Stroke("Clearance-tested foot path",Mint,.036f,4);
            faceLine=Stroke("Forward contact probe",Coral,.04f);
        }

        void Part(string label, PrimitiveType type, Vector3 local, Vector3 scale, Color color)
        {
            var part=Shape(label,type,scale,color);
            part.SetParent(actor,false); part.localPosition=local;
        }
        void Start() => Select(0);

        public void Select(int station)
        {
            Station=station; Moving=Completed=attempted=false;
            Transform start=course.laneStarts[station];
            actor.SetPositionAndRotation(start.position,start.rotation);
            Plan();
        }

        public void Attempt()
        {
            if (Moving) return;
            if (Completed) Select(Station);
            Plan(); attempted=true;
            if (Decision==Move.Rejected) return;
            Moving=true; segment=0; progress=0;
        }

        // 脚底是建模基准；留皮肤厚度避免把正在支撑角色的地板当作穿透。
        static Vector3 Low(Vector3 foot) => foot+Vector3.up*(Radius+Skin);
        static Vector3 High(Vector3 foot) => foot+Vector3.up*(Height-Radius+Skin);
        public static bool BodyOverlaps(Vector3 foot) =>
            Physics.CheckCapsule(Low(foot),High(foot),Radius,TraversalCourse.Solid,TraversalCourse.Triggers);

        static bool Clear(Vector3 a, Vector3 b)
        {
            Vector3 step=b-a;
            return !BodyOverlaps(a) && !BodyOverlaps(b) &&
                (step.sqrMagnitude<.000001f || !Physics.CapsuleCast(Low(a),High(a),Radius,step.normalized,step.magnitude,TraversalCourse.Solid,TraversalCourse.Triggers));
        }

        // 不能只在目标中心打一条射线：脚中心可能有地板，脚跟却悬在边缘外。
        static bool Landing(Vector3 probe, Vector3 forward, float depth, out Vector3 foot)
        {
            foot=probe;
            var right=Vector3.Cross(Vector3.up,forward);
            float centre=0;
            for(int i=0;i<5;i++)
            {
                var axis=i==0 ? Vector3.zero : i==1 ? forward : i==2 ? -forward : i==3 ? right : -right;
                if (!Physics.Raycast(probe+axis*Radius,Vector3.down,out var hit,depth,TraversalCourse.Solid,TraversalCourse.Triggers)
                    || hit.normal.y<.85f) return false;
                if(i==0) { centre=hit.point.y; foot=hit.point; }
                else if(Mathf.Abs(hit.point.y-centre)>.12f) return false;
            }
            return true;
        }

        void Plan()
        {
            Physics.SyncTransforms();
            Decision=Move.Rejected; Reason=Block.NoFace; measuredHeight=0;
            route.enabled=false; landing.gameObject.SetActive(false);
            var f=actor.forward; var p=Feet;
            var eye=p+Vector3.up*.36f;
            Segment(faceLine,eye,eye+f*reach);
            if (!Physics.Raycast(eye,f,out var face,reach,TraversalCourse.Solid,TraversalCourse.Triggers)) return;
            Segment(faceLine,eye,face.point);

            // 先问「挡住我的是哪一面」，再只对该 collider 向下找顶。这样顶棚不会冒充障碍顶面。
            var above=face.point+f*.08f; above.y=p.y+mantleHeight+1.5f;
            Reason=Block.NoTop;
            if (!face.collider.Raycast(new Ray(above,Vector3.down),out var top,mantleHeight+1.6f) || top.normal.y<.85f) return;
            measuredHeight=top.point.y-p.y;
            if(measuredHeight>mantleHeight) { Reason=Block.TooHigh; return; }
            bool vault=measuredHeight<=vaultHeight;
            var probe=top.point+f*(Radius+.13f);
            if(vault)
            {
                // 沿进深找背缘；本实验只允许翻过窄台。落点不能由车道编号决定。
                float d=.12f;
                for(;d<=1.55f;d+=.08f)
                    if(!face.collider.Raycast(new Ray(top.point+Vector3.up*.15f+f*d,Vector3.down),out _,.35f)) break;
                if(d>1.55f) { Reason=Block.TooWide; return; }
                probe+=f*d;
            }
            probe.y=top.point.y+.14f;
            Reason=Block.UnsafeLanding;
            if (!Landing(probe,f,vault ? measuredHeight+.52f : .28f,out path[3])) return;
            landing.position=path[3]+Vector3.up*.02f; landing.gameObject.SetActive(true);

            // 抬升 → 跨过前缘 → 落稳。检测用的三段和真正执行的三段共享同一组点。
            path[0]=p; path[1]=p; path[1].y=top.point.y+.16f;
            path[2]=path[3]; path[2].y=path[1].y;
            Reason=Block.NoClearance;
            for(int i=0;i<3;i++) if(!Clear(path[i],path[i+1])) return;
            Reason=Block.None; Decision=vault ? Move.Vault : Move.Mantle;
            route.SetPositions(path); route.enabled=true;
        }

        void Update()
        {
            for(int i=0;i<Stations.Length;i++) if(Input.GetKeyDown(KeyCode.Alpha1+i)) Select(i);
            if(Input.GetKeyDown(KeyCode.Space)) Attempt();
            if(Input.GetKeyDown(KeyCode.R)) Select(Station);
            if(!Moving && !Completed) Plan();
            if(Moving)
            {
                progress+=Time.deltaTime*(Decision==Move.Vault ? 2.8f : 1.65f)/Mathf.Max(.18f,Vector3.Distance(path[segment],path[segment+1]));
                actor.position=Vector3.Lerp(path[segment],path[segment+1],Mathf.SmoothStep(0,1,progress));
                if(progress>=1)
                {
                    segment++; progress=0;
                    if(segment==3) { Moving=false; Completed=true; }
                }
            }
            Transform station=course.laneStarts[Station];
            Frame(station.position+station.forward*1.95f+Vector3.up*1.1f,station.right*5+Vector3.up*2.9f-station.forward*2.7f,2.65f);
        }

        protected override void Panel()
        {
            string status=Moving ? "moving" : Completed ? "landed" : Decision==Move.Rejected && attempted ? "attempt refused" : "preview";
            Label(34,$"{Stations[Station]}    |    {status}    |    {Decision}: {Reasons[(int)Reason]}    |    Measured rise {measuredHeight:F2} m");
            Label(62,"Red: face probe     Gold disc: supported landing     Green line: full capsule can pass all three segments");
            for(int i=0;i<4;i++) if(Button(14+132*i,126,$"{i+1}   {Stations[i]}")) Select(i);
            if(Button(542,211,"Space   Attempt")) Attempt();
            if(Button(759,127,"R   Reset")) Select(Station);
        }
    }
}
