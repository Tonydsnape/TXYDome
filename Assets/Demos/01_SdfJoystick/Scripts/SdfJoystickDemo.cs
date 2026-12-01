using UnityEngine;

namespace TXYDome.SdfJoystick
{
    [RequireComponent(typeof(Camera), typeof(SdfJoystickView))]
    public sealed class SdfJoystickDemo : MonoBehaviour
    {
        [Header("Map / world units")]
        [SerializeField] Rect arena;
        [SerializeField] Rect straightWall, cornerPost, cornerShelf, thinWall;
        [SerializeField, Min(0.01f)] float radius = 0.28f;
        [SerializeField, Min(0.01f)] float speed = 3.8f;
        [SerializeField, Min(1f)] float boost = 5f;

        public Rect Arena => arena;
        public float Radius => radius;
        public Vector2 Position { get; private set; }
        public SdfMotion.Sample Contact { get; private set; }
        public Rect[] Walls { get; private set; }
        public int Station { get; private set; }
        public Vector2 Stick { get; private set; }

        SdfJoystickView display;
        const int NoPointer = -2, MousePointer = -1;
        int pointer = NoPointer;

        public Rect[] CreateWalls()
        {
            // 外框也用普通矩形，边界、障碍与画面由同一组数据驱动。
            const float edge = 0.16f;
            return new[] { straightWall, cornerPost, cornerShelf, thinWall,
                new Rect(arena.xMin, arena.yMin, edge, arena.height),
                new Rect(arena.xMax - edge, arena.yMin, edge, arena.height),
                new Rect(arena.xMin, arena.yMin, arena.width, edge),
                new Rect(arena.xMin, arena.yMax - edge, arena.width, edge) };
        }

        public Vector2 StartAt(int station)
        {
            if (station == 1) return new Vector2(cornerPost.xMax + 1.4f, cornerShelf.yMax + 1.4f);
            if (station == 2) return new Vector2(thinWall.xMin - 1.55f, thinWall.center.y - 0.8f);
            return new Vector2(straightWall.xMin - 1.6f, straightWall.center.y - 0.75f);
        }

        void Awake()
        {
            display = GetComponent<SdfJoystickView>();
            Walls = CreateWalls();
            ResetTo(0);
        }

        void ResetTo(int station)
        {
            Station = station;
            Position = StartAt(station);
            Contact = SdfMotion.Nearest(Position, radius, Walls);
            Release();
        }

        void Release()
        {
            pointer = NoPointer;
            Stick = Vector2.zero;
        }

        void OnDisable() => Release();
        void OnApplicationFocus(bool focused) { if (!focused) Release(); }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) ResetTo(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) ResetTo(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) ResetTo(2);
            if (Input.GetKeyDown(KeyCode.R)) ResetTo(Station);
            ReadPointer();

            Vector2 keys = new Vector2(
                Axis(KeyCode.D, KeyCode.RightArrow, KeyCode.A, KeyCode.LeftArrow),
                Axis(KeyCode.W, KeyCode.UpArrow, KeyCode.S, KeyCode.DownArrow));
            // 单位圆钳制防止斜走变快，同时保留摇杆轻推时的模拟量。
            Vector2 input = Vector2.ClampMagnitude(keys + Stick, 1f);
            if (input == Vector2.zero) return;
            float multiplier = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? boost : 1f;
            Position = SdfMotion.Move(Position, input * (speed * multiplier * Time.deltaTime), radius, Walls);
            Contact = SdfMotion.Nearest(Position, radius, Walls);
        }

        static int Axis(KeyCode plus, KeyCode plusAlt, KeyCode minus, KeyCode minusAlt)
        {
            return (Input.GetKey(plus) || Input.GetKey(plusAlt) ? 1 : 0)
                 - (Input.GetKey(minus) || Input.GetKey(minusAlt) ? 1 : 0);
        }

        void ReadPointer()
        {
            if (Input.touchCount > 0)
            {
                bool ownerPresent = false;
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    HandlePointer(touch.fingerId, touch.position, touch.phase == TouchPhase.Began,
                        touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled);
                    ownerPresent |= pointer == touch.fingerId;
                }
                if (!ownerPresent) Release();
                return; // 避免同一次触摸再被 Unity 模拟成鼠标输入。
            }
            if (pointer >= 0) Release();
            HandlePointer(MousePointer, Input.mousePosition, Input.GetMouseButtonDown(0), !Input.GetMouseButton(0));
        }

        void HandlePointer(int id, Vector2 screenPoint, bool began, bool ended)
        {
            Vector2 p = display.ToPanel(screenPoint);
            if (began && pointer == NoPointer)
            {
                for (int i = 0; i < 3; i++)
                    if (display.StationButton(i).Contains(p)) { ResetTo(i); return; }
                if (Vector2.Distance(p, display.PadCenter) <= SdfJoystickView.PadRadius)
                    pointer = id;
            }
            if (pointer != id) return;
            if (ended) { Release(); return; }
            Vector2 offset = (p - display.PadCenter) / SdfJoystickView.PadRadius;
            offset.y = -offset.y; // GUI 的 Y 向下，地图的 Y 向上。
            Stick = Vector2.ClampMagnitude(offset, 1f);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.22f, 0.72f, 0.82f);
            foreach (Rect wall in CreateWalls()) Gizmos.DrawWireCube(wall.center, wall.size);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(Application.isPlaying ? Position : StartAt(0), radius);
        }
    }
}
