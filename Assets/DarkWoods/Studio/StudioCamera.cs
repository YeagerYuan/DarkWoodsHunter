using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkWoods
{
    // Configure only the camera created by this room's Arena, after HarbourView.
    [DisallowMultipleComponent, DefaultExecutionOrder(170)]
    public sealed class StudioCamera : MonoBehaviour
    {
        public ScriptableRendererData studioRenderer;
        public Renderer floor;
        static readonly int LeftFoot = Shader.PropertyToID("_LeftFoot");
        static readonly int RightFoot = Shader.PropertyToID("_RightFoot");
        Transform left, right;
        MaterialPropertyBlock contact;
        Hunter player;

        void Start()
        {
            player = Hunter.Current;
            if (!player || !player.InStudio || player.gameObject.scene != gameObject.scene) return;
            player.rangePreview = gameObject.AddComponent<StudioRange>();
            player.rangePreview.Open(player);
            // Sample the actual animated ankles after the body rig has been bound.
            if (floor)
            {
                foreach (var bone in player.GetComponentsInChildren<Transform>(true))
                {
                    if (bone.name == "L_Foot") left = bone;
                    if (bone.name == "R_Foot") right = bone;
                }
                if (left && right) contact = new MaterialPropertyBlock();
            }
            var eye = player.eye;
            eye.farClipPlane = 48f;
            var data = eye.GetUniversalAdditionalCameraData();
            if (!studioRenderer ||
                GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset pipeline) return;
            var list = pipeline.rendererDataList;
            for (int i = 0; i < list.Length; ++i)
            {
                if (list[i] != studioRenderer) continue;
                // The room has baked ambient occlusion, no refraction and no depth-based effects.
                // Keep the three first-person passes for the hands, flash and shield.
                data.SetRenderer(i);
                player.ApplyStudioRenderer(i);
                data.requiresColorTexture = false;
                data.requiresDepthTexture = false;
                return;
            }
        }

        static Vector4 ContactPoint(Transform ankle)
        {
            var p = ankle.position;
            return new Vector4(p.x, p.z, Mathf.Clamp01((.37f - p.y) / .24f), 0);
        }

        void LateUpdate()
        {
            if (contact == null || !floor || !left || !right) return;
            contact.SetVector(LeftFoot, ContactPoint(left));
            contact.SetVector(RightFoot, ContactPoint(right));
            floor.SetPropertyBlock(contact);
        }

        void OnDisable()
        {
            if (floor && contact != null) floor.SetPropertyBlock(null);
        }
    }
}
