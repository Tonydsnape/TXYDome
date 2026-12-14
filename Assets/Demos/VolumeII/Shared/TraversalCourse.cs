using UnityEngine;

namespace TXYDome.VolumeII
{
    // 路标只定义从哪里开始实验，不能告诉探测器该处是什么动作或查询结果。
    public sealed class TraversalCourse : MonoBehaviour
    {
        public Transform[] laneStarts;
        public Transform walkStart, walkEnd;
        public GameObject removableObstacle;

        // 场地实体使用 Default 层；机甲、探针、标记均在 Ignore Raycast 层。
        public const int Solid = 1 << 0;
        public const QueryTriggerInteraction Triggers = QueryTriggerInteraction.Ignore;

        public static bool Ground(Vector3 near, out RaycastHit hit)
        {
            return Physics.Raycast(near + Vector3.up * 4f, Vector3.down, out hit, 8f, Solid, Triggers);
        }
    }
}
