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
        public bool FullyOpen => progress >= 1;
        public bool Locked => encounter && !encounter.Unlocked;
        static readonly List<PassageDoor> doors = new();
        Vector3 leftHome, rightHome;
        float progress, entrySide;
        bool requested, crossed;
        MonsterGate encounter;
        AudioSource drive;
        readonly RailAudio railAudio = new();
        void Awake()
        {
            if (左扇) leftHome = 左扇.localPosition;
            if (右扇) rightHome = 右扇.localPosition;
            encounter = GetComponent<MonsterGate>();
            drive = gameObject.AddComponent<AudioSource>();
            drive.playOnAwake = false; drive.loop = true; drive.spatialBlend = 1;
            drive.volume = .46f; drive.clip = Resources.Load<AudioClip>("FieldAudio/Door");
        }
        void OnEnable() => doors.Add(this);
        void OnDisable() { doors.Remove(this); railAudio.Halt(); }

        Vector3 LocalPlayer(Hunter h) => transform.InverseTransformPoint(h.transform.position + Vector3.up * .6f);
        bool InReach(Vector3 p) => Mathf.Abs(p.z) <= 感应距离 && Mathf.Abs(p.x) <= 单扇行程 + .45f && p.y >= -.2f && p.y <= 3.1f;
        public static PassageDoor Nearby(Hunter h)
        {
            PassageDoor nearest = null; float best = float.PositiveInfinity;
            foreach (var door in doors)
            {
                if (!door || !HarbourWorld.SameWorld(door.gameObject, h.gameObject) || door.requested || door.FullyOpen) continue;
                Vector3 p = door.LocalPlayer(h);
                if (door.InReach(p) && p.sqrMagnitude < best) { best = p.sqrMagnitude; nearest = door; }
            }
            return nearest;
        }
        public string Prompt => encounter && !encounter.Unlocked ? encounter.Status : requested ? "" : "F  打开双扇门";
        public bool TryOpen(Hunter h)
        {
            if (!h || !左扇 || !右扇 || !InReach(LocalPlayer(h)) || requested || progress >= 1f) return false;
            if (encounter && !encounter.Unlocked) return false;
            entrySide = Mathf.Sign(LocalPlayer(h).z);
            requested = true; crossed = false;
            return true;
        }

        void Update()
        {
            var h = Hunter.Current;
            bool occupied = false;
            if (h && HarbourWorld.SameWorld(h.gameObject, gameObject))
            {
                var p = LocalPlayer(h);
                bool inOpening = Mathf.Abs(p.x) <= 单扇行程 + .3f && p.y > -.3f && p.y < 3.2f;
                occupied = inOpening && Mathf.Abs(p.z) < .8f;
                if (requested && inOpening && p.z * entrySide < -.1f) crossed = true;
                if (FullyOpen && crossed && !occupied) requested = false;
            }
            if (!requested && occupied && progress > 0 && progress < 1)
            {
                requested = true; crossed = false;
            }
            float next = Mathf.MoveTowards(progress, requested ? 1 : 0, Time.deltaTime / Mathf.Max(.05f, 开关用时));
            if (progress == next || !左扇 || !右扇) return;
            progress = next;
            railAudio.Move(this, drive, progress > 0 && progress < 1);
            float travel = 单扇行程 * Mathf.SmoothStep(0, 1, progress);
            左扇.localPosition = leftHome + Vector3.left * travel;
            右扇.localPosition = rightHome + Vector3.right * travel;
            if (FullyOpen) { Opened?.Invoke(); 门已全开.Invoke(); }
            else if (progress <= 0) { Closed?.Invoke(); 门已关闭.Invoke(); }
        }
    }
}
