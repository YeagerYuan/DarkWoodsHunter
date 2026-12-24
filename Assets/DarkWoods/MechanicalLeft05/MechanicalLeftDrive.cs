using System;
using UnityEngine;

namespace DarkWoods.MechanicalLeft05
{
    /// <summary>Rigid bearing and actuator transforms for the unmodified Arms05 hierarchy.</summary>
    [DefaultExecutionOrder(10000)]
    [DisallowMultipleComponent]
    [AddComponentMenu("Dark Woods/05 机械左手联动")]
    public sealed class MechanicalLeftDrive : MonoBehaviour
    {
        // Coordinates are measured in the prefab bind pose. Pin positions are
        // bone-local, so a uniformly scaled and rotated instance works as well.
        [Serializable]
        public struct Pin
        {
            public Transform owner;
            public Vector3 localAnchor;
            public Quaternion inverseBind;
            public Vector3 Position => owner.TransformPoint(localAnchor);
            public Quaternion Delta => owner.rotation * inverseBind;

            public Pin(Transform transform, Vector3 worldAnchor)
            {
                owner = transform;
                localAnchor = transform.InverseTransformPoint(worldAnchor);
                inverseBind = Quaternion.Inverse(transform.rotation);
            }
        }

        [Serializable]
        public struct Actuator
        {
            public string name;
            public Pin socket, clevis;
            public Transform barrel, rod;
            public Vector3 bindDirection;

            // Avoid the small-angle dead zone in FromToRotation on long rods.
            static Quaternion Align(Vector3 u, Vector3 v)
            {
                Vector3 c = Vector3.Cross(u, v);
                float w = 1f + Vector3.Dot(u, v);
                return w < 1e-6f ? Quaternion.FromToRotation(u, v)
                    : new Quaternion(c.x, c.y, c.z, w).normalized;
            }

            // Rotate each rigid half around its own pin. The two halves slide
            // through each other along their common axis. No axial scaling.
            public void Solve()
            {
                Vector3 a = socket.Position, b = clevis.Position;
                Vector3 d = b - a;
                if (d.sqrMagnitude < 1e-12f) return;
                d.Normalize();
                Quaternion q0 = socket.Delta, q1 = clevis.Delta;
                barrel.SetPositionAndRotation(a, Align(q0 * bindDirection, d) * q0);
                rod.SetPositionAndRotation(b, Align(q1 * bindDirection, d) * q1);
            }
        }

        [Serializable]
        public struct Support
        {
            public Pin arm, forearm, distalTwist, palm;
            public Vector3 armAxis, forearmAxis;
            public Transform trunnion, rail;
        }

        [SerializeField] Support supports;
        [SerializeField] Actuator[] actuators = Array.Empty<Actuator>();

        // Keep mechanical helpers outside the 58 game bones. The wrist helper
        // scales the original skin and is unsuitable for a rigid bearing.
        const float WristShare = .481f;
        const float MaxRetraction = .0475f;

        public int ActuatorCount => actuators.Length;

        public void Configure(Support frame, Actuator[] pairs)
        {
            supports = frame;
            actuators = pairs;
        }

        void OnEnable() => Solve();
        void LateUpdate() => Solve();

        /// <summary>Call after manually sampling a clip or applying a later IK pass.</summary>
        [ContextMenu("按当前姿态更新连杆")]
        public void Solve()
        {
            if (!supports.trunnion || !supports.rail) return;
            var wrist = Quaternion.Slerp(supports.distalTwist.Delta, supports.palm.Delta, WristShare);
            supports.trunnion.SetPositionAndRotation(supports.palm.Position, wrist);

            // Retract the upper collar in deep flexion without responding to pronation.
            Quaternion arm = supports.arm.Delta;
            Vector3 a = arm * supports.armAxis;
            Vector3 b = supports.forearm.Delta * supports.forearmAxis;
            float flex = Mathf.InverseLerp(101f, 150f, Vector3.Angle(a, b));
            float distance = MaxRetraction * flex * flex * transform.TransformVector(supports.armAxis).magnitude;
            supports.rail.SetPositionAndRotation(supports.arm.Position - a * distance, arm);

            for (int i = 0; i < actuators.Length; ++i)
                actuators[i].Solve();
        }
    }
}
