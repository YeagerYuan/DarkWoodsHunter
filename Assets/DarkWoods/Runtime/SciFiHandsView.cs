using UnityEngine;

namespace DarkWoods
{
    // Sample the original FBX hierarchy in seconds, including the finger tracks.
    // The prefab contains the demo camera offset and the hand_r socket pose.
    public sealed class SciFiHandsView : MonoBehaviour
    {
        [SerializeField] GameObject rig;
        [SerializeField] AnimationClip draw, idle, walk, run, takeoff, airborne, land;
        [SerializeField] AnimationClip inspect, cross, back, heavy, block;

        AnimationClip current;
        HarbourKnifeHands harbour;
        FppKnifePlayer alternate;
        bool UseFpp => alternate != null && harbour && harbour.UseFpp;
        float started;
        float Elapsed => Time.time - started;
        internal float InspectDuration => inspect.length;

        internal AnimationClip[] PreviewClips => new[] {
            idle, draw, walk, run, takeoff, airborne, land, block, inspect, cross, back, heavy
        };
        internal float ContactDelay { get; private set; }

        internal void Bind()
        {
            // Standalone players require an Animator on the non-legacy sampling root.
            if (!rig.TryGetComponent<Animator>(out _)) rig.AddComponent<Animator>();
            harbour = GetComponent<HarbourKnifeHands>();
            if (harbour && harbour.HasFpp)
                alternate = new FppKnifePlayer(harbour.Animations, rig, GetComponent<SkinnedMeshRenderer>(), inspect);
            StartClip(draw);
        }

        internal void ReturnToIdle()
        {
            StartClip(idle);
            alternate?.Reset(false);
        }

        internal float Gesture(bool strong, bool reverse)
        {
            if (UseFpp)
            {
                float duration = alternate.Attack(reverse, out float contact);
                ContactDelay = contact;
                return duration;
            }
            ContactDelay = 0;
            StartClip(strong ? heavy : reverse ? back : cross);
            return current.length;
        }

        void StartClip(AnimationClip clip)
        {
            current = clip;
            started = Time.time;
        }

        AnimationClip Select(Hunter player, bool inspecting)
        {
            if (player.guard) return block;
            if (inspecting) return inspect;
            if (Elapsed < current.length && (current == draw || current == cross ||
                current == back || current == heavy)) return current;

            if (!player.Grounded)
            {
                if (current == airborne || (current == takeoff && Elapsed >= takeoff.length))
                    return airborne;
                return takeoff;
            }
            if (current == takeoff || current == airborne || (current == land && Elapsed < land.length))
                return land;
            if (player.Sliding || player.LocalMoveVelocity.sqrMagnitude <= .15f * .15f) return idle;
            return player.IsSprinting || player.Dashing ? run : walk;
        }

        internal void Sample(Hunter player, float inspectPhase)
        {
            if (player.ThirdPersonPreview) return;
            if (harbour && harbour.SamplePreview(rig)) return;
            if (UseFpp)
            {
                alternate.Sample(player, inspectPhase);
                return;
            }
            var next = Select(player, inspectPhase < 1);
            if (next != current) StartClip(next);
            // The F timer uses inspect.length. Share its clock for back-to-back inspections.
            float seconds = current == inspect ? inspectPhase * inspect.length : Elapsed;
            bool loop = current == idle || current == walk || current == run || current == airborne || current == block;
            current.SampleAnimation(rig, loop ? Mathf.Repeat(seconds, current.length) : Mathf.Min(seconds, current.length));
        }
    }
}
