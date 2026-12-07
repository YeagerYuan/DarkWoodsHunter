using UnityEngine;

namespace DarkWoods
{
    [AddComponentMenu("DarkWoods/滑铲表面")]
    public class SlideSurface : MonoBehaviour
    {
        [Min(.1f)] public float 下滑速度 = 9;
        [Min(0)] public float 横移速度 = 3.5f;
        [Tooltip("水平面或坡度极小时，使用这个局部方向。")]
        public Vector3 平面滑行方向 = Vector3.forward;
        public Vector3 Velocity(Vector3 normal, float lateral, Vector3 playerRight)
        {
            Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, normal);
            if (downhill.sqrMagnitude < .0025f)
                downhill = Vector3.ProjectOnPlane(transform.TransformDirection(平面滑行方向), normal);
            if (downhill.sqrMagnitude < .0001f) downhill = Vector3.ProjectOnPlane(transform.forward, normal);
            downhill.Normalize();
            var side = Vector3.Cross(normal, downhill).normalized;
            if (Vector3.Dot(side, playerRight) < 0) side = -side;
            return downhill * 下滑速度 + side * (lateral * 横移速度);
        }
    }
}
