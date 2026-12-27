using UnityEngine;

namespace DarkWoods.Studio
{
    // Camera-space animation only. A Hunter owns the controller, inventory and shot clock.
    [DisallowMultipleComponent]
    public sealed class KV2Rig : MonoBehaviour
    {
        public const int ViewLayer = 8; // FirstPersonOverlay
        public const int Mask = 1 << ViewLayer;
        public const float VerticalFov = 55f;
        public const int Gun = 0, Magazine = 1, Trigger = 2, Sight = 3, FirstBone = 4;
        public enum Take { Poses, Draw, Reload, Run, Tactical, Slide, Guard }
        public enum Anchor { Ready=1, Breathe, StepL, StepR, Fire, Kick, Flight, Land }

        // The red and blue slots reuse one live rig per weapon, including its optic.
        internal bool RedChannel { get; set; }
        internal bool ProbePortLight { get; set; }
        public Transform[] nodes;
        public AnimationClip[] clips;
        public Renderer indicator;
        public Material flashMaterial, fieldMaterial;
        public Vector3 muzzleLocal, emitter;
        public Mesh[] plates;
        public Material[] plateMaterials;
        public float[] energy;
        public Vector3[] fingerPositions;
        public Quaternion[] fingerRotations;
        public Vector3 Muzzle => nodes[Gun].TransformPoint(muzzleLocal);

        public float Energy(float frame)
        {
            float x = Mathf.Clamp(frame - 1, 0, energy.Length - 1);
            int i = Mathf.Min((int)x, energy.Length - 2);
            return Mathf.Lerp(energy[i], energy[i + 1], x - i);
        }

        // Frames in the Blender source start at 1.
        public void Sample(Take take, float frame) => Sample((int)take, frame);

        internal void Sample(int index, float frame)
        {
            var clip = clips[index];
            clip.SampleAnimation(gameObject, Mathf.Clamp((frame - 1f) / clip.frameRate, 0f, clip.length));
        }
    }
}
