using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    // Runs only for the alternate harbour scheme. Preview can sample any source take
    // directly, without driving attacks, movement, camera, audio or the shield.
    internal sealed class FppKnifePlayer
    {
        readonly FppKnifeSet set;
        readonly GameObject rig;
        readonly AnimationClip idle, walk, run, draw, inspect;
        readonly AnimationClip sprintIn, sprintLoop, sprintOut, jumpIn, jumpLoop, land;
        readonly AnimationClip blockIn, blockLoop, blockOut, left, right, fastLeft, fastRight;
        readonly Transform[] joints;
        readonly Vector3[] previousPositions;
        readonly Quaternion[] previousRotations;
        AnimationClip current;
        float start, blendTime, lastAttack;
        bool grounded;
        float Elapsed => Time.time - start;

        internal FppKnifePlayer(FppKnifeSet set, GameObject rig, SkinnedMeshRenderer skin, AnimationClip inspect)
        {
            this.set = set;
            this.rig = rig;
            this.inspect = inspect;
            idle = set.Find("idle_breathing");
            walk = set.Find("walk");
            run = set.Find("run");
            draw = set.Find("select");
            sprintIn = set.Find("sprint_in");
            sprintLoop = set.Find("sprint_loop");
            sprintOut = set.Find("sprint_out");
            jumpIn = set.Find("jump_in");
            jumpLoop = set.Find("jump_loop");
            land = set.Find("jump_out");
            blockIn = set.Find("block_in");
            blockLoop = set.Find("block_loop");
            blockOut = set.Find("block_out");
            left = set.Find("attack_swing_left_01");
            right = set.Find("attack_swing_right_01");
            fastLeft = set.Find("attack_swing_fast_left_02");
            fastRight = set.Find("attack_swing_fast_right_02");
            var paths = new HashSet<Transform>();
            foreach (var bone in skin.bones)
                for (var joint = bone; joint && joint != rig.transform; joint = joint.parent)
                    paths.Add(joint);
            joints = new Transform[paths.Count];
            paths.CopyTo(joints);
            previousPositions = new Vector3[joints.Length];
            previousRotations = new Quaternion[joints.Length];
            Reset(true);
        }

        internal void Reset(bool drawing)
        {
            lastAttack = float.NegativeInfinity;
            grounded = true;
            Begin(drawing ? draw : idle, 0);
        }

        void Begin(AnimationClip clip, float transition)
        {
            if (transition > 0)
                for (int i = 0; i < joints.Length; i++)
                {
                    previousPositions[i] = joints[i].localPosition;
                    previousRotations[i] = joints[i].localRotation;
                }
            current = clip;
            start = Time.time;
            blendTime = transition;
        }

        internal float Attack(bool reverse, out float contact)
        {
            bool quick = Time.time - lastAttack < .8f;
            var clip = quick ? (reverse ? fastRight : fastLeft) : (reverse ? right : left);
            lastAttack = Time.time;
            Begin(clip, .045f);
            contact = set.Impact(clip);
            return clip.length;
        }

        AnimationClip Select(Hunter player, bool inspecting)
        {
            bool finished = Elapsed >= current.length;
            if (player.guard)
            {
                if (current == blockLoop || (current == blockIn && finished)) return blockLoop;
                return blockIn;
            }
            if (inspecting) return inspect;
            if (!finished && (current == draw || current == left || current == right ||
                current == fastLeft || current == fastRight)) return current;
            if (current == blockIn || current == blockLoop || (current == blockOut && !finished)) return blockOut;
            if (!player.Grounded)
            {
                // The source has a long settling tail. At frame 8 the hand is already
                // near the airborne pose, well before a normal harbour jump lands.
                if (current == jumpLoop || (current == jumpIn && Elapsed >= 8f / jumpIn.frameRate)) return jumpLoop;
                return jumpIn;
            }
            if (!grounded || (current == land && !finished)) return land;
            if (player.IsSprinting && !player.Sliding)
            {
                if (current == sprintLoop || (current == sprintIn && finished)) return sprintLoop;
                return sprintIn;
            }
            if (current == sprintIn || current == sprintLoop || (current == sprintOut && !finished)) return sprintOut;
            var speed = player.LocalMoveVelocity.sqrMagnitude;
            if (player.Sliding || speed <= .15f * .15f) return idle;
            return speed < 3f * 3f ? walk : run;
        }

        internal void Sample(Hunter player, float inspectPhase)
        {
            var next = Select(player, inspectPhase < 1);
            grounded = player.Grounded;
            if (current != next) Begin(next, .095f);
            bool loop = current == idle || current == walk || current == run || current == sprintLoop ||
                        current == jumpLoop || current == blockLoop;
            float seconds = current == inspect ? inspectPhase * inspect.length : Elapsed;
            current.SampleAnimation(rig, loop ? Mathf.Repeat(seconds, current.length) : Mathf.Min(seconds, current.length));
            if (Elapsed >= blendTime) return;
            float t = Mathf.SmoothStep(0, 1, Elapsed / blendTime);
            for (int i = 0; i < joints.Length; i++)
                joints[i].SetLocalPositionAndRotation(
                    Vector3.Lerp(previousPositions[i], joints[i].localPosition, t),
                    Quaternion.Slerp(previousRotations[i], joints[i].localRotation, t));
        }
    }
}
