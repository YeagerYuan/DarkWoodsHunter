using UnityEngine;

namespace DarkWoods
{
    // Baked in the prefab's camera space. The right fingers and prop keep their
    // shared contact pose. The clip owns both arm chains and the left fingers.
    [System.Serializable]
    internal sealed class UTLClips
    {
        public AnimationClip draw, idle, walk, run, takeoff, airborne, land;
        public AnimationClip inspect, cross, back, heavy, block;

        public bool Complete => draw && idle && walk && run && takeoff && airborne && land
            && inspect && cross && back && heavy && block;

        Transform[] bones;
        Pose[] previous;
        AnimationClip current, gesture;
        float gestureStart, stride, airTime, landing, transition, fade;
        bool restart;

        public void Bind(Transform[] rig)
        {
            bones = rig;
            previous = new Pose[rig.Length];
            Reset();
        }

        public void Reset()
        {
            current = gesture = null;
            stride = airTime = landing = fade = 0f;
            restart = false;
        }

        public void Gesture(bool strong, bool reverse)
        {
            gesture = strong ? heavy : reverse ? back : cross;
            restart = current == gesture;
            gestureStart = Time.time;
        }

        public void Sample(GameObject view, Hunter player, float remaining, float inspection,
            float dt, bool moving, float speed)
        {
            if (!player.Grounded)
            {
                airTime += dt;
                landing = 0;
            }
            else
            {
                if (airTime > .12f) landing = .32f;
                airTime = 0;
                landing = Mathf.Max(0, landing - dt);
            }

            float elapsed = Time.time - gestureStart;
            float duration = gesture == heavy ? .64f : .57f;
            if (elapsed >= duration || player.guard || inspection < 1) gesture = null;

            if (remaining > 0) Play(view, draw, 1 - remaining);
            else if (player.guard) Play(view, block, Time.time / block.length);
            else if (inspection < 1) Play(view, inspect, inspection, .08f);
            else if (gesture) Play(view, gesture, elapsed / duration, .055f);
            else if (airTime > 0)
            {
                const float lift = .31f;
                if (airTime < lift) Play(view, takeoff, airTime / lift, .08f);
                else Play(view, airborne, (airTime - lift) / airborne.length);
            }
            else if (landing > 0) Play(view, land, 1 - landing / .32f, .09f);
            else if (moving)
            {
                bool fast = player.IsSprinting || player.Dashing;
                var clip = fast ? run : walk;
                float pace = speed / Mathf.Max(.1f, player.WalkReferenceSpeed * (fast ? 1.5f : 1f));
                stride = Mathf.Repeat(stride + dt * Mathf.Clamp(pace, .55f, 1.2f) / clip.length, 1);
                Play(view, clip, stride);
            }
            else Play(view, idle, Time.time / idle.length);
        }

        void Play(GameObject view, AnimationClip clip, float phase, float blendTime = .14f)
        {
            // Capture the displayed pose when interrupted, including a partial fade.
            if (clip != current || restart)
            {
                restart = false;
                fade = current ? 1 : 0;
                transition = blendTime;
                if (current)
                    for (int i = 0; i < bones.Length; i++)
                        previous[i] = new Pose(bones[i].localPosition, bones[i].localRotation);
                current = clip;
            }
            clip.SampleAnimation(view, clip.length * (clip.isLooping ? Mathf.Repeat(phase, 1) : Mathf.Clamp01(phase)));
        }

        public void Blend(float dt)
        {
            if (fade <= 0) return;
            fade = Mathf.Max(0, fade - dt / transition);
            float t = Mathf.SmoothStep(0, 1, fade);
            for (int i = 0; i < bones.Length; i++)
            {
                Transform joint = bones[i];
                joint.SetLocalPositionAndRotation(Vector3.Lerp(joint.localPosition, previous[i].position, t),
                    Quaternion.Slerp(joint.localRotation, previous[i].rotation, t));
            }
        }
    }
}
