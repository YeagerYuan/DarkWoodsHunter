using UnityEngine;

namespace DarkWoods
{
    // A spent R01 has no gameplay colliders. Integrate the remaining pieces on the
    // studio's flat floor, so the next bullet and the player can pass through them.
    internal sealed class RangeWreck
    {
        readonly Piece hull, left, right;

        internal RangeWreck(PatrolOptics optics, Transform pivot, Vector3 incoming, Vector3 torque, bool core)
        {
            var dark = new MaterialPropertyBlock();
            optics.镜组.GetPropertyBlock(dark);
            dark.SetColor("_BaseColor", new Color(.07f,.055f,.043f));
            dark.SetColor("_EmissionColor", Color.black);
            optics.镜组.SetPropertyBlock(dark);
            var flame = optics.推进台.Find("Flare");
            if (flame) flame.gameObject.SetActive(false);

            var impulse = incoming * (core ? 2.35f : 1.75f) + Vector3.up * (core ? 1.05f : .58f);
            var spin = pivot.TransformDirection(Vector3.ClampMagnitude(torque, 315));
            hull = new Piece(pivot, pivot.position + pivot.up * .15f, impulse, spin + pivot.forward * 64, .49f);
            if (core)
            {
                left = Eject(optics.左滑盖, -1);
                right = Eject(optics.右滑盖, 1);
            }

            Piece Eject(Transform lid, float side)
            {
                var center = lid.GetComponentInChildren<Renderer>().bounds.center;
                lid.SetParent(pivot.parent, true);
                var speed = (center - pivot.position).normalized * 3.3f + Vector3.up * .8f + incoming * .8f;
                return new Piece(lid, center, speed, pivot.TransformDirection(new Vector3(-540, 325, 740 * side)), .102f);
            }
        }

        internal void Tick(float time, RangeImpacts fx, RangeAudio audio)
        {
            if (hull.Step(time))
            {
                fx.Landing(hull.Contact);
                audio.Land();
            }
            fx.Shadow(hull.Contact, 1 - Mathf.SmoothStep(0, 1, (time - 1.72f) / .35f));
            left?.Step(time);
            right?.Step(time);
        }

        internal void Clear()
        {
            hull.Remove();
            left?.Remove();
            right?.Remove();
        }

        sealed class Piece
        {
            readonly Transform part;
            readonly Vector3 offset, originalScale;
            readonly float radius;
            Vector3 center, speed, spin;
            Quaternion rotation;
            bool hit;
            float age;
            internal Vector3 Contact => new(center.x, .015f, center.z);

            internal Piece(Transform part, Vector3 center, Vector3 speed, Vector3 spin, float radius)
            {
                this.part = part;
                this.center = center;
                this.speed = speed;
                this.spin = spin;
                this.radius = radius;
                rotation = part.rotation;
                originalScale = part.localScale;
                offset = Quaternion.Inverse(rotation) * (part.position - center);
            }

            internal bool Step(float time)
            {
                bool landed = false;
                while (age < time)
                {
                    float dt = Mathf.Min(time - age, 1f / 90f);
                    age += dt;
                    speed.y -= 9.81f * dt;
                    center += speed * dt;
                    rotation = Quaternion.AngleAxis(spin.magnitude * dt, spin) * rotation;
                    if (center.y > radius) continue;
                    landed |= !hit;
                    hit = true;
                    center.y = radius;
                    speed.y = speed.y < -.85f ? -speed.y * .25f : 0;
                    float drag = Mathf.Exp(-10f * dt);
                    speed.x *= drag;
                    speed.z *= drag;
                    spin *= drag;
                }
                float scale = 1 - Mathf.SmoothStep(0, 1, (age - 1.72f) / .35f);
                part.localScale = originalScale * scale;
                var pos = center + rotation * offset * scale;
                pos.y -= radius * (1 - scale);
                part.SetPositionAndRotation(pos, rotation);
                return landed;
            }

            internal void Remove()
            {
                if (part) Object.Destroy(part.gameObject);
            }
        }
    }
}
