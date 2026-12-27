using UnityEngine;

namespace DarkWoods
{
    // Only the harbour UTL variant carries this component. Both skins use its 25 bone slots.
    [RequireComponent(typeof(SkinnedMeshRenderer))]
    public sealed class HarbourKnifeHands : MonoBehaviour
    {
        [SerializeField] OrchidFraming framing;
        [SerializeField] Mesh sleeveArms;
        [SerializeField] Material sleeveSkin;
        [SerializeField] FppKnifeSet fpp;
        [SerializeField] Transform blade;
        SciFiHandsView motion;
        Vector3 originalPosition, originalScale;
        Quaternion originalRotation;
        AnimationClip[] originals;
        AnimationClip preview;
        float previewStart;
        static readonly string[] OriginalLabels = {
            "待机", "拔刀", "行走", "奔跑", "起跳", "腾空", "落地", "格挡", "检视", "正手挥刀", "反手挥刀", "重击"
        };
        SkinnedMeshRenderer hands;
        Mesh arms04;
        Material skin04;
        Bounds bounds;
        bool inStudio;

        internal bool Sleeves => hands.sharedMesh == sleeveArms;
        internal bool HasFpp => blade && fpp && fpp.clips != null && fpp.clips.Length == 49;
        internal bool UseFpp { get; private set; }
        internal FppKnifeSet Animations => fpp;
        AnimationClip[] Clips => UseFpp ? fpp.clips : originals;
        internal int ClipCount => Clips.Length;
        internal string ClipLabel(int index) => UseFpp ? fpp.labels[index] : OriginalLabels[index];
        internal float ClipLength(int index) => Clips[index].length;

        void Awake()
        {
            hands = GetComponent<SkinnedMeshRenderer>();
            motion = GetComponent<SciFiHandsView>();
            originals = motion.PreviewClips;
            if (blade)
            {
                originalPosition = blade.localPosition;
                originalRotation = blade.localRotation;
                originalScale = blade.localScale;
            }
            arms04 = hands.sharedMesh;
            skin04 = hands.sharedMaterial;
            bounds = hands.localBounds;
            if (!framing || !sleeveArms || !sleeveSkin) enabled = false;
        }

        void OnEnable()
        {
            var settings = framing.Read();
            var owner = GetComponentInParent<Hunter>();
            inStudio = owner && (owner.InStudio || owner.CampaignFirstPerson);
            Preview(inStudio ? settings.studioKnifeHands == OrchidHandModel.Sleeves : settings.knifeSleeves);
            ApplyScheme(settings.knifeFpp);
        }

        void ApplyScheme(bool useFpp)
        {
            UseFpp = useFpp && HasFpp;
            if (!blade) return;
            blade.SetLocalPositionAndRotation(UseFpp ? fpp.knifePosition : originalPosition,
                UseFpp ? fpp.knifeRotation : originalRotation);
            blade.localScale = UseFpp ? fpp.knifeScale : originalScale;
        }

        internal void SetFpp(bool useFpp)
        {
            ApplyScheme(useFpp);
            StopPreview();
        }

        internal void PlayPreview(int index)
        {
            previewStart = Time.unscaledTime;
            preview = Clips[index];
        }

        internal bool SamplePreview(GameObject rig)
        {
            if (!preview) return false;
            preview.SampleAnimation(rig, Mathf.Min(Time.unscaledTime - previewStart, preview.length));
            return true;
        }

        internal void StopPreview()
        {
            preview = null;
            motion.ReturnToIdle();
        }

        internal void Preview(bool sleeves)
        {
            hands.sharedMesh = sleeves ? sleeveArms : arms04;
            hands.sharedMaterial = sleeves ? sleeveSkin : skin04;
            hands.localBounds = bounds;
        }

        internal bool Save()
        {
            var settings = framing.Read();
            if (inStudio) settings.studioKnifeHands = Sleeves ? OrchidHandModel.Sleeves : OrchidHandModel.Arms04;
            else settings.knifeSleeves = Sleeves;
            settings.knifeFpp = UseFpp;
            return framing.Save(settings);
        }
    }
}
