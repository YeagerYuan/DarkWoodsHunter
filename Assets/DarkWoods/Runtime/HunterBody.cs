using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    [DefaultExecutionOrder(20)]
    public class HunterBody : MonoBehaviour
    {
        const string BodyResourcePath = "PlayerThirdPersonBody";

        static readonly int HashSpeed = Animator.StringToHash("Speed");
        static readonly int HashSprinting = Animator.StringToHash("Sprinting");
        static readonly int HashUpstairs = Animator.StringToHash("Upstairs");
        static readonly int HashGrounded = Animator.StringToHash("Grounded");
        static readonly int HashMoveScale = Animator.StringToHash("MoveScale");
        static readonly int HashJump = Animator.StringToHash("Jump");
        static readonly int HashFire = Animator.StringToHash("Fire");

        Hunter hunter;
        GameObject bodyInstance;
        Animator animator;
        Renderer[] bodyRenderers = System.Array.Empty<Renderer>();

        float smoothSpeed;
        float upstairsHoldTimer;
        float lastFireTriggerTime = -10f;
        bool lastShowFullBody;
        bool visibilityInitialized;

        public bool HasBody => bodyInstance != null;

        MolecularPrinter platform;
        internal void StandOnPrinter(MolecularPrinter printer) => platform = printer;

        void LateUpdate()
        {
            if (ReferenceEquals(platform, null) || !bodyInstance) return;
            float height = platform && platform.isActiveAndEnabled ? platform.FootHeight(transform.position) : 0;
            bodyInstance.transform.localPosition = Vector3.up * height;
            if (height <= 0) platform = null;
        }

        public void Bind(Hunter owner)
        {
            if (hunter == owner && bodyInstance) return;
            Unsubscribe();
            hunter = owner;
            if (hunter != null)
            {
                hunter.Jumped += OnHunterJumped;
                hunter.WeaponFired += OnHunterFired;
            }
            SpawnBody();
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        }

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            Unsubscribe();
        }

        void Unsubscribe()
        {
            if (hunter == null) return;
            hunter.Jumped -= OnHunterJumped;
            hunter.WeaponFired -= OnHunterFired;
        }

        void SpawnBody()
        {
            if (bodyInstance) return;
            var prefab = Resources.Load<GameObject>(BodyResourcePath);
            if (!prefab)
            {
                Debug.LogWarning($"[HunterBody] 未找到预制体 Resources/{BodyResourcePath}，请检查「兰」角色预制体的资源路径。");
                return;
            }

            bodyInstance = Instantiate(prefab, transform);
            bodyInstance.name = "第三人称角色模型";
            bodyInstance.transform.localPosition = Vector3.zero;
            bodyInstance.transform.localRotation = Quaternion.identity;
            bodyInstance.transform.localScale = Vector3.one;

            animator = bodyInstance.GetComponentInChildren<Animator>(true);
            if (animator)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            bodyRenderers = bodyInstance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                if (bodyRenderers[i] is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }

            visibilityInitialized = false;
            ApplyVisibility(hunter && hunter.ThirdPersonPreview);
        }

        void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (!hunter || bodyRenderers.Length == 0) return;
            // First-person eye renders ShadowsOnly (full live shadow, zero camera clip);
            // Third-person preview (V) and Scene/external cameras render the full cel-shaded body.
            bool showFullBody = (hunter.ThirdPersonPreview && hunter.Scope == 0) || (cam != hunter.eye && cam != hunter.StudioSniper?.Optic.Camera);
            ApplyVisibility(showFullBody);
        }

        void ApplyVisibility(bool showFullBody)
        {
            if (visibilityInitialized && lastShowFullBody == showFullBody) return;
            visibilityInitialized = true;
            lastShowFullBody = showFullBody;

            var mode = showFullBody ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                if (bodyRenderers[i]) bodyRenderers[i].shadowCastingMode = mode;
            }
        }

        void OnHunterJumped()
        {
            if (!animator || !animator.isActiveAndEnabled) return;
            animator.ResetTrigger(HashJump);
            animator.SetTrigger(HashJump);
        }

        void OnHunterFired()
        {
            if (!animator || !animator.isActiveAndEnabled) return;
            // Throttle re-trigger slightly for 900 RPM SMG so fire pose cycles cleanly instead of freezing on frame 0
            if (Time.time - lastFireTriggerTime < 0.14f) return;
            lastFireTriggerTime = Time.time;
            animator.ResetTrigger(HashFire);
            animator.SetTrigger(HashFire);
        }

        internal void StopMovement()
        {
            smoothSpeed = upstairsHoldTimer = 0;
            if (!animator || !animator.isActiveAndEnabled) return;
            animator.SetFloat(HashSpeed, 0);
            animator.SetBool(HashSprinting, false);
            animator.SetBool(HashUpstairs, false);
            animator.SetBool(HashGrounded, true);
            animator.ResetTrigger(HashJump);
            animator.ResetTrigger(HashFire);
            animator.Play("Base Layer.Idle", 0, 0);
        }

        void Update()
        {
            if (!hunter || !bodyInstance || !animator || hunter.Reconstructing) return;

            float dt = Time.deltaTime;
            bool frozen = hunter.Frozen;

            Vector3 localVel = frozen ? Vector3.zero : hunter.LocalMoveVelocity;
            float planarSpeed = new Vector2(localVel.x, localVel.z).magnitude;
            smoothSpeed = Mathf.Lerp(smoothSpeed, planarSpeed, 1f - Mathf.Exp(-14f * dt));

            float walkRef = Mathf.Max(0.5f, hunter.WalkReferenceSpeed);
            bool grounded = hunter.Grounded;
            bool sprinting = !frozen && (hunter.IsSprinting || hunter.Dashing || hunter.Sliding || smoothSpeed > walkRef * 1.18f);

            // Detect climbing stairs / slopes while grounded and moving forward/horizontally
            bool climbingNow = !frozen && grounded && planarSpeed > 0.6f && localVel.y > 0.45f;
            if (climbingNow) upstairsHoldTimer = 0.22f;
            else upstairsHoldTimer = Mathf.Max(0f, upstairsHoldTimer - dt);
            bool upstairs = upstairsHoldTimer > 0f && planarSpeed > 0.25f;

            // Scale walk playback proportionally to actual movement speed (handles crouch-walk & slow guard-walk naturally)
            float moveScale = Mathf.Clamp(smoothSpeed / walkRef, 0.55f, 1.35f);

            animator.SetFloat(HashSpeed, smoothSpeed);
            animator.SetBool(HashSprinting, sprinting);
            animator.SetBool(HashUpstairs, upstairs);
            animator.SetBool(HashGrounded, grounded);
            animator.SetFloat(HashMoveScale, moveScale);
        }
    }
}
