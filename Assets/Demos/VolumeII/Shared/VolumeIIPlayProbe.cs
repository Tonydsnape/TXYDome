#if UNITY_EDITOR || VOLUME_II_CHECKS
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
#if VOLUME_II_CHECKS && !UNITY_EDITOR
using System.IO;
using Unity.Profiling;
#endif

namespace TXYDome.VolumeII
{
    public sealed class VolumeIIPlayProbe : MonoBehaviour
    {
        public const string Key="TXYDome.VolumeII.PlayChecks";
        static void Require(bool predicate,string description)
        {
            if(!predicate) throw new InvalidOperationException("Volume II check: "+description);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
#if UNITY_EDITOR
            if(!UnityEditor.SessionState.GetBool(Key,false)) return;
#endif
            var go=new GameObject("Volume II acceptance"); DontDestroyOnLoad(go); go.AddComponent<VolumeIIPlayProbe>();
        }
        void OnEnable() => Application.logMessageReceived+=OnLog;
        void OnDisable() => Application.logMessageReceived-=OnLog;
        static void OnLog(string message,string trace,LogType type)
        {
            if(type==LogType.Exception || type==LogType.Error || type==LogType.Assert) Finish(1);
        }
        static void Finish(int code)
        {
#if UNITY_EDITOR
            if(Application.isBatchMode) UnityEditor.EditorApplication.Exit(code);
            else UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit(code);
#endif
        }

        IEnumerator Start()
        {
            Application.runInBackground=true;
            yield return null;
            var q=Camera.main.GetComponent<QueryProbesLab>();
            Require(q.Preset==0 && !q.RayHit && q.SweepHit && !q.StartOccupied && !q.GoalOccupied,"edge disagreement");
            float edge=q.SweepDistance;
            q.ToggleObstacle(); Require(!q.RayHit && !q.SweepHit,"removing the actual collider clears both probes");
            q.ToggleObstacle(); q.Select(1); Require(q.RayHit && q.SweepHit,"centre intersects both");
            q.Select(2); Require(!q.RayHit && !q.SweepHit,"free lane");
            q.Select(3); Require(q.StartOccupied && !q.GoalOccupied && !q.SweepHit,"start overlap not a sweep");
            q.Select(4); Require(!q.StartOccupied && q.GoalOccupied && q.SweepHit,"goal overlap");
            q.Select(0);
            Debug.Log($"[VOLUME II] Edge: ray clear / sweep {edge:F3} m; removed: both clear; centre, free and both overlap controls passed.");
            yield return Capture("10-edge");

            yield return SceneManager.LoadSceneAsync("Traversal"); yield return null;
            var climber=Camera.main.GetComponent<TraversalLab>();
            for(int i=0;i<4;i++)
            {
                climber.Select(i);
                var start=climber.Feet;
                var expected=i==0 ? TraversalLab.Move.Vault : i==1 ? TraversalLab.Move.Mantle : TraversalLab.Move.Rejected;
                Require(climber.Decision==expected,"measured decision for lane "+i);
                climber.Attempt();
                if(i<2)
                {
                    float peak=start.y, deadline=Time.realtimeSinceStartup+15;
                    while(climber.Moving && Time.realtimeSinceStartup<deadline)
                    {
                        yield return null;
                        Require(!TraversalLab.BodyOverlaps(climber.Feet),"body entered solid in flight");
                        peak=Mathf.Max(peak,climber.Feet.y);
                    }
                    Require(climber.Completed && Vector3.Distance(climber.Feet,climber.Destination)<.01f,"actually reached destination");
                    Require(climber.Feet.z>start.z+1.5f && peak>start.y+.9f,"travelled over face");
                    Require(Physics.Raycast(climber.Feet+Vector3.up*.08f,Vector3.down,out var hit,.1f,TraversalCourse.Solid) &&
                        Mathf.Abs(hit.point.y-climber.Feet.y)<.01f,"placed on actual surface");
                    Require(i==0 ? Mathf.Abs(climber.Feet.y-start.y)<.02f : climber.Feet.y-start.y>1.3f,"landing elevation");
                    Debug.Log($"[VOLUME II] {expected}: start {start:F2}, peak y={peak:F2}, landed {climber.Feet:F2}");
                    if(i==1) yield return Capture("11-mantle");
                }
                else
                {
                    yield return null;
                    Require(!climber.Moving && !climber.Completed && climber.Feet==start,"rejection must not displace actor");
                    Require(climber.Reason==(i==2 ? TraversalLab.Block.NoClearance : TraversalLab.Block.UnsafeLanding),"distinguish canopy and gap");
                    Debug.Log($"[VOLUME II] Station {i+1}: refused ({climber.Reason}); feet unchanged.");
                }
            }
            // 不换车道，只改变几何：拆掉顶棚应该由拒绝变成可翻；拆掉低障则没有可翻的面。
            climber.Select(2);
            var roofProbe=climber.Feet+climber.course.laneStarts[2].forward*2+Vector3.up*1.1f;
            Require(Physics.Raycast(roofProbe,Vector3.up,out var roof,2,TraversalCourse.Solid),"find canopy above hurdle");
            roof.collider.gameObject.SetActive(false); climber.Select(2);
            Require(climber.Decision==TraversalLab.Move.Vault,"same lane, canopy removed");
            climber.course.removableObstacle.SetActive(false); climber.Select(0);
            Require(climber.Reason==TraversalLab.Block.NoFace,"same lane, hurdle removed");

            yield return SceneManager.LoadSceneAsync("TripodGait"); yield return null;
            var gait=Camera.main.GetComponent<TripodGaitLab>();
            yield return ObserveWalk(gait,true);
            yield return ObserveWalk(gait,false);
#if VOLUME_II_CHECKS && !UNITY_EDITOR
            QualitySettings.vSyncCount=0; Application.targetFrameRate=-1;
            gait.Restart(true);
            using(var main=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread",256))
            {
                for(int i=0;i<130;i++) yield return null;
                var samples=main.ToArray();
                if(samples.Length>0)
                {
                    long sum=0; foreach(var s in samples) sum+=s.Value;
                    Debug.Log($"[VOLUME II PROFILE] Main thread mean {sum/(1e6*samples.Length):F3} ms ({samples.Length} frames)");
                }
            }
#endif
            Debug.Log("[VOLUME II PLAY] PASS | query, traversal and both gait controls.");
            Finish(0);
        }

        // 验收从可见足端与独立射线读取数据，不把 HUD 的累计量当成断言依据。
        static IEnumerator ObserveWalk(TripodGaitLab gait,bool locked)
        {
            gait.Restart(locked);
            var previousSwing=new bool[6]; var anchors=new Vector3[6]; var previousSole=new Vector3[6];
            for(int i=0;i<6;i++) previousSole[i]=gait.Sole(i);
            var fixedTick=new WaitForFixedUpdate();
            float slip=0,gap=0,swing=0,pitch=0,baseY=gait.Body.y;
            int rampTicks=0, groups=0;
            bool first=true, captured=false;
            float deadline=Time.realtimeSinceStartup+35;
            while(!gait.Finished && Time.realtimeSinceStartup<deadline)
            {
                yield return fixedTick;
                Require(gait.Fault==null,"walk fault: "+gait.Fault);
                if(gait.Finished) break;
                Require(TraversalCourse.Ground(gait.Body,out var ground),"ground under walker");
                bool onSlope=ground.normal.y<.98f && gait.Body.z>.1f && gait.Body.z<4;
                if(onSlope)
                {
                    rampTicks++; groups|=gait.InSwing(0) ? 1 : 2;
                    pitch=Mathf.Max(pitch,Vector3.Angle(gait.BodyUp,Vector3.up));
                    Require(Vector3.Angle(gait.BodyUp,ground.normal)<1.5f,"body follows the measured slope");
                }
                for(int i=0;i<6;i++)
                {
                    bool moving=gait.InSwing(i);
                    Require(moving==(i%2==0 ? gait.InSwing(0) : !gait.InSwing(0)),"two complementary tripods");
                    Vector3 foot=gait.Sole(i);
                    Require(TraversalCourse.Ground(foot,out var contact),"ground under sole");
                    float h=foot.y-contact.point.y;
                    Require(h>-.015f,"foot penetrated ground");
                    // 上一帧落地的位置才是原始接触点：错误对照在支撑的第一步就已经滑动。
                    if(!moving && (first || previousSwing[i])) anchors[i]=previousSole[i];
                    if(onSlope && !moving)
                    { slip=Mathf.Max(slip,Vector3.Distance(foot,anchors[i])); gap=Mathf.Max(gap,Mathf.Abs(h)); }
                    if(onSlope && moving) swing=Mathf.Max(swing,h);
                    previousSwing[i]=moving;
                    previousSole[i]=foot;
                }
                first=false;
                if(locked && onSlope && swing>.28f && !captured) { captured=true; yield return Capture("09-slope"); }
            }
            Require(gait.Finished && gait.Body.y-baseY>1.6f && Mathf.Abs(gait.Body.z-gait.course.walkEnd.position.z)<.03f,"actually crossed to upper deck");
            Require(rampTicks>40 && groups==3 && pitch>15 && gap<.012f && swing>.27f && swing<.37f,"slope stance and swing evidence");
            Require(locked ? slip<.01f : slip>.45f,"world lock versus deliberately sliding support");
            Debug.Log($"[VOLUME II] {(locked ? "locked" : "body-follow")}: end {gait.Body:F2}, slope ticks={rampTicks}, tilt={pitch:F2} deg, stance slip={slip:F3} m, gap={gap:F3} m, swing clearance={swing:F3} m");
        }

        static IEnumerator Capture(string label)
        {
#if VOLUME_II_CHECKS && !UNITY_EDITOR
            var args=Environment.GetCommandLineArgs(); int at=Array.IndexOf(args,"-volumeImages");
            if(at>=0)
            {
                yield return new WaitForEndOfFrame();
                var texture=ScreenCaptureTexture();
                try { File.WriteAllBytes(Path.Combine(args[at+1],label+".png"),texture.EncodeToPNG()); }
                finally { Destroy(texture); }
            }
#endif
            yield break;
        }
#if VOLUME_II_CHECKS && !UNITY_EDITOR
        static Texture2D ScreenCaptureTexture()
        {
            var texture=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            texture.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);
            return texture;
        }
#endif
    }
}
#endif
