using UnityEngine;

namespace DarkWoods.Studio
{
    // Keep original source numbers for both gameplay and the studio list.
    public enum KnifeClip
    {
        Idle = 1, Inspect = 3, Draw = 4, Walk = 6, Run = 7, SprintIn = 8, Sprint = 9, SprintOut = 10,
        Jump = 11, Air = 12, Land = 13, Left = 17, Right = 18, FastLeft = 26, FastRight = 27,
        HeavyLeft = 38, HeavyRight = 39, HeavyDown = 40
    }

    // The forearms and free hand use camera-space samples. The grip and all
    // right fingers are children of the wrist, even during interrupted cuts.
    public sealed class StudioKnifeRig : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Take
        {
            public KnifeClip id;
            public int frames;
            public Pose[] keys;
            public float Length => (frames - 1) / 30f;
        }

        public Transform[] joints;
        public Take[] takes;
        public SkinnedMeshRenderer armour;

        public Vector3 emitter;

        internal Take Find(KnifeClip id)
        {
            foreach (var take in takes)
                if (take.id == id) return take;
            throw new System.ArgumentOutOfRangeException(nameof(id));
        }

        internal void Sample(Take take, float seconds, Pose[] from = null, float mix = 1)
        {
            float frame = Mathf.Clamp(seconds * 30f, 0, take.frames - 1);
            int first = Mathf.Min((int)frame, take.frames - 2);
            float t = frame - first;
            int offset = first * joints.Length;
            for (int i = 0; i < joints.Length; i++)
            {
                var a = take.keys[offset + i];
                var b = take.keys[offset + i + joints.Length];
                var position = Vector3.Lerp(a.position, b.position, t);
                var rotation = Quaternion.Slerp(a.rotation, b.rotation, t);
                if (mix < 1)
                {
                    position = Vector3.Lerp(from[i].position, position, mix);
                    rotation = Quaternion.Slerp(from[i].rotation, rotation, mix);
                }
                joints[i].SetLocalPositionAndRotation(position, rotation);
            }
        }
    }
}
