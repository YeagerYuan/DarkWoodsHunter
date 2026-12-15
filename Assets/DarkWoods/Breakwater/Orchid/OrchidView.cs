using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DarkWoods
{
    [RequireComponent(typeof(Animator))]
    [DefaultExecutionOrder(180)]
    public sealed class OrchidView : MonoBehaviour
    {
        [SerializeField] AnimationClip idle, walk, run, fire;
        [SerializeField] Transform pulse;
        [SerializeField] OrchidFraming framing;
        [SerializeField] Material finish, arms, originalFinish, originalArms;
        OrchidPose pose;
        internal OrchidPose Pose
        {
            get => pose;
            set
            {
                if (pose.originalMaterials != value.originalMaterials)
                    SwitchMaterials(value.originalMaterials);
                pose = value;
            }
        }

        void SwitchMaterials(bool original)
        {
            // Only remap the single-material shell and arms. Keep both FX renderers intact.
            foreach (var part in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var current = part.sharedMaterial;
                if (current == finish || current == originalFinish)
                    part.sharedMaterial = original ? originalFinish : finish;
                else if (current == arms || current == originalArms)
                    part.sharedMaterial = original ? originalArms : arms;
            }
        }

        internal enum Preview { Off, Still, Idle, Walk, Run, Fire }
        internal Preview Motion { get; private set; }
        float previewStart;
        Vector3 anchor;
        public Vector3 PulseOrigin => pulse.position;

        Hunter owner;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationLayerMixerPlayable layers;
        AnimationClipPlayable impulse;
        float gait, moving, sprint, shotTime;
        bool pendingShot;
        Quaternion previousLook;
        Vector3 followOffset, followVelocity;
        float forwardSpeed;

        void OnEnable()
        {
            owner = GetComponentInParent<Hunter>();
            if (!owner) return;
            owner.WeaponFired += OnFire;
            var animator = GetComponent<Animator>();
            graph = PlayableGraph.Create("Orchid");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, 3);
            // Fire frame 0 is the additive reference pose in the FBX importer.
            // Keep the same stride and hand position through the entire gesture.
            layers = AnimationLayerMixerPlayable.Create(graph, 2);
            impulse = AnimationClipPlayable.Create(graph, fire);
            graph.Connect(mixer, 0, layers, 0);
            graph.Connect(impulse, 0, layers, 1);
            layers.SetLayerAdditive(1, true);
            layers.SetInputWeight(0, 1);
            layers.SetInputWeight(1, 0);
            AnimationPlayableOutput.Create(graph, "View", animator).SetSourcePlayable(layers);
            Connect(0, idle);
            Connect(1, walk);
            Connect(2, run);
            mixer.SetInputWeight(0, 1);
            // A uniform view-model scale preserves both the forearm profile and normals.
            transform.localScale = .4f * Vector3.one;
            graph.Play();
            graph.Evaluate(0);
            // A fixed reference from the idle pose prevents the pivot from chasing each stride.
            Vector3 centre = (pulse.parent.position + pulse.position) * .5f;
            anchor = transform.InverseTransformPoint(centre) * .4f;
            Pose = framing ? framing.Read() : default;
            ShowMotion(Preview.Off);
        }

        void Connect(int index, AnimationClip clip)
        {
            graph.Connect(AnimationClipPlayable.Create(graph, clip), 0, mixer, index);
        }

        void OnDisable()
        {
            if (owner)
            {
                owner.WeaponFired -= OnFire;
                if (Motion != Preview.Off) owner.CancelFraming();
            }
            if (graph.IsValid()) graph.Destroy();
        }

        void OnFire() => pendingShot = true;

        internal bool SavePose() => framing && framing.Save(Pose);

        internal void ShowMotion(Preview motion)
        {
            Motion = motion;
            previewStart = Time.unscaledTime;
            moving = sprint = gait = 0;
            shotTime = fire.length;
            pendingShot = false;
            ResetFollow();
        }

        void ResetFollow()
        {
            previousLook = owner.eye.transform.rotation;
            forwardSpeed = owner.LocalMoveVelocity.z;
            followOffset = followVelocity = Vector3.zero;
        }

        // Move the whole rig in camera space. Never rotate the sight line or the camera.
        Vector3 Follow(float dt, float speed)
        {
            Quaternion look = owner.eye.transform.rotation;
            Vector3 turn = (Quaternion.Inverse(previousLook) * look) * Vector3.forward;
            if (dt <= 0) return followOffset;
            if (dt > .1f || turn.z < .85f)
            {
                ResetFollow();
                return Vector3.zero;
            }
            previousLook = look;
            // The speed difference vanishes at steady pace, leaving the authored stride intact.
            forwardSpeed = Mathf.Lerp(forwardSpeed, speed, 1 - Mathf.Exp(-dt / .105f));
            Vector3 target = new Vector3(-turn.x * .0012f / dt, -turn.y * .0009f / dt,
                (forwardSpeed - speed) * .00085f);
            followOffset = Vector3.SmoothDamp(followOffset, Vector3.ClampMagnitude(target, .0035f),
                ref followVelocity, .078f, Mathf.Infinity, dt);
            return followOffset;
        }

        void LateUpdate()
        {
            if (!owner || !graph.IsValid()) return;
            float dt = Time.deltaTime;
            Vector3 velocity = owner.LocalMoveVelocity;
            if (Motion != Preview.Off)
            {
                // Sample the same graph without changing world time or issuing gameplay events.
                float t = Motion == Preview.Still ? 0 : Time.unscaledTime - previewStart;
                bool running = Motion == Preview.Run;
                float stride = running ? run.length : walk.length;
                float flash = Motion == Preview.Fire ? Mathf.Min(t % 1.25f, fire.length) : fire.length;
                Sample(t, (t % stride) / stride, running || Motion == Preview.Walk ? 1 : 0,
                    running ? 1 : 0, flash, Vector3.zero);
                return;
            }

            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            bool stepping = !owner.Sliding && speed > .15f && owner.Grounded;
            moving = Mathf.MoveTowards(moving, stepping ? 1 : 0, 8 * dt);
            sprint = Mathf.MoveTowards(sprint, stepping && owner.IsSprinting ? 1 : 0, 6 * dt);
            float moveWeight = Mathf.SmoothStep(0, 1, moving);
            float runWeight = Mathf.SmoothStep(0, 1, sprint);
            // Walk and run start with the same foot. Preserve phase across speed changes.
            float strideTime = Mathf.Lerp(walk.length, run.length, runWeight);
            float reference = Mathf.Lerp(owner.WalkReferenceSpeed, owner.balance.持枪走跑蹲.y, runWeight);
            float rate = Mathf.Clamp(speed / Mathf.Max(.1f, reference), .55f, 1.3f);
            if (moving > 0) gait = Mathf.Repeat(gait + dt * rate / strideTime, 1);

            // Sample the short light pulse on the event frame, even at low frame rates.
            shotTime = pendingShot ? 2f / fire.frameRate : Mathf.Min(shotTime + dt, fire.length);
            pendingShot = false;
            Sample(Time.time, gait, moveWeight, runWeight, shotTime, Follow(dt, velocity.z));
        }

        void Sample(float time, float phase, float moveWeight, float runWeight, float impulseTime, Vector3 follow)
        {
            float kick = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.24f, fire.length, impulseTime));
            mixer.GetInput(0).SetTime(time % idle.length);
            mixer.GetInput(1).SetTime(phase * walk.length);
            mixer.GetInput(2).SetTime(phase * run.length);
            impulse.SetTime(impulseTime);
            mixer.SetInputWeight(0, 1 - moveWeight);
            mixer.SetInputWeight(1, moveWeight * (1 - runWeight));
            mixer.SetInputWeight(2, moveWeight * runWeight);
            layers.SetInputWeight(1, kick);
            graph.Evaluate(0);
            float narrow = Mathf.InverseLerp(16f / 9f, 4f / 3f, owner.eye.aspect);
            Pose.Apply(transform, owner.eye, anchor, Vector3.left * (.014f * narrow), follow);
        }
    }
}
