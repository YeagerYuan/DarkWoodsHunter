using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace DarkWoods
{
    [AddComponentMenu("DarkWoods/普通双扇门")]
    public class PassageDoor : MonoBehaviour
    {
        public Transform 左扇, 右扇;
        [Min(.05f)] public float 单扇行程 = 1.55f, 开关用时 = .65f, 感应距离 = 2.6f;
        public UnityEvent 门已全开 = new UnityEvent(), 门已关闭 = new UnityEvent();
        public event Action Opened, Closed;
        [Tooltip("厂房等一次开启的通道使用")]
        public bool 开启后常开;
        [Tooltip("单扇防爆闸沿父物体 Y 轴升起，仅由关卡进度启动。")]
        public bool 上滑闸;
        [Tooltip("相邻的道路闸门一起收进地槽，避免门扇滑入旁边通道。上滑闸优先。")]
        public bool 下沉闸;
        internal bool WaitForAccess;
        public string 交互文字;
        public TokenAccess 信物门禁 = new();
        bool pendingAuto;
        PassageDoor TokenOwner => encounter && !encounter.IsPrimary && encounter.Primary
            ? encounter.Primary.GetComponent<PassageDoor>() : this;
        public bool NeedsTokens => TokenOwner.信物门禁.Required;
        internal Vector3 PromptAnchor => 上滑闸 && TryGetComponent<BoxCollider>(out var box)
            ? box.bounds.center : transform.position + Vector3.up * 1.35f;
        public bool Opening => requested;
        public bool FullyOpen => progress >= 1;
        public bool Locked => encounter && !encounter.Unlocked;
        static readonly List<PassageDoor> doors = new();
        Vector3 leftHome, rightHome;
        float progress, entrySide;
        bool requested, crossed, automatic, haveHome;
        MonsterGate encounter;
        AudioSource drive;
        readonly RailAudio railAudio = new();
        void Awake()
        {
            RememberHome();
            encounter = GetComponent<MonsterGate>();
            drive = gameObject.AddComponent<AudioSource>();
            drive.playOnAwake = false; drive.loop = true; drive.spatialBlend = 1;
            drive.volume = .46f; drive.clip = Resources.Load<AudioClip>("FieldAudio/Door");
        }
        void RememberHome()
        {
            if (haveHome || (!左扇 && !右扇)) return;
            if (左扇) leftHome = 左扇.localPosition;
            if (右扇) rightHome = 右扇.localPosition;
            haveHome = true;
        }

        // 只有门扇移动。控制器可以没有实体，单扇内闸只指定一侧。
        public void OpenAutomatically()
        {
            RememberHome();
            if (!haveHome) return;
            if (NeedsTokens) { pendingAuto = true; return; }
            pendingAuto = false;
            automatic = requested = true;
        }

        public void RestoreOpen()
        {
            OpenAutomatically();
            if (!haveHome || !requested || FullyOpen) return;
            progress = 1;
            railAudio.Halt();
            MovePanels();
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal void DevClose()
        {
            RememberHome();
            automatic=requested=crossed=pendingAuto=false;
            progress=0;railAudio.Halt();
            if(haveHome)MovePanels();
        }
#endif

        void MovePanels()
        {
            float travel = 单扇行程 * Mathf.SmoothStep(0, 1, progress);
            bool sink = 下沉闸 && !上滑闸;
            if (左扇) 左扇.localPosition = leftHome + (sink ? Vector3.down : Vector3.left) * travel;
            if (右扇) 右扇.localPosition = rightHome + (上滑闸 ? Vector3.up : sink ? Vector3.down : Vector3.right) * travel;
        }

        void Start() => encounter = GetComponent<MonsterGate>();
        void OnEnable() => doors.Add(this);
        void OnDisable() { doors.Remove(this); railAudio.Halt(); }

        Vector3 LocalPlayer(Hunter h) => transform.InverseTransformPoint(h.transform.position + Vector3.up * .6f);
        bool InReach(Vector3 p) => Mathf.Abs(p.z) <= 感应距离 && Mathf.Abs(p.x) <= 单扇行程 + .45f && p.y >= -.2f && p.y <= 3.1f;
        bool CanReach(Hunter h)
        {
            if (!上滑闸) return InReach(LocalPlayer(h));
            if (!pendingAuto) return false;
            if (!TryGetComponent<BoxCollider>(out var box)) return InReach(LocalPlayer(h));
            var chest = h.transform.position + Vector3.up;
            return (box.ClosestPoint(chest) - chest).sqrMagnitude <= 感应距离 * 感应距离;
        }
        public static PassageDoor Nearby(Hunter h)
        {
            PassageDoor nearest = null; float best = float.PositiveInfinity;
            foreach (var door in doors)
            {
                if (!door || (door.上滑闸 && !door.pendingAuto) || door.WaitForAccess || (!door.左扇 && !door.右扇) || !HarbourWorld.SameWorld(door.gameObject, h.gameObject) || door.requested || door.FullyOpen) continue;
                Vector3 p = door.LocalPlayer(h);
                if (door.CanReach(h) && p.sqrMagnitude < best) { best = p.sqrMagnitude; nearest = door; }
            }
            return nearest;
        }
        public string Prompt => encounter && !encounter.Unlocked ? encounter.Status : requested ? "" :
            NeedsTokens ? TokenOwner.信物门禁.Prompt(Hunter.Current) : string.IsNullOrEmpty(交互文字) ? "F  打开双扇门" : 交互文字;
        public bool TryOpen(Hunter h)
        {
            if(!SonnySignals.AllowPassage(h,this))return false;
            if (!h || WaitForAccess || !CanReach(h) || requested || progress >= 1f ||
                !HarbourWorld.SameWorld(h.gameObject, gameObject) ||
                (pendingAuto ? !haveHome : !左扇 || !右扇)) return false;
            if (encounter && !encounter.Unlocked) return false;
            RememberHome();
            var owner = TokenOwner;
            if (!owner.信物门禁.Submit(h, owner)) return false;
            if (pendingAuto)
            {
                OpenAutomatically();
                if (encounter && encounter.Primary) encounter.Primary.OpenSubmittedGroup();
                return true;
            }
            entrySide = Mathf.Sign(LocalPlayer(h).z);
            requested = true; crossed = false;
            return true;
        }

        void Update()
        {
            if(Time.timeScale<=0)return;
            var h = Hunter.Current;
            bool occupied = false;
            if (h && HarbourWorld.SameWorld(h.gameObject, gameObject))
            {
                var p = LocalPlayer(h);
                bool inOpening = Mathf.Abs(p.x) <= 单扇行程 + .3f && p.y > -.3f && p.y < 3.2f;
                occupied = inOpening && Mathf.Abs(p.z) < .8f;
                if (requested && inOpening && p.z * entrySide < -.1f) crossed = true;
                if (!automatic && !开启后常开 && FullyOpen && crossed && !occupied) requested = false;
            }
            if (!requested && occupied && progress > 0 && progress < 1)
            {
                requested = true; crossed = false;
            }
            float next = Mathf.MoveTowards(progress, requested ? 1 : 0, Time.deltaTime / Mathf.Max(.05f, 开关用时));
            if (progress == next || (!automatic && (!左扇 || !右扇))) return;
            progress = next;
            railAudio.Move(this, drive, progress > 0 && progress < 1);
            MovePanels();
            if (FullyOpen) { Opened?.Invoke(); 门已全开.Invoke(); }
            else if (progress <= 0) { Closed?.Invoke(); 门已关闭.Invoke(); }
        }
    }
}
