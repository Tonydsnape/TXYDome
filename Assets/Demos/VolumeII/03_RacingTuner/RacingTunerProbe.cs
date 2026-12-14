#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TXYDome.VolumeII.Racing
{
    public sealed class RacingTunerProbe : MonoBehaviour
    {
        public const string ScenePath="Assets/Demos/VolumeII/03_RacingTuner/RacingTuner.unity";
        public const string Key="TXYDome.II03.Check";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
#if UNITY_EDITOR
            if (!UnityEditor.SessionState.GetBool(Key,false)) return;
#else
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"-ii03Check")<0) return;
            Application.runInBackground=true;
#endif
            new GameObject("II03 play probe").AddComponent<RacingTunerProbe>();
        }
        void OnEnable() => Application.logMessageReceived+=OnLog;
        void OnDisable() => Application.logMessageReceived-=OnLog;
        static void OnLog(string message,string trace,LogType type)
        {
            if (type==LogType.Error || type==LogType.Assert || type==LogType.Exception) Finish(1);
        }
        static void Finish(int code)
        {
#if UNITY_EDITOR
            UnityEditor.SessionState.SetInt(Key+".exit",code);
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit(code);
#endif
        }
        static void Require(bool ok,string detail)
        { if (!ok) throw new InvalidOperationException("[II03] "+detail); }
        static void CheckRules(Circuit c)
        {
            var a=c.center[0]; var b=c.center[1];
            Require(c.Inspect(0,a,a)==Circuit.Passage.Inside && c.Inspect(0,a,b+c.tangent[1]*.1f)==Circuit.Passage.Crossed,
                "Stationary car advanced, or valid gate crossing rejected");
            Require(c.Inspect(0,a,c.center[3])==Circuit.Passage.Outside &&
                c.Inspect(0,a,a-c.tangent[0])==Circuit.Passage.Outside &&
                c.Inspect(0,a,b+c.left[1]*(Circuit.HalfWidth+1)+c.tangent[1]*.1f)==Circuit.Passage.Outside,
                "Skipped, backward, or out-of-width gate accepted");
            var normal=Lap.Evaluate(c,Driver.Manual);
            // 零弯速规划确实让车停满 60 s，而非只捏造一条 DNF 记录来测试比较器。
            var stalled=Lap.Evaluate(c,new Driver(7,0,1));
            var unsafeLap=Lap.Evaluate(c,new Driver(13,1000,1.35f));
            Require(normal.finished && !stalled.finished && stalled.gates==0 && stalled.Seconds==60 &&
                stalled.Compare(normal)>0 && unsafeLap.outs>0 && unsafeLap.Score>unsafeLap.Seconds,
                $"Rule regression: manual={normal}, stalled={stalled}, reckless={unsafeLap}");
            var early=new LapResult { ticks=1 };
            Require(early.Compare(normal)>0,"Short incomplete trial outranked a finisher");
            Debug.Log($"[II03 RULES] stopped={stalled}; reckless={unsafeLap}; skipped/backward/out-of-width gates rejected");
        }
        static IEnumerator Screenshot(string name)
        {
#if !UNITY_EDITOR
            var args=Environment.GetCommandLineArgs(); int i=Array.IndexOf(args,"-ii03Shots");
            if (i>=0)
            {
                Require(i+1<args.Length,"Supply -ii03Shots <directory>");
                Directory.CreateDirectory(args[i+1]);
                yield return new WaitForEndOfFrame();
                var tex=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                tex.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
                File.WriteAllBytes(Path.Combine(args[i+1],name+".png"),tex.EncodeToPNG());
                Destroy(tex);
            }
#endif
            yield break;
        }
        static IEnumerator Drive(RacingTunerLab lab,LapResult manual,LapResult tuned,string name)
        {
            lab.Replay();
            var a=lab.ManualLap; var b=lab.TunedLap;
            Require(a.track==b.track && a.Position==b.Position && a.Forward==b.Forward && a.Speed==0 && b.Speed==0,"Unequal starts");
            bool brake=false, release=false, shot=false;
            double deadline=Time.realtimeSinceStartupAsDouble+45;
            while (!a.Done || !b.Done)
            {
                Require(Time.realtimeSinceStartupAsDouble<deadline,"Replay timeout");
                if (b.Braking) brake=true;
                if (brake && !b.Braking && !b.Done && b.Speed>1) release=true;
                if (!shot && a.result.gates>a.track.Count/4 && b.Braking && Vector2.Distance(a.Position,b.Position)>6)
                {
                    shot=true;
                    yield return Screenshot(name);
                }
                yield return null;
            }
            Require(brake && release && a.result.Same(manual) && b.result.Same(tuned),"Visible replay did not brake/release or differ-free match scoring");
            Debug.Log($"[II03 REPLAY] {name}: manual={a.result}, learned={b.result}, brake & release observed.");
        }
        IEnumerator Start()
        {
            yield return null;
            Require(SceneManager.GetActiveScene().path==ScenePath,"Not the II03 scene");
            var lab=Camera.main.GetComponent<RacingTunerLab>();
            lab.Retrain(); lab.ToggleCourse();
            Require(!lab.OnHoldout && lab.TunedLap==null,"Holdout or winner available before training");
            while (!lab.Search.Done) yield return null;
            var first=lab.Search; var hm=lab.HoldManual; var ht=lab.HoldTuned;
            Require(first.Trials==RacingSearch.Population*RacingSearch.Generations && first.Best.Compare(first.baseline)<0 &&
                !first.Winner.Equals(Driver.Manual),"Expected a data-selected improvement on the training circuit");
            CheckRules(lab.ManualLap.track);
            lab.ToggleSpeed();
            yield return Drive(lab,first.baseline,first.Best,"II03-training");
            lab.ToggleCourse(); Require(lab.OnHoldout,"Holdout switch failed");
            yield return Drive(lab,hm,ht,"II03-holdout");
            lab.Retrain();
            while (!lab.Search.Done) yield return null;
            Require(!lab.OnHoldout && lab.Search.Winner.Equals(first.Winner) && lab.HoldManual.Same(hm) &&
                lab.HoldTuned.Same(ht) && lab.Search.baseline.Same(first.baseline),"Same seed did not reproduce results");
            for (int i=0;i<RacingSearch.Generations;i++)
                Require(lab.Search.history[i].Same(first.history[i]),"Generation history mismatch at "+i);
#if !UNITY_EDITOR
            int vsync=QualitySettings.vSyncCount; QualitySettings.vSyncCount=0;
            using (var frames=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread",120))
            {
                for (int i=0;i<30;i++) yield return null;
                var ms=new double[120]; double last=Time.realtimeSinceStartupAsDouble;
                for (int i=0;i<ms.Length;i++)
                {
                    yield return null;
                    double now=Time.realtimeSinceStartupAsDouble; ms[i]=(now-last)*1000; last=now;
                }
                Array.Sort(ms);
                Debug.Log($"[II03 FRAME] {Screen.width}x{Screen.height} {SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName}; replay interval P50/P95={ms[59]:F2}/{ms[113]:F2} ms, profiler samples={frames.Count}");
            }
            QualitySettings.vSyncCount=vsync;
#endif
            Debug.Log("[II03 PLAY] PASS: ordered lap, penalties, training-only selection, live A/B on both circuits, exact seeded refit.");
            Finish(0);
        }
    }
}
#endif
