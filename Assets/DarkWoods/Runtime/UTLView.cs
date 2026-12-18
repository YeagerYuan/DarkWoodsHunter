using UnityEngine;

namespace DarkWoods
{
    // Camera-space skeleton sampled by BayonetMotion. All offsets use the authored
    // bind pose so interrupted gestures never accumulate drift.
    public sealed class UTLView : MonoBehaviour
    {
        [SerializeField] UTLClips clips;
        [SerializeField] Transform centre;
        [SerializeField] Transform[] leftFingers;
        [SerializeField] Arm left, right;

        [System.Serializable]
        sealed class Arm
        {
            public Transform wrist, elbow, shoulder;
            public Vector3 Rest { get; private set; }
            Vector3 forearm, upper;

            public void Bind()
            {
                Rest = wrist.localPosition;
                forearm = Rest - elbow.localPosition;
                upper = elbow.localPosition - shoulder.localPosition;
            }

            public void Offset(Vector3 delta)
            {
                wrist.localPosition += delta;
                elbow.localPosition += delta;
                shoulder.localPosition += delta;
            }

            public void Pose(Vector3 pivot, Vector3 offset, Quaternion rotation)
            {
                Vector3 hand = pivot + offset + rotation * (Rest - pivot);
                // Move the elbow with the hand, conserving sleeve length. Transfer
                // part of the wrist twist into the cuff to soften the seam.
                Vector3 reach = Vector3.Slerp(forearm + (hand - Rest) * .45f, rotation * forearm, .25f);
                Quaternion twist = Quaternion.Slerp(Quaternion.identity, rotation, .58f);
                Quaternion turn = Quaternion.FromToRotation(twist * forearm, reach) * twist;
                Vector3 joint = hand - turn * forearm;
                wrist.SetLocalPositionAndRotation(hand, rotation);
                elbow.SetLocalPositionAndRotation(joint, turn);
                shoulder.localPosition = joint - upper;
            }
        }

        float phase, stride, sprint, inspect, reveal;
        Quaternion previousLook;
        Vector3 lag;
        bool tracking;

        // The view may be instantiated under an inactive third-person mount.
        // Cache the original joints before the first sample, even in that case.
        internal void Bind()
        {
            left.Bind();
            right.Bind();
            if (clips != null && clips.Complete)
                clips.Bind(GetComponent<SkinnedMeshRenderer>().bones);
            else
                clips = null;
        }

        internal bool UsesClips => clips != null;
        internal void Gesture(bool heavy, bool reverse) => clips?.Gesture(heavy, reverse);

        void OnDisable()
        {
            tracking = false;
            clips?.Reset();
        }

        internal void Sample(Hunter player, Vector3 shift, Vector3 angles, float draw, float inspectPhase)
        {
            float dt = Mathf.Min(Time.deltaTime, .1f);
            float speed = player.LocalMoveVelocity.magnitude;
            bool moving = player.Grounded && !player.Sliding && speed > .15f;
            var eye = player.eye;
            Quaternion look = eye.transform.rotation;
            if (!tracking) { previousLook = look; lag = Vector3.zero; tracking = true; }
            Vector3 delta = Quaternion.Inverse(previousLook) * look * Vector3.forward;
            previousLook = look;
            var target = new Vector3(-delta.x, -delta.y, 0) * (.0034f / Mathf.Max(.001f, dt));
            lag = Vector3.Lerp(lag, Vector3.ClampMagnitude(target, .014f), 1 - Mathf.Exp(-13 * dt));

            // The harbour and classic range have different fields of view.
            float wide = Mathf.InverseLerp(56.5f, 77, eye.fieldOfView);
            float narrow = Mathf.InverseLerp(1.75f, 1.25f, eye.aspect);
            float spread = wide * .046f - narrow * .045f;
            float height = -.047f * wide;

            if (clips != null)
            {
                // Hunter re-enables the mount after sampling on the first frame back.
                if (player.ThirdPersonPreview) return;
                clips.Sample(gameObject, player, draw, inspectPhase, dt, moving, speed);
                // Every clip writes all six arm roots. Apply framing after sampling.
                right.Offset(new Vector3(spread, height, 0) + lag);
                left.Offset(new Vector3(-spread, height, 0) + lag * .6f);
                clips.Blend(dt);
                return;
            }

            stride = Mathf.MoveTowards(stride, moving ? 1 : 0, dt * 7);
            sprint = Mathf.MoveTowards(sprint, moving && player.IsSprinting ? 1 : 0, dt * 5);
            phase = Mathf.Repeat(phase + dt * Mathf.Lerp(7.9f, 11.7f, sprint) *
                Mathf.Clamp(speed / Mathf.Max(.1f, player.WalkReferenceSpeed), .55f, 1.22f), 2 * Mathf.PI);
            float wave = Mathf.Sin(phase) * stride;
            float rise = Mathf.Sin(phase * 2 - .5f) * stride;
            float breath = Mathf.Sin(Time.time * 1.85f);
            float bob = .008f + .012f * sprint;

            // Ease into the close-up, turn the model to catch the light and settle back.
            float desired = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Min(inspectPhase / .32f, (1 - inspectPhase) / .29f)));
            // Finish an interrupted close-up without snapping the wrist to rest.
            inspect = Mathf.MoveTowards(inspect, desired, dt * 10);
            if (inspectPhase < 1)
                reveal = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.26f, .78f, inspectPhase));
            Vector3 motion = new Vector3(-wave * bob, rise * bob * .64f + breath * .003f, -.008f * wave);
            Vector3 position = new Vector3(spread - .045f * sprint, height - .010f * sprint, -.021f * sprint);
            position += motion + lag + Vector3.Scale(shift, new Vector3(1.46f, 1.24f, .87f));
            position += new Vector3(-.048f, .032f, -.054f) * inspect;
            Vector3 turn = new Vector3(-27, 12, 23);
            turn += new Vector3(4 * sprint + rise, -12 * sprint + 2 * wave, 9 * sprint + 3 * wave);
            turn += Vector3.Lerp(new Vector3(-12, 11, 30), new Vector3(-3, -25, 14), reveal) * inspect;
            // Adapt Classic's glove-space curves to this mesh's local orientation.
            turn += new Vector3(angles.x * .8f, angles.y * .86f,
                draw > 0 ? angles.z * .70f : angles.z * .52f - Mathf.Min(0, angles.y) * .66f);
            right.Pose(centre.localPosition, position, Quaternion.Euler(turn));

            float tuck = Mathf.Max(Mathf.Clamp01(shift.magnitude * 4.4f), inspect);
            Vector3 offhand = new Vector3(-spread - .035f * tuck, height - .065f * tuck - .014f * sprint,
                -.024f * tuck - draw * .13f);
            offhand += new Vector3(.014f * wave, .0038f * breath - .011f * wave - .22f * draw,
                .016f * wave + .017f * sprint) + lag * .6f;
            left.Pose(left.Rest, offhand, Quaternion.Euler(5 * wave + 14 * tuck,
                -8 * tuck, -3 * wave + 8 * sprint));
            float curl = 3 * breath + 10 * sprint + 14 * tuck;
            for (int i = 0; i < leftFingers.Length; i++)
                leftFingers[i].localRotation = Quaternion.AngleAxis(curl * (.55f + .15f * i), Vector3.right);
        }
    }
}
