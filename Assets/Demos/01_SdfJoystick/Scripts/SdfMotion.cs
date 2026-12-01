using UnityEngine;

namespace TXYDome.SdfJoystick
{
    /// <summary>二维圆对静态轴对齐矩形。不使用 Collider，也不读取帧时间或输入。</summary>
    public static class SdfMotion
    {
        // 留一层极薄的空气，避免浮点舍入让相邻两帧在“穿入/推出”之间切换。
        public const float Skin = 0.001f;
        const float ContactTolerance = 0.00001f;
        const float MotionTolerance = 0.000001f;
        const int MaxIterations = 24;

        public readonly struct Sample
        {
            public readonly float Distance;
            public readonly Vector2 Normal;

            public Sample(float distance, Vector2 normal)
            {
                Distance = distance;
                Normal = normal;
            }
        }

        public static Sample Box(Vector2 point, Rect wall)
        {
            Vector2 local = point - wall.center;
            Vector2 q = new Vector2(Mathf.Abs(local.x), Mathf.Abs(local.y)) - wall.size * 0.5f;
            Vector2 sign = new Vector2(Mathf.Sign(local.x), Mathf.Sign(local.y));
            Vector2 outside = Vector2.Max(q, Vector2.zero);
            float length = outside.magnitude;

            // 墙外：超出一个轴是到面的距离，同时超出两个轴是到角点的欧氏距离。
            // 墙内：q 的两个分量都不大于 0，较大的分量就是到最近面的负距离。
            if (length > 0f)
                return new Sample(length, Vector2.Scale(outside / length, sign));

            // 中轴或角点的法线不唯一。平局固定选 X，不随机换面。
            return q.x >= q.y
                ? new Sample(q.x, new Vector2(sign.x, 0f))
                : new Sample(q.y, new Vector2(0f, sign.y));
        }

        public static Sample Nearest(Vector2 center, float radius, Rect[] walls)
        {
            Sample best = new Sample(float.PositiveInfinity, Vector2.zero);
            foreach (Rect wall in walls)
            {
                Sample point = Box(center, wall);
                // SDF 测的是圆心；减去半径才是角色表面到墙的净空。
                float clearance = point.Distance - radius;
                if (clearance < best.Distance)
                    best = new Sample(clearance, point.Normal);
            }
            return best;
        }

        /// <summary>从合法起点扫过整段位移。预算耗尽时舍弃余量，绝不盲走最后一步。</summary>
        public static Vector2 Move(Vector2 center, Vector2 remaining, float radius, Rect[] walls)
        {
            for (int pass = 0; pass < MaxIterations && remaining.sqrMagnitude > MotionTolerance * MotionTolerance; pass++)
            {
                foreach (Rect wall in walls)
                {
                    Sample s = Box(center, wall);
                    float inward = Vector2.Dot(remaining, s.Normal);
                    // 法线朝外，点积为负才向墙内走。只消去法向分量，保留沿墙的切向分量。
                    // 检查所有接触面，而非只取最近面，否则 L 形内角可能在两面间抖动。
                    if (s.Distance - radius <= Skin + ContactTolerance && inward < 0f)
                        remaining -= inward * s.Normal;
                }

                float fraction = 1f;
                foreach (Rect wall in walls)
                {
                    Sample s = Box(center, wall);
                    float closing = -Vector2.Dot(remaining, s.Normal);
                    float clearance = s.Distance - radius;
                    // 投影后的浮点余差可能仍微微向内；只有真实净空足以吃掉它时才视作平行。
                    if (closing <= 0f || (closing <= MotionTolerance && closing <= clearance))
                        continue;

                    // 把矩形向外扩半径，得到一个凸的圆角矩形。最近点的切平面把它和圆心分开：
                    // 本次位移在法线方向最多走“净空 - Skin”。即使终点在薄墙另一侧也不会跳过它。
                    // 对圆角而言切平面可能过早挡住我们；走到该处重新采样，而不是把它当作真的接触。
                    float free = Mathf.Max(0f, clearance - Skin);
                    fraction = Mathf.Min(fraction, free / closing);
                }
                center += fraction * remaining;
                if (fraction >= 1f)
                    break;
                remaining *= 1f - fraction;
            }
            return center;
        }
    }
}
