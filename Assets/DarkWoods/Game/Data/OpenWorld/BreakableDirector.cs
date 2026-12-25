using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    // 场上车辆的前向探测：在接触前把可破坏物切换为刚体并按车速抛出，车辆不会被路灯硬生生挡停。
    public sealed class BreakableDirector : MonoBehaviour
    {
        static BreakableDirector instance;
        static readonly List<HarbourBreakable> active = new();
        readonly Collider[] hits = new Collider[64];
        readonly Dictionary<TideCar, Bounds> extents = new();

        public static void Ensure()
        {
            if (instance) return;
            var go = new GameObject("可破坏物调度") { hideFlags = HideFlags.HideAndDontSave };
            instance = go.AddComponent<BreakableDirector>();
        }

        internal static void RegisterActive(HarbourBreakable item)
        {
            if (!item) return;
            Ensure();
            if (!active.Contains(item)) active.Add(item);
        }

        internal static void UnregisterActive(HarbourBreakable item)
        {
            if (item) active.Remove(item);
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            active.Clear();
        }

        void Update()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (i >= active.Count) continue;
                var item = active[i];
                if (!item || !item.isActiveAndEnabled || !item.TickFade())
                {
                    if (i < active.Count && ReferenceEquals(active[i], item))
                        active.RemoveAt(i);
                }
            }
        }

        Bounds CarBounds(TideCar car)
        {
            if (extents.TryGetValue(car, out var b)) return b;
            bool any = false;
            foreach (var c in car.GetComponentsInChildren<Collider>())
            {
                if (c is WheelCollider || c.isTrigger) continue;
                var w = c.bounds;
                var m = car.transform.worldToLocalMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(w.center + Vector3.Scale(w.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            if (!any) b = new Bounds(new Vector3(0, .8f, 0), new Vector3(1.9f, 1.4f, 4.4f));
            extents[car] = b;
            return b;
        }

        void FixedUpdate()
        {
            if (HarbourBreakable.All.Count == 0) return;
            foreach (var car in TideCar.Fleet)
            {
                if (!car || !car.Body) continue;
                var v = car.Body.linearVelocity;
                float speed = v.magnitude;
                if (speed < 1.6f) continue;
                var b = CarBounds(car);
                float ahead = speed * Time.fixedDeltaTime * 3 + .35f;
                float forward = Vector3.Dot(v, car.transform.forward) >= 0 ? 1 : -1;
                var center = car.transform.TransformPoint(b.center + Vector3.forward * forward * ahead * .5f);
                var half = b.extents + new Vector3(.18f, 0, ahead * .5f);
                int n = Physics.OverlapBoxNonAlloc(center, half, hits, car.transform.rotation, ~0, QueryTriggerInteraction.Collide);
                for (int i = 0; i < n; i++)
                {
                    var target = hits[i].GetComponentInParent<HarbourBreakable>();
                    if (!target || target.Knocked) continue;
                    target.Ram(v, car.transform.position);
                }
            }
        }
    }
}
