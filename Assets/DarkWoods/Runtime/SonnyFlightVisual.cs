using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    [DefaultExecutionOrder(199), DisallowMultipleComponent]
    public sealed class SonnyFlightVisual : MonoBehaviour
    {
        Transform head, pendant, left, right, tipL, tipR, tailL, tailR;
        Vector3 previous, velocity;
        Vector2 swing, rate;
        float stroke, travel, watch;
        bool warm;
        float wingTuck;
        internal float Perch { get; set; }
        // Only the field escort asks to glide. Tutorial, previews and the idle rig retain the original cycle.
        internal void Tuck(float amount)=>wingTuck=Mathf.Clamp01(amount);
        public static void Attach(Transform root)
        {
            if (!root || root.GetComponentInChildren<SonnyFlightVisual>(true)) return;
            var shape = PortArt.Instantiate("Sonny01B", root);
            if (shape) shape.gameObject.AddComponent<SonnyFlightVisual>();
        }
        void Awake()
        {
            var parts = new Dictionary<string, Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true)) parts[t.name] = t;
            head = parts["Head"]; pendant = parts["Pendant"];
            left = parts["Wing_L"]; right = parts["Wing_R"];
            tipL = parts["Tip_L"]; tipR = parts["Tip_R"];
            tailL = parts["Tail_L"]; tailR = parts["Tail_R"];
        }
        void OnEnable() { warm = false; velocity = Vector3.zero; rate = swing = Vector2.zero; }
        void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (dt < .00001f || !pendant) return;
            Vector3 pos = transform.position, delta = pos - previous;
            if (!warm || delta.sqrMagnitude > .81f)
            {
                warm = true;
                velocity = delta = Vector3.zero;
                swing = rate = Vector2.zero;
            }
            previous = pos;
            Vector3 next = Vector3.Lerp(velocity, delta / dt, 1f - Mathf.Exp(-14 * dt));
            Vector3 acc = transform.InverseTransformDirection(Vector3.ClampMagnitude((next - velocity) / dt, 12));
            velocity = next;
            travel = Mathf.Lerp(travel, Mathf.Clamp01(next.magnitude / 4), 1 - Mathf.Exp(-6 * dt));
            stroke = Mathf.Repeat(stroke + dt * (7.8f + travel * 7), Mathf.PI * 2);
            watch = Mathf.Repeat(watch + dt * 1.1f, Mathf.PI * 2);
            float lift = Mathf.Sin(stroke), yaw = Mathf.Sin(watch);
            float angle = lift * (12 + 24 * travel) - 5, flex = Mathf.Sin(stroke - .79f) * (10 + 13 * travel);
            float sweep = 3 - travel * 9;
            if(wingTuck>0)
            {
                sweep = Mathf.Lerp(sweep,-57,wingTuck);
                angle = Mathf.Lerp(angle,-13+lift*5,wingTuck);
                flex = Mathf.Lerp(flex,-18+lift*4,wingTuck);
            }
            left.localRotation = Quaternion.Euler(0, sweep, -angle);
            right.localRotation = Quaternion.Euler(0, -sweep, angle);
            tipL.localRotation = Quaternion.Euler(0, 0, -flex);
            tipR.localRotation = Quaternion.Euler(0, 0, flex);
            head.localRotation = Quaternion.Euler(-4 + 4 * Mathf.Cos(watch * 2), yaw * 27, 6 * Mathf.Sin(watch * 3));
            float tail = Mathf.Lerp(lift * 5,29,Perch);
            tailL.localRotation = Quaternion.Euler(tail, 8 + 4 * yaw, -7);
            tailR.localRotation = Quaternion.Euler(tail, -8 + 4 * yaw, 7);
            // Inertial pendant. Bottle and flower inherit its single constrained joint.
            var target = new Vector2(2 * lift + acc.z * .95f, yaw * 2 - acc.x * 1.28f);
            int steps = Mathf.CeilToInt(dt * 120);
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                rate += ((target - swing) * 147 - rate * 7.4f) * h;
                swing = Vector2.ClampMagnitude(swing + rate * h, 17);
            }
            pendant.localRotation = Quaternion.Euler(Mathf.Min(5,swing.x) - 4, yaw * 3, swing.y);
        }
    }
}