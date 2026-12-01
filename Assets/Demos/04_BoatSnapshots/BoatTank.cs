using System;
using System.Collections.Generic;
using UnityEngine;

namespace TXYDome.BoatSnapshots
{
    public struct BoatPose
    {
        public Vector3 Center;
        public float Heading, Pitch; // 航向用度，物理纵摇用弧度。
        public Vector3 Forward => new Vector3(Mathf.Sin(Heading*Mathf.Deg2Rad), 0, Mathf.Cos(Heading*Mathf.Deg2Rad));

        public static BoatPose Between(BoatPose a, BoatPose b, float t) => new BoatPose {
            Center = Vector3.Lerp(a.Center, b.Center, t), Heading = Mathf.LerpAngle(a.Heading, b.Heading, t),
            Pitch = Mathf.Lerp(a.Pitch, b.Pitch, t)
        };
    }

    public sealed class BoatTank
    {
        public const float Dt = .02f, HalfLength = 1.5f, KeelDepth = .5f;
        public const float RestHeight = KeelDepth - 9.81f / (2 * 18f);
        readonly float wave;
        readonly int interval, latency;
        struct Packet { public int Tick; public BoatPose Pose; }
        readonly Queue<Packet> inFlight;
        readonly BoatPose[] truth;
        Packet older, newer;
        BoatPose boat;
        float rise, trimRate, surge, yawRate;
        public int Tick { get; private set; }
        public int DisplayLag => latency + interval;
        public int LatestReceivedTick => newer.Tick;
        public BoatPose Authority => boat;
        public BoatPose Replica { get; private set; }
        public float InterpolationError { get; private set; }
        public float CurrentGap => Vector3.Distance(boat.Center, Replica.Center);

        public BoatTank(float wave, int interval, int latency)
        {
            if (interval < 1 || latency < 0 || wave < 0) throw new ArgumentOutOfRangeException("Invalid tank settings.");
            this.wave = wave; this.interval = interval; this.latency = latency;
            inFlight = new Queue<Packet>(latency / interval + 2);
            truth = new BoatPose[DisplayLag + 1];
            boat.Center.y = .95f;
            truth[0] = Replica = older.Pose = newer.Pose = boat;
        }

        public float Water(Vector3 p, float time) => wave * Mathf.Sin(.48f*p.z + .31f*p.x - 1.6f*time);

        float Lift(float arm, float time)
        {
            float lever = arm * Mathf.Cos(boat.Pitch);
            Vector3 p = boat.Center + boat.Forward * lever;
            float keel = p.y + arm * Mathf.Sin(boat.Pitch) - KeelDepth;
            float depth = Water(p, time) - keel;
            // 悬空的探针不能把船“吸”回水里；入水后弹簧近似排水体积，阻尼抑制弹跳。
            return depth <= 0 ? 0 : Mathf.Max(0, 18f*depth - 2.8f*(rise + lever*trimRate));
        }

        public void Step(float throttle, float rudder)
        {
            float time = Tick * Dt;
            float bow = Lift(HalfLength, time), stern = Lift(-HalfLength, time);
            // 用单位质量和单位化惯量：两力之和托起重心，两力之差通过力臂产生纵摇。
            rise += (bow + stern - 9.81f) * Dt;
            trimRate += ((bow-stern)*HalfLength*Mathf.Cos(boat.Pitch)/1.8f - .8f*trimRate) * Dt;
            surge += (4f*Mathf.Clamp(throttle, -1, 1) - .85f*surge) * Dt;
            // 舵效随有符号前进速度变化：停船原地打舵无效，倒车时方向反转。
            yawRate += (22f*Mathf.Clamp(rudder, -1, 1)*surge - 2f*yawRate) * Dt;
            boat.Heading = Mathf.Repeat(boat.Heading + yawRate*Dt, 360f);
            boat.Pitch += trimRate * Dt;
            boat.Center += (boat.Forward*surge + Vector3.up*rise) * Dt;
            Tick++;

            if (Tick % interval == 0) inFlight.Enqueue(new Packet { Tick = Tick, Pose = boat });
            while (inFlight.Count > 0 && inFlight.Peek().Tick + latency <= Tick)
            {
                older = newer; newer = inFlight.Dequeue();
            }
            // 播放时间再落后一个发包间隔，才能用两份已经抵达的快照夹住它，而不做外推。
            int displayTick = Mathf.Max(0, Tick - DisplayLag);
            float fraction = newer.Tick == older.Tick ? 0 : (float)(displayTick - older.Tick) / (newer.Tick - older.Tick);
            Replica = BoatPose.Between(older.Pose, newer.Pose, fraction);
            // 真值环仅用于仪表：先独立算出副本，再与相同历史时刻对照，不能拿它来驱动副本。
            truth[Tick % truth.Length] = boat;
            InterpolationError = Vector3.Distance(Replica.Center, truth[displayTick % truth.Length].Center);
        }
    }
}
