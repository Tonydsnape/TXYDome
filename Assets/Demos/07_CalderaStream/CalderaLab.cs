using TXYDome.GraphicsLab;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TXYDome.Caldera
{
    [RequireComponent(typeof(Camera))]
    public sealed class CalderaLab : MonoBehaviour
    {
        [SerializeField] TextAsset packet;
        [SerializeField] Shader exhibitShader;
        [SerializeField, Min(1)] int bytesPerSecond = 1200;
        readonly ExhibitHud hud = new ExhibitHud();
        public TextAsset Packet => packet;
        public CalderaStream Receiver { get; private set; }
        public Mesh Surface { get; private set; }
        byte[] sender;
        GameObject model;
        Material surfaceColor;
        Camera lens;
        bool paused;
        double credit, lastTick;
        float angle = 27;
        int speed = 1;

        void Awake()
        {
            lens = GetComponent<Camera>();
            sender = packet.bytes; // 本地发送端；接收端不持有 TextAsset，不调用地形生成函数。
            model = new GameObject("Caldera / receiving mesh");
            SceneManager.MoveGameObjectToScene(model,gameObject.scene);
            Surface = new Mesh { name = "Received surface" };
            Surface.MarkDynamic();
            model.AddComponent<MeshFilter>().sharedMesh = Surface;
            surfaceColor = new Material(exhibitShader) { color = new Color32(38,150,155,255) };
            surfaceColor.SetColor("_HighColor",new Color32(248,191,107,255));
            surfaceColor.SetFloat("_Relief",.43f);
            model.AddComponent<MeshRenderer>().sharedMaterial = surfaceColor;
            Restart();
            Frame();
        }

        public void Restart()
        {
            Receiver = new CalderaStream(Surface);
            paused = false; credit = 0;
            lastTick = Time.realtimeSinceStartupAsDouble;
        }
        void Deliver(int count)
        {
            int n = Mathf.Min(count,sender.Length-Receiver.Received);
            Receiver.Push(sender,Receiver.Received,n);
            if (Receiver.Received == sender.Length) Receiver.Finish();
        }
        public void Step()
        {
            paused = true;
            if (Receiver.Complete) return;
            if (Receiver.Stages == 0) Deliver(Receiver.BytesNeeded);
            Deliver(Receiver.BytesNeeded);
        }
        void ChangeSpeed() => speed = speed == 4 ? 1 : speed*2;
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.R)) Restart();
            if (Input.GetKeyDown(KeyCode.Space)) paused = !paused;
            if (Input.GetKeyDown(KeyCode.N)) Step();
            if (Input.GetKeyDown(KeyCode.B)) ChangeSpeed();
            if (Input.GetKey(KeyCode.LeftArrow)) angle -= 48*Time.unscaledDeltaTime;
            if (Input.GetKey(KeyCode.RightArrow)) angle += 48*Time.unscaledDeltaTime;
            Frame();
            // 重播可能发生在一帧中途；不把重播之前的那部分帧间隔算作新流预算。
            double now = Time.realtimeSinceStartupAsDouble, dt = now-lastTick;
            lastTick = now;
            if (!paused && !Receiver.Complete)
            {
                credit += bytesPerSecond*speed*dt;
                int n = (int)System.Math.Min(credit,sender.Length-Receiver.Received);
                credit -= n;
                Deliver(n);
            }
        }
        void Frame()
        {
            var aim = Vector3.up*.48f;
            transform.position = aim + Quaternion.Euler(0,angle,0)*new Vector3(0,8,-11);
            transform.LookAt(aim);
            lens.orthographicSize = Mathf.Max(5.05f,6f/lens.aspect);
        }
        void OnGUI()
        {
            string status = Receiver.Complete ? "COMPLETE" : paused ? "PAUSED" : "RECEIVING";
            hud.Begin("07   /   STREAMING GEOMETRY","Caldera  /  incoming relief",status);
            hud.Stats($"Bytes in   {Receiver.Received:N0} / {sender.Length:N0}       Visible stage   {Receiver.Stage} / {Receiver.Stages}       Link   {speed*bytesPerSecond:N0} B/s",
                $"Committed   {Receiver.CommittedBytes:N0} B    |    {Surface.vertexCount:N0} verts  /  {2*Receiver.Cells*Receiver.Cells:N0} tris    |    Float3 soup : packet   {6*12*Receiver.FinalCells*Receiver.FinalCells:N0} : {sender.Length:N0} B");
            if (hud.Button(18,144,"Space   /   Pause")) paused = !paused;
            if (hud.Button(169,152,"N   /   Next block")) Step();
            if (hud.Button(328,140,"R   /   Replay")) Restart();
            if (hud.Button(475,140,$"B   /   Rate  {speed}x")) ChangeSpeed();
            if (hud.Button(622,162,"Orbit   /   arrows")) angle += 30;
            hud.End();
        }
        void OnDestroy() { Destroy(model); Destroy(Surface); Destroy(surfaceColor); }
    }
}
