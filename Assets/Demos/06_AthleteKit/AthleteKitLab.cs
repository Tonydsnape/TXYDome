using TXYDome.GraphicsLab;
using UnityEngine;

namespace TXYDome.AthleteKit
{
    [RequireComponent(typeof(Camera))]
    public sealed class AthleteKitLab : MonoBehaviour
    {
        [SerializeField] Shader exhibitShader;
        public Shader ExhibitShader => exhibitShader;
        public AthleteRoster Private { get; private set; }
        public AthleteRoster Shared { get; private set; }
        readonly ExhibitHud hud = new ExhibitHud();
        Camera lens;
        string counts, payload;
        int focus = -1;
        bool shared;
        float yaw;

        void Awake()
        {
            lens = GetComponent<Camera>();
            Private = new AthleteRoster(gameObject.scene,exhibitShader,false);
            Shared = new AthleteRoster(gameObject.scene,exhibitShader,true);
            var a = Private.Measure(); var b = Shared.Measure();
            counts = $"Private  /  pooled       Meshes   {a.Meshes}  :  {b.Meshes}       Materials   {a.Materials}  :  {b.Materials}       Parts   {a.Parts}  :  {b.Parts}";
            payload = $"Unique geometry   {a.Bytes:N0}  :  {b.Bytes:N0} B      |      {100*(1.0-b.Bytes/(double)a.Bytes):F1}% less payload      |      {b.Triangles:N0} triangles in either lineup";
            ShowShared(true);
            Frame();
        }

        public void ShowShared(bool value)
        {
            shared = value;
            Private.Root.SetActive(!value);
            Shared.Root.SetActive(value);
        }
        void Next()
        {
            if (++focus == AthleteRoster.Count) focus = -1;
            for (int i = 0; i < AthleteRoster.Count; i++)
            {
                Private.Root.transform.GetChild(i).gameObject.SetActive(focus < 0 || focus == i);
                Shared.Root.transform.GetChild(i).gameObject.SetActive(focus < 0 || focus == i);
            }
        }
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Space)) ShowShared(!shared);
            if (Input.GetKeyDown(KeyCode.F)) Next();
            if (Input.GetKey(KeyCode.LeftArrow)) yaw -= 80*Time.deltaTime;
            if (Input.GetKey(KeyCode.RightArrow)) yaw += 80*Time.deltaTime;
            Frame();
        }
        void Frame()
        {
            // 旋转两套对应的球员而不是整排：切 A/B 时连后脑与侧面的姿态也完全对齐。
            if (yaw != previousYaw)
            {
                var q = Quaternion.Euler(0,yaw,0);
                for (int i = 0; i < AthleteRoster.Count; i++)
                    Private.Root.transform.GetChild(i).localRotation = Shared.Root.transform.GetChild(i).localRotation = q;
                previousYaw = yaw;
            }
            float x = focus < 0 ? 0 : AthleteRoster.Lane(focus);
            lens.orthographicSize = Mathf.Max(focus < 0 ? 1.98f : 1.66f, (focus < 0 ? 3.12f : .52f)/lens.aspect);
            var aim = new Vector3(x,1.05f,0);
            transform.position = aim + new Vector3(0,.85f,-9);
            transform.LookAt(aim);
        }
        float previousYaw;
        void OnGUI()
        {
            hud.Begin("06   /   ASSET SHARING","Matchday  /  kit room",shared ? "B    SHARED POOL" : "A    PRIVATE KITS");
            hud.Stats(counts,payload);
            if (hud.Button(18,185,"Space   /   Switch A : B")) ShowShared(!shared);
            if (hud.Button(214,192,focus < 0 ? "F   /   Inspect athlete" : $"F   /   Athlete {focus+1} of 6")) Next();
            if (hud.Button(418,184,"Turn 30 deg   /   arrows")) yaw += 30;
            hud.End();
        }
        void OnDestroy() { Private?.Dispose(); Shared?.Dispose(); }
    }
}
