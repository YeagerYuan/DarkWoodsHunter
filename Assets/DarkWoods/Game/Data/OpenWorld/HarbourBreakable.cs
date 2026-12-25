using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    // 可被车辆撞飞、被子弹打飞的街道小物件。飞出后若干秒下沉消失，重新进入关卡后恢复。
    [DisallowMultipleComponent]
    public sealed class HarbourBreakable : MonoBehaviour
    {
        public enum Kind { 杆件, 护栏, 座椅, 杂物 }

        public Kind 类型 = Kind.杂物;
        [Min(5)] public float 质量 = 40;
        [Range(2, 30)] public float 消失时间 = 8;

        public static readonly List<HarbourBreakable> All = new();
        public bool Knocked => body;

        Rigidbody body;
        float knockedAt = -1;
        int allIndex = -1;
        Vector3 sinkFrom, scaleFrom;

        public static float DefaultMass(Kind kind) => kind switch { Kind.杆件 => 70, Kind.护栏 => 45, Kind.座椅 => 35, _ => 25 };

        void OnEnable()
        {
            if (allIndex < 0)
            {
                allIndex = All.Count;
                All.Add(this);
            }
            BreakableDirector.Ensure();
        }

        void OnDisable()
        {
            if (allIndex >= 0)
            {
                int last = All.Count - 1;
                if (allIndex < last)
                {
                    var moved = All[last];
                    All[allIndex] = moved;
                    moved.allIndex = allIndex;
                }
                All.RemoveAt(last);
                allIndex = -1;
            }
            BreakableDirector.UnregisterActive(this);
        }

        void Wake()
        {
            if (body) return;
            foreach (var c in GetComponentsInChildren<Collider>())
            {
                if (c is MeshCollider mesh && !mesh.convex)
                {
                    var b = LocalBounds();
                    var box = gameObject.AddComponent<BoxCollider>();
                    box.center = b.center; box.size = Vector3.Max(b.size * .94f, Vector3.one * .08f);
                    mesh.enabled = false;
                    Destroy(mesh);
                }
                else c.isTrigger = false;
            }
            if (!GetComponentInChildren<Collider>())
            {
                var b = LocalBounds();
                var box = gameObject.AddComponent<BoxCollider>();
                box.center = b.center; box.size = Vector3.Max(b.size * .94f, Vector3.one * .08f);
            }
            body = gameObject.AddComponent<Rigidbody>();
            body.mass = 质量;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.linearDamping = .04f;
            body.angularDamping = .25f;
            knockedAt = Time.time;
            BreakableDirector.RegisterActive(this);
        }

        Bounds LocalBounds()
        {
            bool any = false;
            var result = new Bounds();
            foreach (var r in GetComponentsInChildren<MeshFilter>())
            {
                if (!r.sharedMesh || r.name.StartsWith("投影")) continue;
                var mb = r.sharedMesh.bounds;
                var m = transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) { result = new Bounds(p, Vector3.zero); any = true; }
                    else result.Encapsulate(p);
                }
            }
            if (!any) result = new Bounds(Vector3.up * .5f, Vector3.one);
            return result;
        }

        // 车辆撞击：沿车速方向抛出，并带一点上扬。
        public void Ram(Vector3 carVelocity, Vector3 point)
        {
            if (knockedAt > 0 && Time.time - knockedAt > 消失时间) return;
            Wake();
            float speed = carVelocity.magnitude;
            var push = carVelocity * 1.15f + Vector3.up * Mathf.Clamp(speed * .32f, 1.5f, 6.5f);
            body.linearVelocity = push;
            body.AddTorque(Vector3.Cross(Vector3.up, carVelocity.normalized) * speed * 2.4f, ForceMode.VelocityChange);
        }

        // 子弹或刀命中：在命中点施加冲量。
        public void Shot(Vector3 direction, Vector3 point, float damage)
        {
            if (knockedAt > 0 && Time.time - knockedAt > 消失时间) return;
            Wake();
            float kick = Mathf.Clamp(damage * .22f, 4.5f, 13f);
            body.AddForceAtPosition((direction.normalized * kick + Vector3.up * 2.2f) * body.mass, point, ForceMode.Impulse);
        }

        internal bool TickFade()
        {
            if (knockedAt < 0) return false;
            float t = Time.time - knockedAt - 消失时间;
            if (t < 0) return true;
            if (body && !body.isKinematic)
            {
                body.isKinematic = true;
                foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
                sinkFrom = transform.position;
                scaleFrom = transform.localScale;
            }
            float u = Mathf.Clamp01(t / 1.2f);
            transform.position = sinkFrom + Vector3.down * (u * u * 1.6f);
            transform.localScale = scaleFrom * (1 - u * .85f);
            if (u >= 1)
            {
                gameObject.SetActive(false);
                return false;
            }
            return true;
        }
    }
}
