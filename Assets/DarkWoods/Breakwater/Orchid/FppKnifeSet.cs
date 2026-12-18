using UnityEngine;

namespace DarkWoods
{
    // The clip array also defines the display order. Gameplay uses the source names.
    public sealed class FppKnifeSet : ScriptableObject
    {
        public AnimationClip[] clips;
        public string[] labels;
        public float[] impactTimes;
        public Vector3 knifePosition, knifeScale;
        public Quaternion knifeRotation;

        internal AnimationClip Find(string id) => System.Array.Find(clips, c => c.name == id);
        internal float Impact(AnimationClip clip) => impactTimes[System.Array.IndexOf(clips, clip)];
    }
}
