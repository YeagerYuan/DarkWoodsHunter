using UnityEngine;

namespace DarkWoods
{
    [AddComponentMenu("DarkWoods/颜色门")]
    public class ColorGate : ColorMechanism
    {
        [SerializeField] Rigidbody 移动门体;
        [Tooltip("各路径点相对于门关闭位置，使用门自身的坐标轴。最后一个点为全开位置。")]
        public Vector3[] 开门路径 = { new Vector3(0, 3.2f, 0) };
        [Min(.01f)] public float 开门用时 = .75f;
        [Min(.01f)] public float 关门用时 = .75f;
        public bool 限时门;
        [Min(0)] public float 全开停留秒数 = 3;

        public event System.Action Opened;
        public bool HasOpened { get; private set; }
        Vector3 closed;
        float progress, hold;
        bool requested;
        public Transform MovingPart => 移动门体 ? 移动门体.transform : null;

        void Awake()
        {
            if (移动门体) closed = 移动门体.transform.localPosition;
        }

        public bool TryOpen(GateColor signal)
        {
            if (!isActiveAndEnabled || signal != 颜色 || !移动门体 || 开门路径 == null || 开门路径.Length == 0) return false;
            requested = true;
            hold = 全开停留秒数;
            return true;
        }

        void FixedUpdate()
        {
            if (!Application.IsPlaying(gameObject) || !移动门体 || 开门路径 == null || 开门路径.Length == 0) return;
            if (requested && 限时门 && progress >= 1f)
            {
                hold -= Time.fixedDeltaTime;
                if (hold <= 0f) requested = false;
            }
            float next = Mathf.MoveTowards(progress, requested ? 1f : 0f, Time.fixedDeltaTime / Mathf.Max(.01f, requested ? 开门用时 : 关门用时));
            if (next == progress) return;
            progress = next;
            移动门体.MovePosition(transform.TransformPoint(closed + OffsetAt(progress)));
            if (progress >= 1f && !HasOpened)
            {
                HasOpened = true;
                Opened?.Invoke();
            }
        }

        Vector3 OffsetAt(float t)
        {
            float length = 0;
            var previous = Vector3.zero;
            foreach (var point in 开门路径) { length += Vector3.Distance(previous, point); previous = point; }
            float remaining = length * t;
            previous = Vector3.zero;
            foreach (var point in 开门路径)
            {
                float segment = Vector3.Distance(previous, point);
                if (segment > 0 && remaining <= segment) return Vector3.Lerp(previous, point, remaining / segment);
                remaining -= segment;
                previous = point;
            }
            return previous;
        }
    }
}
