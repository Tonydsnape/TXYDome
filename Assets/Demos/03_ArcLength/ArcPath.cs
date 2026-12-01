using System;
using UnityEngine;

namespace TXYDome.ArcLength
{
    public sealed class ArcPath
    {
        readonly Vector2[] controls;
        readonly float[] distances;
        readonly int segments;
        public float Length => distances[distances.Length - 1];
        public float JoinDistance(int joint) => distances[joint * (distances.Length - 1) / segments];

        public ArcPath(Vector2[] controls, int samplesPerSegment)
        {
            if (controls == null || controls.Length < 4 || (controls.Length - 1) % 3 != 0 || samplesPerSegment < 2)
                throw new ArgumentException("Expected 3n+1 Bezier controls and at least two intervals per segment.");
            this.controls = (Vector2[])controls.Clone();
            segments = (controls.Length - 1) / 3;
            distances = new float[segments * samplesPerSegment + 1];
            Vector2 previous = controls[0];
            for (int i = 1; i < distances.Length; i++)
            {
                Vector2 next = AtParameter((float)i / (distances.Length - 1));
                // 不在接缝清零：同一张单调表可以直接查穿过两段的行程。
                distances[i] = distances[i - 1] + Vector2.Distance(previous, next);
                previous = next;
            }
        }

        public Vector2 AtParameter(float u)
        {
            float scaled = Mathf.Clamp01(u) * segments;
            int segment = Mathf.Min((int)scaled, segments - 1), i = 3 * segment;
            float t = scaled - segment, a = 1 - t;
            return a*a*a * controls[i] + 3*a*a*t * controls[i+1] + 3*a*t*t * controls[i+2] + t*t*t * controls[i+3];
        }

        public Vector2 AtDistance(float meters)
        {
            if (meters <= 0) return controls[0];
            if (meters >= Length) return controls[controls.Length - 1];
            // 找到第一项 >= 目标路程。左邻项严格小于目标，重复采样点也不会导致除零。
            int lo = 0, hi = distances.Length - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (distances[mid] < meters) lo = mid;
                else hi = mid;
            }
            float u = (lo + (meters - distances[lo]) / (distances[hi] - distances[lo])) / (distances.Length - 1);
            return AtParameter(u); // 用原曲线求位置，而不是沿采样折线切弯。
        }
    }
}
