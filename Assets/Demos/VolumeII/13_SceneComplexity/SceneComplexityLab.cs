using System;
using UnityEngine;

namespace TXYDome.VolumeII
{
    public sealed class SceneComplexityLab : CourseLab
    {
        [SerializeField] Material fineGround, coarseGround;
        // 每个路点提交三帧，按“帧序号”而非墙钟时间配对。慢机不跳点，快机不重复采样。
        internal const int FramesPerStep = 3, Frames = (MeshResidencyLab.LastStep + 1) * FramesPerStep;
        internal const int ScanStart = 84 * FramesPerStep, ScanEnd = 224 * FramesPerStep;
        internal readonly FrameBudget Budget = new FrameBudget();
        internal SurveyTerrain Terrain { get; private set; }
        internal bool Adaptive { get; private set; }
        internal bool Finished { get; private set; }
        internal int Sample { get; private set; }
        internal int Step => Mathf.Max(Sample, 0) / FramesPerStep;
        internal Vector3 Chassis => body.position;
        internal Vector3 Contact(int i) => feet[i].position - Vector3.up*.12f;
        readonly Transform[] feet = new Transform[4];
        Transform body, beacon;
        int warmup, lastStep, lastLevel, savedSync, savedCap;
        double lastTime;
        float rawMs;
        string timing, detail, comparison = "Complete a patrol to keep its mean / P95 frame time and mean terrain triangles.";
        readonly string[] completed = {"--", "--"};
        readonly float[] intervals = new float[Frames];
        readonly int[] triangles = new int[Frames], fine = new int[Frames], rays = new int[Frames];
        protected override string Heading => "VOLUME II   /   13      |      Scene complexity budget";

        protected override void Awake()
        {
            base.Awake();
            Terrain = new SurveyTerrain(fineGround, coarseGround);
            body = Shape("Survey sled", PrimitiveType.Cube, new Vector3(1.45f,.48f,1.9f), Blue);
            beacon = Shape("Survey beacon", PrimitiveType.Sphere, Vector3.one*.52f, Gold);
            for (int i = 0; i < feet.Length; i++)
                feet[i] = Shape("Ground contact "+i, PrimitiveType.Sphere, new Vector3(.38f,.24f,.52f), Mint);
            savedSync = QualitySettings.vSyncCount; savedCap = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = 90;
            Replay(true);
        }

        internal void Replay(bool adaptive)
        {
            Adaptive = adaptive; Finished = false; Sample = -1; warmup = 15;
            Budget.Reset(); lastStep = lastLevel = -1; rawMs = 0;
            Present(); RefreshText();
            lastTime = Time.realtimeSinceStartupAsDouble;
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.M)) { Replay(!Adaptive); return; }
            if (Input.GetKeyDown(KeyCode.R)) { Replay(Adaptive); return; }
            if (Finished) return;
            double now = Time.realtimeSinceStartupAsDouble;
            float interval = (float)((now - lastTime) * 1000);
            lastTime = now;
            if (warmup > 0 && --warmup > 0) return;

            if (Sample >= 0)
            {
                // 这个间隔属于“刚刚显示完”的帧。先记下该帧的真实半径所产生的细节，再改下一帧预算。
                intervals[Sample] = rawMs = interval;
                triangles[Sample] = Terrain.Triangles; fine[Sample] = Terrain.FineTiles; rays[Sample] = Terrain.ReturnCount;
                Budget.Observe(interval, Adaptive);
                if (Sample == Frames - 1)
                {
                    Finished = true; Finish(); RefreshText(); return;
                }
            }
            Sample++;
            Present();
            if ((Sample & 7) == 0 || Sample == ScanStart || Sample == ScanEnd) RefreshText();
        }

        void Present()
        {
            var p = MeshResidencyLab.Route(Step);
            if (Step != lastStep || lastLevel != Budget.Level)
                Terrain.SetRadius(p, Budget.Radius);
            if (Step != lastStep)
            {
                var dir = (MeshResidencyLab.Route(Step+1) - MeshResidencyLab.Route(Step-1)).normalized;
                var fwd = new Vector3(dir.x,0,dir.y);
                var right = Vector3.Cross(Vector3.up, fwd);
                // 接地点只认本帧真实的精细地表 Collider；最小精细半径 3 m 大于整个车体足迹。
                for (int i = 0; i < feet.Length; i++)
                {
                    var offset = ((i & 1) == 0 ? -.82f : .82f)*right + (i < 2 ? -.74f : .74f)*fwd;
                    var origin = new Vector3(p.x,24,p.y) + offset;
                    if (!Physics.Raycast(origin, Vector3.down, out var hit, 48, TraversalCourse.Solid, TraversalCourse.Triggers))
                        throw new InvalidOperationException("Unsupported patrol at "+origin);
                    feet[i].position = hit.point + Vector3.up*.12f;
                }
                var front = (Contact(2) + Contact(3))*.5f;
                var rear = (Contact(0) + Contact(1))*.5f;
                var up = Vector3.Cross(front-rear, Contact(1)-Contact(0)).normalized;
                body.SetPositionAndRotation((front+rear)*.5f + up*.55f, Quaternion.LookRotation(front-rear,up));
                beacon.position = body.position + up*.4f;
            }
            lastStep = Step; lastLevel = Budget.Level;
            Terrain.Scan(Sample >= ScanStart && Sample < ScanEnd, Sample);
        }

        void Finish()
        {
            string mode = Adaptive ? "AUTO" : "FIXED";
            string Summarize(string phase, int from, int to)
            {
                int n = to-from;
                var sorted = new float[n];
                Array.Copy(intervals, from, sorted, 0, n); Array.Sort(sorted);
                double ms = 0; int tris = 0, tiles = 0, returns = 0;
                for (int i = from; i < to; i++)
                { ms += intervals[i]; tris += triangles[i]; tiles += fine[i]; returns += rays[i]; }
                float p95 = sorted[Mathf.CeilToInt(.95f*n)-1];
                Debug.Log($"[II13] {mode} {phase} n={n}: mean={ms/n:F2} ms p95={p95:F2} ms fine={tiles/(float)n:F2} tris={tris/(float)n:F0} returns={returns/(float)n:F0}");
                return $"{ms/n:F1}/{p95:F1} ms, {tris/(float)n:F0} tris";
            }
            completed[Adaptive ? 1 : 0] = Summarize("ALL", 0, Frames);
            Summarize("QUIET", 0, ScanStart); Summarize("SCAN", ScanStart, ScanEnd); Summarize("RECOVER", ScanEnd, Frames);
            comparison = $"Completed  mean/P95    Fixed: {completed[0]}     |     Auto: {completed[1]}";
        }

        void RefreshText()
        {
            string phase = Sample < 0 ? "WARM UP" : Finished ? "FINISHED" :
                Sample < ScanStart ? "QUIET" : Sample < ScanEnd ? "DENSE SCAN" : "RECOVERY";
            timing = $"{(Adaptive ? "AUTO" : "FIXED")}    {phase}    {Step}/{MeshResidencyLab.LastStep}     |     Target {FrameBudget.TargetMs:F1} ms     Last frame {rawMs:F1} ms     Filter {Budget.FilteredMs:F1} ms";
            detail = $"Fine radius {Budget.Radius} m   (level {Budget.Level+1}/5)     |     Fine {Terrain.FineTiles}    Coarse {Terrain.CoarseTiles}    Terrain tris {Terrain.Triangles:N0}    Scan returns {Terrain.ReturnCount:N0}";
        }

        void LateUpdate() => Frame(Chassis, new Vector3(12,21,-18), 17);
        protected override void Panel()
        {
            Label(31, timing, 16, Gold); Label(55, detail); Label(78, comparison, 14);
            if (Button(14,150,"M   /   Switch mode")) Replay(!Adaptive);
            if (Button(174,100,"R   /   Replay")) Replay(Adaptive);
            // 下方时间条用颜色标出预定负载窗口，不代表预算档位。
            const float x = 304, w = 576;
            void Bar(float start, float width, Color color, float height)
            {
                GUI.color = color;
                GUI.DrawTexture(new Rect(x+start,116-height*.5f,width,height),Texture2D.whiteTexture);
            }
            Bar(0,w,Blue,5); Bar(w*ScanStart/Frames,w*(ScanEnd-ScanStart)/Frames,Gold,5);
            Bar(w*Mathf.Max(Sample,0)/(Frames-1),3,Color.white,18); GUI.color = Color.white;
        }
        protected override void OnDestroy()
        {
            QualitySettings.vSyncCount = savedSync; Application.targetFrameRate = savedCap;
            Terrain?.Dispose(); base.OnDestroy();
        }
    }
}
