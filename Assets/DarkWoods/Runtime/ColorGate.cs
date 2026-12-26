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
        public TokenAccess 信物门禁 = new();
        bool pendingSignal;
        internal Vector3 TokenAnchor => hasClosedBounds ? transform.TransformPoint(closedBounds.center)
            : transform.position + Vector3.up * 1.35f;

        const float SubmitRange = 2.6f;
        float SubmissionDistanceSquared(Hunter player)
        {
            if (!pendingSignal || !player || !isActiveAndEnabled || !移动门体 || !信物门禁.Required ||
                !HarbourWorld.SameWorld(gameObject, player.gameObject)) return float.PositiveInfinity;
            var chest = player.transform.position + Vector3.up;
            var point = hasClosedBounds ? transform.TransformPoint(closedBounds.ClosestPoint(transform.InverseTransformPoint(chest))) : TokenAnchor;
            return (chest - point).sqrMagnitude;
        }

        internal static ColorGate NearbySubmission(Hunter player)
        {
            ColorGate nearest = null;
            float best = SubmitRange * SubmitRange;
            foreach (var gate in timedGates)
            {
                if (!gate || !gate.pendingSignal) continue;
                float distance = gate.SubmissionDistanceSquared(player);
                if (distance <= best) { nearest = gate; best = distance; }
            }
            return nearest;
        }

        internal bool Submit(Hunter player)
        {
            if (SubmissionDistanceSquared(player) > SubmitRange * SubmitRange || 开门路径 == null ||
                开门路径.Length == 0 || !信物门禁.Submit(player, this)) return false;
            pendingSignal = false;
            return TryOpen(颜色);
        }

        public event System.Action Opened, FullyOpened;
        public bool HasOpened { get; private set; }
        static readonly System.Collections.Generic.List<ColorGate> timedGates = new();
        Vector3 closed;
        Bounds closedBounds;
        bool hasClosedBounds;
        float progress, hold;
        bool requested;
        AudioSource drive;
        readonly RailAudio railAudio = new();
        protected override void OnEnable() { base.OnEnable(); if (!timedGates.Contains(this)) timedGates.Add(this); }
        internal static string ActiveCountdownText(Vector3 playerPos)
        {
            ColorGate nearest = null;
            float best = 24f * 24f;
            foreach (var g in timedGates)
            {
                if (!g || !g.限时门 || !g.requested || g.progress < 1f || g.hold <= 0f) continue;
                float sq = (g.transform.position - playerPos).sqrMagnitude;
                if (sq < best) { best = sq; nearest = g; }
            }
            return nearest ? $"限时门保持开启　{nearest.hold:0.0} 秒" : "";
        }
        void DriveSound(bool moving)
        {
            if (!drive && moving)
            {
                drive = MovingPart.gameObject.AddComponent<AudioSource>();
                drive.playOnAwake = false;
                drive.loop = true;
                drive.spatialBlend = 1;
                drive.minDistance = 2;
                drive.volume = .46f;
                drive.clip = Resources.Load<AudioClip>("FieldAudio/Door");
            }
            railAudio.Move(this, drive, moving);
        }
        void OnDisable() { timedGates.Remove(this); railAudio.Halt(); }
        public Transform MovingPart => 移动门体 ? 移动门体.transform : null;

        void Awake()
        {
            if (!移动门体) return;
            closed = 移动门体.transform.localPosition;
            var toLocal = transform.worldToLocalMatrix;
            foreach (var col in 移动门体.GetComponentsInChildren<Collider>(true))
            {
                if (!col || col.isTrigger) continue;
                if (col is BoxCollider box)
                {
                    var m = toLocal * box.transform.localToWorldMatrix;
                    var ext = box.size * 0.5f;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = m.MultiplyPoint3x4(box.center + Vector3.Scale(ext, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                        if (!hasClosedBounds) { closedBounds = new Bounds(corner, Vector3.zero); hasClosedBounds = true; }
                        else closedBounds.Encapsulate(corner);
                    }
                }
                else
                {
                    var b = col.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = toLocal.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                        if (!hasClosedBounds) { closedBounds = new Bounds(corner, Vector3.zero); hasClosedBounds = true; }
                        else closedBounds.Encapsulate(corner);
                    }
                }
            }
        }

        bool IsDoorwayOccupied()
        {
            if (!hasClosedBounds) return false;
            var h = Hunter.Current;
            if (!h || h.health <= 0 || h.gameObject.scene != gameObject.scene) return false;
            var cc = h.GetComponent<CharacterController>();
            float r = cc ? cc.radius + .04f : .38f;
            float height = cc ? cc.height : 1.8f;
            Vector3 scale = transform.lossyScale;
            Vector3 pad = new Vector3(
                r / Mathf.Max(.01f, Mathf.Abs(scale.x)),
                .05f / Mathf.Max(.01f, Mathf.Abs(scale.y)),
                r / Mathf.Max(.01f, Mathf.Abs(scale.z)));
            Vector3 min = closedBounds.min - pad;
            Vector3 max = closedBounds.max + pad;
            bool Inside(Vector3 worldPos)
            {
                Vector3 p = transform.InverseTransformPoint(worldPos);
                return p.x >= min.x && p.x <= max.x && p.y >= min.y && p.y <= max.y && p.z >= min.z && p.z <= max.z;
            }
            return Inside(h.transform.position + Vector3.up * .15f)
                || Inside(h.transform.position + Vector3.up * (height * .5f))
                || Inside(h.transform.position + Vector3.up * Mathf.Max(.2f, height - .15f));
        }

        public bool TryOpen(GateColor signal)
        {
            if (!isActiveAndEnabled || signal != 颜色 || !移动门体 || 开门路径 == null || 开门路径.Length == 0) return false;
            // Latch the correct switch signal. Start a timed gate's countdown only after F.
            if (信物门禁.Required) { pendingSignal = true; return true; }
            if (限时门)
            {
                requested = true;
                hold = 全开停留秒数;
                return true;
            }
            if (requested != (progress >= 1f) || (progress > 0 && progress < 1)) return false;
            requested = !requested;
            hold = requested ? 全开停留秒数 : 0;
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
            if (!requested && progress > 0f && IsDoorwayOccupied())
            {
                requested = true;
                if (限时门) hold = Mathf.Max(hold, 0.35f);
            }
            float next = Mathf.MoveTowards(progress, requested ? 1f : 0f, Time.fixedDeltaTime / Mathf.Max(.01f, requested ? 开门用时 : 关门用时));
            if (next == progress) return;
            DriveSound(next > 0 && next < 1);
            progress = next;
            移动门体.MovePosition(transform.TransformPoint(closed + OffsetAt(progress)));
            if (progress >= 1f) FullyOpened?.Invoke();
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
