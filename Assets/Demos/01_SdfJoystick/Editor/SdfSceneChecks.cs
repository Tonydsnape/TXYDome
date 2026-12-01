using System;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TXYDome.SdfJoystick.Editor
{
    public static class SdfSceneChecks
    {
        const string ScenePath = "Assets/Demos/01_SdfJoystick/SdfJoystick.unity";
        const float Error = 0.00005f;

        [MenuItem("Demo Lab/01 SDF/Run scene checks")]
        public static void Run()
        {
            // 加载真实场景的序列化地图，避免测试中另写一张“恰好能通过”的地图。
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                SdfJoystickDemo demo = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                    if (root.TryGetComponent(out demo)) break;
                Check(demo && demo.enabled && demo.GetComponent<SdfJoystickView>().enabled && demo.GetComponent<Camera>().enabled, "scene wiring");
                Verify(demo);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        static void Verify(SdfJoystickDemo demo)
        {
            Rect[] walls = demo.CreateWalls();
            float radius = demo.Radius, min = float.PositiveInfinity;
            Rect flat = walls[0], post = walls[1], shelf = walls[2], thin = walls[3];
            SdfMotion.Sample corner = SdfMotion.Box(flat.max + new Vector2(0.3f, 0.4f), flat);
            Check(SdfMotion.Box(flat.center, flat).Distance < 0f && Mathf.Abs(corner.Distance - 0.5f) < Error
                && Vector2.Distance(corner.Normal, new Vector2(0.6f, 0.8f)) < Error, "SDF sign / corner gradient");
            Check(Mathf.Abs(SdfMotion.Nearest(flat.max + Vector2.right, radius, new[] { flat }).Distance - (1f - radius)) < Error, "subtract radius");

            Vector2 Step(Vector2 p, Vector2 delta)
            {
                Vector2 next = SdfMotion.Move(p, delta, radius, walls);
                float clearance = SdfMotion.Nearest(next, radius, walls).Distance;
                Check(clearance >= -Error, "penetration: " + clearance);
                min = Mathf.Min(min, clearance);
                return next;
            }

            Vector2 start = demo.StartAt(0), p = start;
            for (int i = 0; i < 180; i++)
            {
                p = Step(p, Vector2.right * 0.06f);
                Check(p.x <= flat.xMin - radius + Error, "crossed straight wall");
            }
            Check(Mathf.Abs(p.x - (flat.xMin - radius - SdfMotion.Skin)) < Error && Mathf.Abs(p.y - start.y) < Error, "straight stop");
            float stop = p.x;
            float y = p.y;
            for (int i = 0; i < 60; i++) p = Step(p, new Vector2(0.02f, 0.02f));
            float slide = p.y - y;
            Check(Mathf.Abs(slide - 1.2f) < Error && Mathf.Abs(p.x - stop) < Error, "slide distance");

            p = demo.StartAt(1);
            Vector2 push = new Vector2(-0.04f, -0.04f);
            for (int i = 0; i < 60; i++) p = Step(p, push);
            Check(Mathf.Abs(p.x - post.xMax - radius - SdfMotion.Skin) < Error
                && Mathf.Abs(p.y - shelf.yMax - radius - SdfMotion.Skin) < Error, "both corner contacts reached");
            Vector2 parked = p;
            float hold = 0f, release = 0f;
            for (int i = 0; i < 600; i++) { p = Step(p, push); hold = Mathf.Max(hold, Vector2.Distance(p, parked)); }
            for (int i = 0; i < 180; i++) { p = Step(p, Vector2.zero); release = Mathf.Max(release, Vector2.Distance(p, parked)); }
            Check(hold < Error && release < Error, "corner hold / release drift");

            // 净空为正不能证明没穿墙：如果一步完全越墙，对侧的净空也为正。还要逐步断言侧别。
            p = demo.StartAt(2);
            const float burst = 3.8f;
            Check(p.x + burst > thin.xMax + radius && p.y > thin.yMin && p.y < thin.yMax, "burst must span the wall");
            for (int i = 0; i < 30; i++)
            {
                p = Step(p, burst * Vector2.right);
                Check(p.x <= thin.xMin - radius + Error, "tunneled through thin wall");
            }
            Check(Mathf.Abs(p.x - (thin.xMin - radius - SdfMotion.Skin)) < Error, "thin wall reached");
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[SDF CHECK] PASS | straightX={0:F4} | slide={1:F4} | holdDrift={2:F6} | releaseDrift={3:F6} | thinX={4:F4} (left) | minGap={5:F6}",
                stop, slide, hold, release, p.x, min));
        }

        static void Check(bool success, string reason)
        {
            if (!success) throw new InvalidOperationException("[SDF CHECK] FAIL: " + reason);
        }
    }
}
