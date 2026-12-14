using Unity.Profiling;
using UnityEngine;

namespace TXYDome.VolumeII.Racing
{
    [RequireComponent(typeof(Camera))]
    public sealed class RacingTunerLab : MonoBehaviour
    {
        static readonly ProfilerMarker SampleCost=new ProfilerMarker("II03.SampleLap");
        static readonly Color32 Paper=new Color32(229,240,238,255), Muted=new Color32(159,180,185,255),
            Ink=new Color32(16,31,40,255), Plate=new Color32(30,49,60,255), Rule=new Color32(57,78,89,255);
        static Color32 Gold => CircuitDrawing.Manual;
        static Color32 Mint => CircuitDrawing.Learned;
        Circuit training, holdout;
        internal RacingSearch Search { get; private set; }
        internal Lap ManualLap { get; private set; }
        internal Lap TunedLap { get; private set; }
        internal LapResult HoldManual { get; private set; }
        internal LapResult HoldTuned { get; private set; }
        internal bool OnHoldout { get; private set; }
        Circuit Active => OnHoldout ? holdout : training;
        Mesh trainingRoad, holdoutRoad, manualCar, tunedCar, lamps;
        Material paint;
        Camera view;
        GUIStyle text, bold;
        float clock, rest;
        bool fast;
        Rect bounds;
        float scale=1;
        string generation, manualLive, tunedLive, lapA, lapB, outA, outB, scoreA, scoreB, gap, trackText;
        string lookA,cornerA,brakeA,lookB,cornerB,brakeB;
        int nextUi;

        void Awake()
        {
            view=GetComponent<Camera>(); view.transform.rotation=Quaternion.Euler(90,0,0);
            view.backgroundColor=Ink; view.orthographic=true;
            training=Circuit.Training(); holdout=Circuit.Holdout();
            var drawing=new CircuitDrawing();
            trainingRoad=drawing.Road(training); holdoutRoad=drawing.Road(holdout);
            manualCar=drawing.Car(Gold,true); tunedCar=drawing.Car(Mint,false); lamps=drawing.Brake();
            paint=new Material(Shader.Find("Sprites/Default"));
            Layout(); Retrain();
        }
        void OnDestroy()
        {
            Destroy(trainingRoad); Destroy(holdoutRoad); Destroy(manualCar); Destroy(tunedCar);
            Destroy(lamps); Destroy(paint);
        }
        void Layout()
        {
            Rect safe=Screen.safeArea;
            scale=Mathf.Max(.01f,Mathf.Min(safe.width/1120f,safe.height/630f));
            bounds=new Rect(safe.center.x-560*scale,Screen.height-safe.center.y-315*scale,1120*scale,630*scale);
            float pixels=5.1f*scale;
            view.orthographicSize=Screen.height/(2*pixels);
            view.transform.position=new Vector3((Screen.width*.5f-bounds.x-376*scale)/pixels,12,
                (bounds.y+298*scale-Screen.height*.5f)/pixels);
        }
        internal void Retrain()
        {
            OnHoldout=false;
            Search=new RacingSearch(training);
            Replay(); RefreshResults();
        }
        internal void ToggleCourse()
        {
            if (!Search.Done) return;
            OnHoldout=!OnHoldout; Replay(); RefreshResults();
        }
        internal void Replay()
        {
            ManualLap=new Lap(Active,Driver.Manual);
            TunedLap=Search.Done ? new Lap(Active,Search.Winner) : null;
            clock=rest=0; nextUi=0; RefreshLive();
        }
        internal void ToggleSpeed() => fast=!fast;
        void Update()
        {
            Layout();
            if (Input.GetKeyDown(KeyCode.T)) Retrain();
            if (Input.GetKeyDown(KeyCode.H)) ToggleCourse();
            if (Input.GetKeyDown(KeyCode.R)) Replay();
            if (Input.GetKeyDown(KeyCode.F)) ToggleSpeed();
            if (!Search.Done)
            {
                // 每帧最多跑两个候选，完整驾驶步完全独立于帧率。
                using (SampleCost.Auto()) { Search.Trial(); Search.Trial(); }
                if (Search.Done)
                {
                    // 冻结冠军后才首次评估保留赛道，绝不依据这两次试跑回头改冠军。
                    HoldManual=Lap.Evaluate(holdout,Driver.Manual);
                    HoldTuned=Lap.Evaluate(holdout,Search.Winner);
                    Debug.Log($"[II03 RESULTS] seed={RacingSearch.Seed} winner={Search.Winner}; train: {Search.baseline} -> {Search.Best}; holdout: {HoldManual} -> {HoldTuned}");
                    Replay(); RefreshResults();
                }
                generation=$"GEN {Search.Generation:00} / {RacingSearch.Generations:00}     {Search.Trials} / {RacingSearch.Generations*RacingSearch.Population} trials";
            }
            if (ManualLap.Done && (TunedLap==null || TunedLap.Done))
            {
                if ((rest+=Time.unscaledDeltaTime)>2) Replay();
                return;
            }
            bool aDone=ManualLap.Done, bDone=TunedLap?.Done??false;
            clock+=Mathf.Min(Time.unscaledDeltaTime,.2f)*(fast?4:1);
            while (clock>=Lap.Dt)
            {
                ManualLap.Step(); TunedLap?.Step(); clock-=Lap.Dt;
            }
            if (ManualLap.result.ticks>=nextUi || (TunedLap!=null && TunedLap.result.ticks>=nextUi) ||
                aDone!=ManualLap.Done || bDone!=(TunedLap?.Done??false))
                RefreshLive();
        }
        void RefreshLive()
        {
            nextUi=Mathf.Max(ManualLap.result.ticks,TunedLap?.result.ticks??0)+2;
            manualLive=Live(ManualLap); tunedLive=Live(TunedLap);
        }
        static string Live(Lap lap)
        {
            if (lap==null) return "Awaiting fit";
            string state=lap.Done ? (lap.result.finished?"FIN":"DNF") : lap.Braking?"BRAKE":"DRIVE";
            return $"{lap.Speed*3.6f:0} km/h   /   {state}   /   {lap.result.Seconds:F1} s";
        }
        void RefreshResults()
        {
            generation=$"GEN {Search.Generation:00} / {RacingSearch.Generations:00}     {Search.Trials} / {RacingSearch.Generations*RacingSearch.Population} trials";
            var a=OnHoldout?HoldManual:Search.baseline; var b=OnHoldout?HoldTuned:Search.Best;
            bool ready=Search.Done;
            lapA=LapTime(a); lapB=ready?LapTime(b):"--";
            outA=a.outs.ToString(); outB=ready?b.outs.ToString():"--";
            scoreA=$"{a.Score:F2} s"; scoreB=ready?$"{b.Score:F2} s":"--";
            float delta=b.Score-a.Score;
            gap=!ready?"Fitting on circuit A only":!a.finished || !b.finished?"DNF - no lap delta":
                $"Score difference     {delta:+0.00;-0.00;0.00} s";
            trackText=$"{Active.Count*Active.spacing:F0} m     /     {Active.Count} ordered gates";
            var manual=Driver.Manual;
            lookA=$"{manual.look:F2}"; cornerA=$"{manual.corner:F2}"; brakeA=$"{manual.brake:F2}";
            lookB=ready?$"{Search.Winner.look:F2}":"--"; cornerB=ready?$"{Search.Winner.corner:F2}":"--";
            brakeB=ready?$"{Search.Winner.brake:F2}":"--";
        }
        static string LapTime(LapResult r) => $"{(r.finished?"FIN":"DNF")} {r.Seconds:F2}";
        void OnPostRender()
        {
            if (!paint || !paint.SetPass(0)) return;
            Graphics.DrawMeshNow(OnHoldout?holdoutRoad:trainingRoad,Matrix4x4.identity);
            DrawCar(ManualLap,manualCar); DrawCar(TunedLap,tunedCar);
        }
        void DrawCar(Lap lap,Mesh car)
        {
            if (lap==null) return;
            Matrix4x4 pose=CircuitDrawing.Pose(lap);
            Graphics.DrawMeshNow(car,pose);
            if (lap.Braking) Graphics.DrawMeshNow(lamps,pose);
        }
        static void Fill(float x,float y,float w,float h,Color32 color)
        {
            GUI.color=color; GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture); GUI.color=Color.white;
        }
        void Label(float x,float y,float w,string value,int size,Color32 tint,bool strong=false)
        {
            GUIStyle style=strong?bold:text;
            style.fontSize=size; style.normal.textColor=tint;
            GUI.Label(new Rect(x,y,w,size+9),value,style);
        }
        void Row(int y,string field,string a,string b)
        {
            Label(781,y,142,field,14,Muted); Label(923,y,89,a,15,Gold); Label(1014,y,91,b,15,Mint);
        }
        void Telemetry(int x,string name,string live,Lap lap,Color32 color)
        {
            Fill(x,488,350,68,Plate); Fill(x,488,3,68,color);
            Label(x+14,495,150,name,13,color,true); Label(x+14,515,330,live,19,Paper,true);
            Fill(x+14,546,320,3,Rule);
            if (lap!=null) Fill(x+14,546,320*lap.result.gates/(float)Active.Count,3,color);
        }
        bool Button(int x,int w,string caption,bool enabled=true)
        {
            var r=new Rect(x,578,w,33);
            Fill(x,578,w,33,enabled && r.Contains(Event.current.mousePosition)?Rule:Plate);
            Label(x+12,583,w-16,caption,14,enabled?Paper:Muted,true);
            return enabled && GUI.Button(r,GUIContent.none,GUIStyle.none);
        }
        void OnGUI()
        {
            if (Search==null) return;
            if (text==null)
            {
                text=new GUIStyle(GUI.skin.label) { padding=new RectOffset(0,0,0,0),wordWrap=false };
                bold=new GUIStyle(text) { fontStyle=FontStyle.Bold };
            }
            Matrix4x4 old=GUI.matrix; Color tint=GUI.color;
            GUI.matrix=Matrix4x4.TRS(bounds.position,Quaternion.identity,new Vector3(scale,scale,1));
            Label(24,14,640,"FIELD NOTES     /     VOLUME II     /     EXPERIMENT 03",13,Mint,true);
            Label(23,33,700,"Racing AI   /   Parameter lab",34,Paper,true);
            Label(784,29,312,"CROSS-ENTROPY SEARCH",16,Paper,true);
            Label(784,52,312,"Fixed seed 2303     /     single-car simulation",14,Muted);
            Fill(24,86,1072,1,Rule);
            Label(24,99,450,OnHoldout?"B    SWITCHBACK   /   HOLDOUT":"A    WEST LOOP   /   TRAINING",17,Paper,true);
            Label(450,103,299,trackText,14,Muted);
            Telemetry(24,"01   MANUAL",manualLive,ManualLap,Gold);
            Telemetry(386,"02   LEARNED",tunedLive,TunedLap,Mint);
            Fill(761,99,335,457,Plate);
            Label(781,113,300,"01    LAP REPORT",13,Muted,true);
            Label(781,137,300,OnHoldout?"Unseen circuit":"Training circuit",25,Paper,true);
            Row(182,"SAME START","MANUAL","LEARNED");
            Fill(781,209,294,1,Rule);
            Row(220,"Lap time (s)",lapA,lapB); Row(250,"Off-track resets",outA,outB); Row(280,"Penalized time",scoreA,scoreB);
            Label(781,316,300,gap,16,Paper,true);
            Fill(781,353,294,1,Rule);
            Label(781,368,300,"02    DRIVER PARAMETERS",13,Muted,true);
            Row(399,"Lookahead (m)",lookA,lookB);
            Row(427,"Corner (m/s²)",cornerA,cornerB);
            Row(455,"Brake fraction",brakeA,brakeB);
            Label(781,496,300,generation,14,Paper,true);
            Fill(781,526,294,4,Rule); Fill(781,526,294*Search.Trials/(float)(RacingSearch.Generations*RacingSearch.Population),4,Mint);
            Fill(24,566,1072,1,Rule);
            if (Button(24,163,"[T]   Refit seed")) Retrain();
            if (Button(196,191,OnHoldout?"[H]   Training circuit":"[H]   Holdout circuit",Search.Done)) ToggleCourse();
            if (Button(396,147,"[R]   Replay")) Replay();
            if (Button(552,151,fast?"[F]   Speed: 4x":"[F]   Speed: 1x")) ToggleSpeed();
            Label(762,584,335,"Rule: +2.5 s per reset   /   60 s timeout",15,Muted);
            GUI.matrix=old; GUI.color=tint;
        }
    }
}
