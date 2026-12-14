using UnityEngine;

namespace TXYDome.VolumeII
{
    public sealed class MeshResidencyLab : CourseLab
    {
        [SerializeField] Material fineGround, coarseGround;
        public const int LastStep = 336;
        const float Tick = 1f/24;
        readonly Transform[] soles = new Transform[6];
        readonly Transform[] knees = new Transform[6];
        readonly LineRenderer[] legs = new LineRenderer[6];
        Transform shell, cockpit;
        Camera patrolCamera;
        int sceneMask;
        public PatrolTerrain Terrain { get; private set; }
        public bool AllFine { get; private set; }
        public bool Draining { get; private set; }
        public bool Paused { get; private set; }
        public int Step { get; private set; }
        public Vector3 Body => shell.position;
        public Vector3 Sole(int i) => soles[i].position - Vector3.up*.045f;
        bool requestedBaseline;
        float clock;
        string readout, comparison = "Finish a patrol to keep its peak.";
        readonly PatrolTerrain.Counts[] finished = new PatrolTerrain.Counts[2];
        protected override string Heading => "VOLUME II   /   14      |      Mesh residency patrol";

        protected override void Awake()
        {
            base.Awake();
            patrolCamera = GetComponent<Camera>();
            sceneMask = patrolCamera.cullingMask;
            Terrain = new PatrolTerrain(new GameObject("Patrol terrain (pooled slots)").transform, fineGround, coarseGround);
            // 沿用第 9 章的蓝色机身、金色驾驶舱、六足和折线腿；不带入该章常驻地板。
            shell = Shape("Chassis", PrimitiveType.Cube, new Vector3(1.02f,.37f,1.56f), Blue);
            cockpit = Shape("Pilot blister", PrimitiveType.Sphere, new Vector3(.66f,.43f,.85f), Gold);
            for (int i = 0; i < 6; i++)
            {
                soles[i] = Shape("Sole "+i, PrimitiveType.Sphere, new Vector3(.26f,.09f,.33f), Mint);
                knees[i] = Shape("Knee "+i, PrimitiveType.Sphere, Vector3.one*.22f, Gold);
                legs[i] = Stroke("Hip / knee / sole "+i, new Color32(32,57,79,255), .12f, 3);
            }
            Draining = true;
        }

        public void Replay(bool baseline)
        {
            requestedBaseline = baseline;
            Terrain.Clear();
            // 重播是一次新实验，不让等待旧资源销毁的那一帧显示悬空机甲。
            patrolCamera.cullingMask = 0;
            Draining = true; Paused = false;
        }

        // 两种策略共享整数路标和同一个时钟。每渲染帧至多走一步，低帧率下宁可减速，
        // 也不跨过边界采样点，或把不同步的延迟销毁挤到一帧，破坏 A/B 峰值口径。
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.M)) Replay(!requestedBaseline);
            if (Input.GetKeyDown(KeyCode.R)) Replay(requestedBaseline);
            if (Input.GetKeyDown(KeyCode.Space)) Paused = !Paused;
            Terrain.CollectDestroyed();
            if (Draining)
            {
                if (Terrain.Live.vertices != 0) return;
                Terrain.BeginRun();
                AllFine = requestedBaseline; Draining = false; Step = 0; clock = 0;
                Visit();
                patrolCamera.cullingMask = sceneMask;
            }
            else if (!Paused && Step < LastStep)
            {
                clock += Time.deltaTime;
                if (clock < Tick) return;
                clock = Mathf.Min(clock-Tick, Tick);
                Step++;
                Visit();
                if (Step == LastStep)
                {
                    finished[AllFine ? 1 : 0] = Terrain.Peak;
                    string Result(int i) => finished[i].vertices == 0 ? "-" : finished[i].ToString();
                    comparison = $"Completed peaks    Stream: {Result(0)}    |    All fine: {Result(1)}";
                }
            }
        }

        internal static Vector2 Route(int step)
        {
            float t = step*.25f;
            return new Vector2(6+t, 12+.44f*t+6*Mathf.Sin(t*.12f));
        }

        static Vector3 Ground(float x, float z)
        {
            if (Physics.Raycast(new Vector3(x,20,z), Vector3.down, out var hit, 40,
                TraversalCourse.Solid, TraversalCourse.Triggers)) return hit.point;
            throw new System.InvalidOperationException($"Missing patrol surface at {x:F3}, {z:F3}");
        }

        void Visit()
        {
            Vector2 p = Route(Step);
            Terrain.Apply(p, AllFine);
            var tangent = (Route(Step+1)-Route(Step-1)).normalized;
            var forward = new Vector3(tangent.x,0,tangent.y);
            var right = Vector3.Cross(Vector3.up,forward);
            var center = Ground(p.x,p.y);
            Vector3 Contact(Vector3 offset) => Ground(p.x+offset.x, p.y+offset.z);
            var up = Vector3.Cross(Contact(forward*.55f)-Contact(-forward*.55f),
                Contact(right*.45f)-Contact(-right*.45f)).normalized;
            var attitude = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward,up), up);
            shell.SetPositionAndRotation(center+Vector3.up*.95f, attitude);
            cockpit.SetPositionAndRotation(Body+attitude*new Vector3(0,.22f,.17f), attitude);
            for (int i = 0; i < 6; i++)
            {
                int side = i < 3 ? -1 : 1;
                float along = (i%3-1)*.70f;
                float phase = Step*.31f + (i%2)*Mathf.PI;
                var foot = Contact(right*(side*1.08f)+forward*(along+.22f*Mathf.Cos(phase)));
                foot.y += .22f*Mathf.Max(0, Mathf.Sin(phase));
                soles[i].position = foot+Vector3.up*.045f;
                var hip = Body+attitude*new Vector3(side*.43f,0,along*.85f);
                knees[i].position = (foot+hip)*.5f + right*(side*.32f) + up*.36f;
                legs[i].SetPosition(0,hip);
                legs[i].SetPosition(1,knees[i].position);
                legs[i].SetPosition(2,foot);
            }
            readout = $"{(AllFine ? "ALL FINE" : "STREAM")}   {Step}/{LastStep}   |   Fine {Terrain.FineTiles}   Coarse {Terrain.CoarseTiles}   |   Run peak  {Terrain.Peak}";
        }

        void LateUpdate() => Frame(Body, new Vector3(10,14,-14), 9);

        protected override void Panel()
        {
            Label(35, Draining ? "Releasing previous patrol meshes..." : readout, 16, Gold);
            Label(65, comparison, 14);
            if (Button(14,150,"M   /   Switch mode")) Replay(!requestedBaseline);
            if (Button(174,100,"R   /   Replay")) Replay(requestedBaseline);
            if (Button(284,146,Paused ? "Space   /   Resume" : "Space   /   Pause")) Paused = !Paused;
            if (Event.current.type != EventType.Repaint) return;
            const float ox = 714, oy = 6, cell = 12;
            for (int z = 0; z < PatrolTerrain.Rows; z++)
            for (int x = 0; x < PatrolTerrain.Columns; x++)
            {
                var d = Terrain.At(x,z);
                GUI.color = d == PatrolTerrain.Detail.Fine ? Mint : d == PatrolTerrain.Detail.Coarse ? Blue : new Color32(56,69,79,255);
                GUI.DrawTexture(new Rect(ox+x*cell, oy+(PatrolTerrain.Rows-1-z)*cell, cell-1, cell-1),Texture2D.whiteTexture);
            }
            // 正北朝上，路线用点列避免它被误读成地块边界；金色标记才是当前位置。
            for (int i = 0; i <= LastStep; i += 4) Mark(Route(i), 2, Color.white);
            Mark(Route(Step), 7, Gold);
            Legend(0, "Off", new Color32(56,69,79,255));
            Legend(43, "Coarse", Blue);
            Legend(112, "Fine", Mint);
            void Legend(int x, string label, Color color)
            {
                GUI.color = color;
                GUI.DrawTexture(new Rect(ox+x, oy+105, 8, 8),Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(ox+x+11,oy+97,53,24), label);
            }
            void Mark(Vector2 p, float size, Color color)
            {
                GUI.color = color;
                GUI.DrawTexture(new Rect(ox+p.x*cell/PatrolTerrain.Size-size/2,
                    oy+(PatrolTerrain.Rows-p.y/PatrolTerrain.Size)*cell-size/2, size, size),Texture2D.whiteTexture);
            }
        }

        protected override void OnDestroy()
        {
            Terrain?.Dispose();
            base.OnDestroy();
        }
    }
}
