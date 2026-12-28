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
        [SerializeField] Renderer pistolBody;
        [SerializeField] Material blueFinish, blueOriginalFinish;
        [SerializeField] Mesh characterArms;
        [SerializeField] Material characterSkin;
        [SerializeField] GameObject rifleTemplate;
        [SerializeField] Mesh rifleCharacterArms;
        [SerializeField] Mesh pistolArms04, rifleArms04;
        [SerializeField] Material skin04;
        SkinnedMeshRenderer handRenderer;
        Mesh mechanicalArms;
        Bounds mechanicalBounds;
        Renderer[] pistolRenderers;
        RiflePreview rifle;
        OrchidViews views;
        // Only the red pistol exposes the framing controls and optional rifle preview.
        internal bool CanFrame => owner && owner.slot == 0 && owner.SupportsOrchidFraming;
        internal bool HasMuzzleFlash => !views.previewRifle;
        internal bool HasRifle => CanFrame && rifleTemplate && rifleCharacterArms && characterSkin;
        internal bool HasCharacterHands => views.previewRifle ? HasRifle :
            handRenderer && mechanicalArms && characterArms && characterSkin;
        internal bool HasArms04 => skin04 && (views.previewRifle ? rifleArms04 : pistolArms04);
        internal bool InStudio => owner && owner.InStudio;
        internal OrchidHandModel ActiveHands
        {
            get
            {
                if (dockGlove) return OrchidHandModel.Mechanical;
                var model = Pose.ResolveHands(owner && owner.UsesHarbourRig, InStudio);
                if (model == OrchidHandModel.Arms04 && HasArms04) return model;
                return model != OrchidHandModel.Mechanical && HasCharacterHands
                    ? OrchidHandModel.Sleeves : OrchidHandModel.Mechanical;
            }
        }

        internal OrchidViews Views
        {
            get => views;
            set
            {
                if (!HasRifle) value.previewRifle = false;
                views = value;
                if (views.previewRifle && rifle == null)
                    rifle = new RiflePreview(Instantiate(rifleTemplate, transform, false));
                foreach (var part in pistolRenderers) part.forceRenderingOff = views.previewRifle;
                if (rifle != null) rifle.Root.gameObject.SetActive(views.previewRifle);
                ApplyAppearance();
            }
        }

        internal OrchidPose Pose
        {
            get => views.Current;
            set
            {
                bool refresh = value.studioHands != Pose.studioHands || value.harbourHands != Pose.harbourHands ||
                    value.characterHands != Pose.characterHands ||
                    value.originalMaterials != Pose.originalMaterials;
                views.Current = value;
                if (refresh) ApplyAppearance();
            }
        }

        void ApplyAppearance()
        {
            var model = ActiveHands;
            Mesh mesh = null;
            Material skin = null;
            if (model == OrchidHandModel.Arms04)
            {
                mesh = views.previewRifle ? rifleArms04 : pistolArms04;
                skin = skin04;
            }
            else if (model == OrchidHandModel.Sleeves)
            {
                mesh = views.previewRifle ? rifleCharacterArms : characterArms;
                skin = characterSkin;
            }
            if (views.previewRifle)
            {
                rifle.SetHands(mesh, skin);
                return;
            }
            SwitchFinish(Pose.originalMaterials);
            SwitchHands(mesh, skin);
        }

        Material dockGlove, dockRed, dockBlue;
        void Awake()
        {
            if (gameObject.scene.name == "修普诺斯港" || gameObject.scene.name == "修普诺斯港（原版）" || HypnosTransit.FromPort(gameObject.scene))
            {
                dockGlove = Resources.Load<Material>("PortWorkGlove");
                dockRed = Resources.Load<Material>("PortRed");
                dockBlue = Resources.Load<Material>("PortBlue");
                FitStormCuffs();
            }
            // Cache the prefab mesh once. The mount is disabled and re-enabled for camera changes.
            pistolRenderers = GetComponentsInChildren<Renderer>(true);
            foreach (var part in pistolRenderers)
            {
                if (part.name != "Arms" || !(part is SkinnedMeshRenderer skin)) continue;
                handRenderer = skin;
                mechanicalArms = skin.sharedMesh;
                mechanicalBounds = skin.localBounds;
                break;
            }
        }

        // Local to the port. The sleeve axis runs from the wrist towards the elbow in metres.
        void FitStormCuffs()
        {
            var cuff = Resources.Load<GameObject>("PortCuff");
            if (!cuff) return;
            var rig = GetComponentsInChildren<Transform>(true);
            foreach (var side in new[] { "Left_", "Right_" })
            {
                var elbow = System.Array.Find(rig, t => t.name == side + "LowerArm");
                var hand = System.Array.Find(rig, t => t.name == side + "Hand");
                if (!hand || !elbow) continue;
                var rest = elbow.InverseTransformPoint(hand.position);
                if (rest.sqrMagnitude < .0000001f) continue;
                var sleeve = Instantiate(cuff, elbow, false);
                sleeve.name = side + "StormCuff";
                sleeve.transform.localPosition = rest;
                sleeve.transform.localRotation = Quaternion.FromToRotation(Vector3.up, -rest.normalized);
                sleeve.transform.localScale = Vector3.one * (rest.magnitude / .240363f);
                foreach (var part in sleeve.GetComponentsInChildren<Renderer>(true))
                {
                    part.gameObject.layer = gameObject.layer;
                    part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    part.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                }
            }
        }

        void SwitchHands(Mesh mesh, Material material)
        {
            if (!handRenderer || !mechanicalArms) return;
            // All three meshes share the rig. Switching must leave the running graph intact.
            if (!mesh)
            {
                mesh = mechanicalArms;
                material = dockGlove ? dockGlove : Pose.originalMaterials ? originalArms : arms;
            }
            if (handRenderer.sharedMesh != mesh)
            {
                handRenderer.sharedMesh = mesh;
                if (mesh == mechanicalArms) handRenderer.localBounds = mechanicalBounds;
            }
            if (material) handRenderer.sharedMaterial = material;
        }

        void SwitchFinish(bool original)
        {
            if (dockRed && dockBlue)
            {
                pistolBody.sharedMaterial = owner.slot == 1 ? dockBlue : dockRed;
                return;
            }
            pistolBody.sharedMaterial = owner.slot == 1
                ? (original ? blueOriginalFinish : blueFinish)
                : (original ? originalFinish : finish);
        }

        internal enum Preview { Off, Still, Idle, Walk, Run, Fire }
        internal Preview Motion { get; private set; }
        float previewStart;
        Vector3 anchor, restPosition;
        Quaternion restRotation;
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
            restPosition = transform.InverseTransformPoint(pulse.parent.position);
            restRotation = Quaternion.Inverse(transform.rotation) * pulse.parent.rotation;
            Views = framing ? framing.Read() : default;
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

        internal bool SavePose() => framing && framing.Save(Views);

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
            if (owner.Reconstructing)
            {
                moving = sprint = gait = 0;
                ResetFollow();
                Sample(0, 0, 0, 0, fire.length, Vector3.zero);
                return;
            }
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
            var inertia = Follow(dt, velocity.z);
            if (dockGlove)
            {
                // The shoulder absorbs a footfall before the muzzle settles. Never move the camera or the aim ray.
                float phase = gait * Mathf.PI * 2f;
                float amount = moveWeight * Mathf.Lerp(.00285f, .0041f, runWeight) * Mathf.Clamp01(speed / reference);
                inertia += new Vector3(Mathf.Sin(phase + .24f), .79f * Mathf.Sin(2 * phase - .45f),
                    .32f * Mathf.Cos(2 * phase)) * amount;
            }
            Sample(Time.time, gait, moveWeight, runWeight, shotTime, inertia);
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
            if (views.previewRifle)
            {
                // Retain the authored gait and follow motion without inheriting the pistol's saved offsets.
                Vector3 delta = transform.InverseTransformPoint(pulse.parent.position) - restPosition;
                Quaternion turn = Quaternion.Inverse(transform.rotation) * pulse.parent.rotation * Quaternion.Inverse(restRotation);
                rifle.Sample(delta, turn);
                Pose.Apply(transform, owner.eye, rifle.Anchor, Vector3.left * (.021f * narrow), follow);
            }
            else Pose.Apply(transform, owner.eye, anchor, Vector3.left * (.014f * narrow), follow);
        }

        // The visual subtree contains only the template's posed arm skeleton and renderers.
        // Gameplay, inventory and the camera remain owned by the harbour player.
        sealed class RiflePreview
        {
            public readonly Transform Root;
            public readonly Vector3 Anchor;
            readonly SkinnedMeshRenderer hands;
            readonly Mesh robotMesh;
            readonly Material robotMaterial;
            readonly Bounds bounds;
            readonly Quaternion orientation = Quaternion.Inverse(Quaternion.Euler(-3.1f, 16.5f, 6f));
            readonly Vector3 centre = new Vector3(.14f, 1.2f, .56f);

            public RiflePreview(GameObject model)
            {
                Root = model.transform;
                hands = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
                robotMesh = hands.sharedMesh;
                robotMaterial = hands.sharedMaterial;
                bounds = hands.localBounds;
                Vector3 eye = new Vector3(-.19f, 1.306f, .067f);
                Anchor = orientation * (centre - eye) * Root.parent.localScale.x;
            }

            public void SetHands(Mesh mesh, Material skin)
            {
                hands.sharedMesh = mesh ? mesh : robotMesh;
                hands.sharedMaterial = skin ? skin : robotMaterial;
                hands.localBounds = bounds;
            }

            public void Sample(Vector3 shift, Quaternion swing)
            {
                Quaternion turn = Quaternion.Slerp(Quaternion.identity, swing, .55f) * orientation;
                Vector3 position = Anchor / Root.parent.localScale.x + shift * .7f;
                Root.SetLocalPositionAndRotation(position - turn * centre, turn);
            }
        }
    }
}