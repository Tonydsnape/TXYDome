using UnityEngine;

namespace TXYDome.VolumeII
{
    public sealed class TripodGaitLab : CourseLab
    {
        const int Count=6;
        [SerializeField, Min(.1f)] float stepDistance=.64f, halfPeriod=.48f, lift=.32f, rideHeight=.93f;
        sealed class Leg
        {
            public Vector3 socket, rest, from, to, anchor;
            public bool swinging;
            public Transform toe, knee, witness;
            public LineRenderer limb;
        }
        readonly Leg[] legs=new Leg[Count];
        Transform shell, cockpit;
        Vector3 start, forward, right, carriage;
        float length, travel, stepStart, stepLength, clock;
        int group;
        public bool Locked { get; private set; }=true;
        public bool Paused { get; private set; }
        public bool Finished { get; private set; }
        public string Fault { get; private set; }
        public float MaxSlip { get; private set; }
        public float MaxSupportGap { get; private set; }
        public float MaxSwingLift { get; private set; }
        public Vector3 Body => shell.position;
        public Vector3 BodyUp => shell.up;
        public bool InSwing(int leg) => legs[leg].swinging;
        public Vector3 Sole(int leg) => legs[leg].toe.position;
        protected override string Heading => "VOLUME II   /   09      |      Six feet, two alternating support triangles";

        protected override void Awake()
        {
            base.Awake();
            shell=Shape("Chassis",PrimitiveType.Cube,new Vector3(1.02f,.37f,1.56f),Blue);
            cockpit=Shape("Pilot blister",PrimitiveType.Sphere,new Vector3(.66f,.43f,.85f),Gold);
            for(int i=0;i<Count;i++)
            {
                int side=i<3 ? -1 : 1;
                float z=(i%3-1)*.70f;
                // 0,2,4 与 1,3,5 各是一个三角形，不是顺次轮流抬六条腿。
                legs[i]=new Leg {
                    socket=new Vector3(side*.43f,0,z*.85f), rest=new Vector3(side*1.08f,0,z),
                    toe=Shape("Sole "+i,PrimitiveType.Sphere,new Vector3(.24f,.09f,.31f),Mint),
                    knee=Shape("Knee "+i,PrimitiveType.Sphere,Vector3.one*.20f,Blue),
                    witness=Shape("Stance witness "+i,PrimitiveType.Cylinder,new Vector3(.33f,.012f,.33f),Gold),
                    limb=Stroke("Hip / knee / sole "+i,Mint,.09f,3)
                };
            }
        }
        void Start() => Restart(true);

        public void Restart(bool lockFeet)
        {
            Locked=lockFeet; Paused=Finished=false; Fault=null;
            MaxSlip=MaxSupportGap=MaxSwingLift=0;
            start=course.walkStart.position;
            var delta=Vector3.ProjectOnPlane(course.walkEnd.position-start,Vector3.up);
            length=delta.magnitude; forward=delta.normalized; right=Vector3.Cross(Vector3.up,forward);
            group=0; travel=0; carriage=start;
            Physics.SyncTransforms();
            for(int i=0;i<Count;i++)
            {
                var leg=legs[i];
                if(!Contact(RestAt(leg,0),out Vector3 foot)) return;
                leg.toe.position=foot;
            }
            if(BeginStep()) Pose();
        }

        Vector3 RestAt(Leg leg,float d) => start+forward*(d+leg.rest.z)+right*leg.rest.x;

        bool Contact(Vector3 near,out Vector3 point)
        {
            if(TraversalCourse.Ground(near,out var hit)) { point=hit.point; return true; }
            point=default; Fault="No ground below a foot or chassis sample"; Paused=true; return false;
        }

        bool BeginStep()
        {
            clock=0; stepStart=travel; stepLength=Mathf.Min(stepDistance,length-travel);
            for(int i=0;i<Count;i++)
            {
                var leg=legs[i]; leg.swinging=(i&1)==group;
                leg.anchor=leg.from=leg.toe.position;
                leg.witness.position=leg.anchor; leg.witness.gameObject.SetActive(!leg.swinging);
                leg.limb.startColor=leg.limb.endColor=leg.swinging ? Gold : Mint;
                // 摆动落点比本次换相时的髋部略超前；随后髋部经过足端，而非拖着它走。
                if(leg.swinging && !Contact(RestAt(leg,Mathf.Min(length,travel+stepLength*1.5f)),out leg.to)) return false;
            }
            return true;
        }

        void FixedUpdate()
        {
            if(Paused || Finished || Fault!=null) return;
            // 让换相点成为真实的一帧：方便暂停，看到摆动组确实落地再开始承重。
            if(clock>=halfPeriod)
            {
                if(travel>=length-.0001f)
                {
                    Finished=true;
                    foreach(var leg in legs)
                    {
                        leg.swinging=false; leg.witness.position=leg.toe.position; leg.witness.gameObject.SetActive(true);
                        leg.limb.startColor=leg.limb.endColor=Mint;
                    }
                    return;
                }
                group=1-group;
                if(!BeginStep()) return;
            }
            clock=Mathf.Min(halfPeriod,clock+Time.fixedDeltaTime);
            float t=clock/halfPeriod;
            travel=stepStart+t*stepLength;
            carriage=start+forward*travel;
            foreach(var leg in legs)
            {
                Vector3 p;
                if(leg.swinging)
                {
                    var horizontal=Vector3.Lerp(leg.from,leg.to,Mathf.SmoothStep(0,1,t));
                    if(!Contact(horizontal,out p)) return;
                    p+=Vector3.up*(lift*Mathf.Sin(t*Mathf.PI));
                }
                else if(Locked) p=leg.anchor;
                else if(!Contact(leg.anchor+forward*(travel-stepStart),out p)) return;
                // 足端变换原点就是鞋底采样点；薄鞋垫只是接触标记，不参与任何地面检测。
                leg.toe.position=p;
                if(!TraversalCourse.Ground(p,out var ground)) { Fault="Ground lost below a placed foot"; Paused=true; return; }
                float gap=p.y-ground.point.y;
                if(leg.swinging) MaxSwingLift=Mathf.Max(MaxSwingLift,gap);
                else
                {
                    MaxSlip=Mathf.Max(MaxSlip,Vector3.Distance(p,leg.anchor));
                    MaxSupportGap=Mathf.Max(MaxSupportGap,Mathf.Abs(gap));
                }
            }
            Pose();
        }

        void Pose()
        {
            // 用前后左右四个实际地面点拟合机身朝向；跨坡折线时，机身不会在一条法线间骤然跳变。
            if(!Contact(carriage+forward*.56f,out var front) || !Contact(carriage-forward*.56f,out var back) ||
               !Contact(carriage+right*.44f,out var starboard) || !Contact(carriage-right*.44f,out var port)) return;
            var up=Vector3.Cross(front-back,starboard-port).normalized;
            var attitude=Quaternion.LookRotation(Vector3.ProjectOnPlane(forward,up),up);
            shell.SetPositionAndRotation((front+back+port+starboard)*.25f+Vector3.up*rideHeight,attitude);
            cockpit.SetPositionAndRotation(Body+attitude*new Vector3(0,.22f,.17f),attitude);
            foreach(var leg in legs)
            {
                Vector3 hip=Body+attitude*leg.socket, foot=leg.toe.position, axis=foot-hip;
                Vector3 outward=right*Mathf.Sign(leg.rest.x);
                var bend=Vector3.ProjectOnPlane(outward+up*.5f,axis).normalized;
                // 等长两节腿：膝位于髋足连线中垂面，选择向外的解。仅用于可视化，不推动刚体。
                float reach=Mathf.Sqrt(Mathf.Max(0,.90f*.90f-axis.sqrMagnitude*.25f));
                var knee=(hip+foot)*.5f+bend*reach;
                leg.knee.position=knee;
                leg.limb.SetPosition(0,hip); leg.limb.SetPosition(1,knee); leg.limb.SetPosition(2,foot);
            }
        }

        void Update()
        {
            if(Input.GetKeyDown(KeyCode.R)) Restart(Locked);
            if(Input.GetKeyDown(KeyCode.L)) Restart(!Locked);
            if(Input.GetKeyDown(KeyCode.Space)) Paused=!Paused;
            Frame(Body+forward*.3f-Vector3.up*.23f,-right*5.8f+Vector3.up*3.0f-forward*3.2f,2.4f);
        }

        protected override void Panel()
        {
            string state=Fault ?? (Finished ? "route complete" : Paused ? "paused" : $"swing tripod {(group==0 ? "A" : "B")}");
            Label(34,$"{(Locked ? "World-locked" : "Body-follow control")}    |    {state}    |    Route {travel:F1} / {length:F1} m    |    Chassis tilt {Vector3.Angle(BodyUp,Vector3.up):F1} deg");
            Label(62,$"Stance: peak slip {MaxSlip:F3} m / gap {MaxSupportGap:F3} m     |     Swing: peak clearance {MaxSwingLift:F3} m     |     Gold discs: stance anchors");
            if(Button(14,230,Paused ? "Space   Resume" : "Space   Pause")) Paused=!Paused;
            if(Button(250,383,Locked ? "L   Compare: body-follow feet" : "L   Compare: world-locked feet")) Restart(!Locked);
            if(Button(639,247,"R   Restart this run")) Restart(Locked);
        }
    }
}
