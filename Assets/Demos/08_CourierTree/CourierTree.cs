using System;
using System.Collections.Generic;

namespace TXYDome.Courier
{
    public enum Result { Unvisited, Failure, Running, Success }
    public enum Kind { Priority, Sequence, Condition, Action }

    [Serializable]
    public struct NodeSpec
    {
        public Kind kind;
        public string name;
        public int children;
    }

    // 黑板记录游戏事实，不记录“下一条分支”。抢占配送时包裹仍在车上；
    // 恢复时从车的真实位置继续，而不是从动作第一次进入的位置重播。
    public sealed class CourierState
    {
        public int Position { get; private set; } = 3;
        public int Battery { get; private set; } = 80;
        public int Delivered { get; private set; }
        public bool Parcel { get; set; }
        public bool Returning { get; private set; }
        int patrolTarget = 7;

        public void LowBattery() { Battery = 15; Returning = true; }
        Result Travel(int target)
        {
            if (Position != target)
            {
                Position += Math.Sign(target - Position);
                Battery = Math.Max(0, Battery - 1);
                if (Battery <= 15) Returning = true;
            }
            return Position == target ? Result.Success : Result.Running;
        }
        public Result Dock() => Travel(0);
        public Result Charge()
        {
            Battery = Math.Min(100, Battery + 25);
            Returning = Battery < 100;
            return Returning ? Result.Running : Result.Success;
        }
        public Result Deliver()
        {
            var result = Travel(10);
            if (result == Result.Success) { Parcel = false; Delivered++; }
            return result;
        }
        public Result Patrol()
        {
            var result = Travel(patrolTarget);
            if (result == Result.Success) patrolTarget = patrolTarget == 7 ? 2 : 7;
            return result;
        }
    }

    public sealed class CourierTree
    {
        // 小型元信息表：条件只能返回 bool，动作必须返回执行状态。字符串仅在装载树时解析。
        static readonly Dictionary<string, Func<CourierState, bool>> Conditions = new Dictionary<string, Func<CourierState, bool>> {
            { "NeedsCharge", s => s.Returning }, { "HasParcel", s => s.Parcel }
        };
        static readonly Dictionary<string, Func<CourierState, Result>> Actions = new Dictionary<string, Func<CourierState, Result>> {
            { "GoToDock", s => s.Dock() }, { "Charge", s => s.Charge() },
            { "Deliver", s => s.Deliver() }, { "Patrol", s => s.Patrol() }
        };
        sealed class Node
        {
            public NodeSpec Spec;
            public int Depth, End;
            public Func<CourierState, Result> Evaluate;
            public Result Last;
        }
        readonly Node[] nodes;
        public CourierState State { get; } = new CourierState();
        public int Count => nodes.Length;
        public int Ticks { get; private set; }
        public int Active { get; private set; } = -1;
        public Result Status(int i) => nodes[i].Last;
        public NodeSpec Spec(int i) => nodes[i].Spec;
        public int Depth(int i) => nodes[i].Depth;

        public CourierTree(NodeSpec[] specs)
        {
            if (specs == null || specs.Length == 0) throw new ArgumentException("Empty tree");
            nodes = new Node[specs.Length];
            int cursor = 0;
            Bind(specs, ref cursor, 0);
            if (cursor != nodes.Length) throw new ArgumentException("Unattached nodes in tree");
        }
        void Bind(NodeSpec[] specs, ref int index, int depth)
        {
            if (index >= specs.Length) throw new ArgumentException("Missing child in tree");
            var node = nodes[index] = new Node { Spec = specs[index], Depth = depth };
            index++;
            var spec = node.Spec;
            switch (spec.kind)
            {
                case Kind.Priority:
                case Kind.Sequence:
                    if (spec.children < 1) throw new ArgumentException("Empty composite: " + spec.name);
                    for (int i = 0; i < spec.children; i++) Bind(specs, ref index, depth + 1);
                    break;
                case Kind.Condition:
                    if (!Conditions.TryGetValue(spec.name, out var predicate)) throw new ArgumentException("Unknown condition: " + spec.name);
                    node.Evaluate = s => predicate(s) ? Result.Success : Result.Failure;
                    break;
                case Kind.Action:
                    if (!Actions.TryGetValue(spec.name, out node.Evaluate)) throw new ArgumentException("Unknown action: " + spec.name);
                    break;
                default: throw new ArgumentException("Unknown node kind: " + spec.kind);
            }
            if (node.Evaluate != null && spec.children != 0) throw new ArgumentException("Leaf has children: " + spec.name);
            node.End = index;
        }
        public Result Tick()
        {
            for (int i = 0; i < Count; i++) nodes[i].Last = Result.Unvisited;
            Ticks++; Active = -1;
            return Visit(0);
        }
        Result Visit(int i)
        {
            Node node = nodes[i];
            if (node.Evaluate != null)
            {
                if (node.Spec.kind == Kind.Action) Active = i;
                return node.Last = node.Evaluate(State);
            }
            // 反应式组合节点每 tick 从头检查。Priority 只在失败时继续；
            // Sequence 只在成功时继续；Running 立即向上传递，不执行后续兄弟。
            Result advance = node.Spec.kind == Kind.Priority ? Result.Failure : Result.Success;
            for (int child = i + 1; child < node.End; child = nodes[child].End)
            {
                Result result = Visit(child);
                if (result != advance) return node.Last = result;
            }
            return node.Last = advance;
        }
    }
}
