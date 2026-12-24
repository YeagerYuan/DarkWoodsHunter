using UnityEngine;

namespace DarkWoods
{
    public enum OrchidHandModel
    {
        [InspectorName("沿用原选择")] Legacy = 0,
        [InspectorName("机械手")] Mechanical = 1,
        [InspectorName("紫袖手")] Sleeves = 2,
        [InspectorName("04 双臂")] Arms04 = 3
    }

    // Offsets are relative to the original rig. Zero always reproduces the imported view.
    [System.Serializable]
    public struct OrchidPose
    {
        [InspectorName("右移 % / 上移 % / 推近 mm")] public Vector3 position;
        [InspectorName("仰角 / 水平 / 侧倾 (度)")] public Vector3 angles;
        [InspectorName("使用原版材质")] public bool originalMaterials;
        // Keep the shared choice intact for other levels and for older v1/v2 saves.
        [InspectorName("原设置使用紫袖手")] public bool characterHands;
        [InspectorName("灰潮港手模")] public OrchidHandModel harbourHands;
        [InspectorName("摄影棚手模（默认 04）")] public OrchidHandModel studioHands;

        internal OrchidHandModel ResolveHands(bool harbour, bool studio)
        {
            if (studio)
                return studioHands is OrchidHandModel.Mechanical or OrchidHandModel.Sleeves
                    ? studioHands : OrchidHandModel.Arms04;
            if (harbour && harbourHands >= OrchidHandModel.Mechanical && harbourHands <= OrchidHandModel.Arms04)
                return harbourHands;
            return characterHands ? OrchidHandModel.Sleeves : OrchidHandModel.Mechanical;
        }

        internal static readonly float[] Min = { -60, -20, -80, -45, -50, -90 };
        internal static readonly float[] Max = {  22,  65,  40,  45,  50,  90 };

        internal float this[int axis]
        {
            get => axis < 3 ? position[axis] : angles[axis - 3];
            set
            {
                float v = float.IsFinite(value) ? Mathf.Clamp(value, Min[axis], Max[axis]) : 0;
                if (axis < 3) position[axis] = v;
                else angles[axis - 3] = v;
            }
        }

        // Keep the centre of the model fixed on screen while changing depth or orientation.
        internal void Apply(Transform rig, Camera eye, Vector3 anchor, Vector3 baseline, Vector3 follow)
        {
            Quaternion turn = Quaternion.Euler(-angles.x, angles.y, -angles.z);
            Vector3 target = anchor + baseline;
            float height = 2f * anchor.z * Mathf.Tan(eye.fieldOfView * .5f * Mathf.Deg2Rad);
            target += new Vector3(position.x * eye.aspect, position.y, 0) * (.01f * height);
            target *= 1f - position.z * .001f / anchor.z;
            rig.SetLocalPositionAndRotation(target - turn * anchor + follow, turn);
        }
    }

    [System.Serializable]
    internal struct OrchidViews
    {
        public OrchidPose pistol, rifle;
        public bool previewRifle;
        public bool knifeSleeves;
        public bool knifeFpp;
        public OrchidHandModel studioKnifeHands;

        public OrchidPose Current
        {
            get => previewRifle ? rifle : pistol;
            set { if (previewRifle) rifle = value; else pistol = value; }
        }
    }

    public sealed class OrchidFraming : ScriptableObject
    {
        // Keep the existing field and saved hand/material choices on older assets.
        [SerializeField, InspectorName("手枪取景")] OrchidPose pose;
        [SerializeField, InspectorName("步枪取景")] OrchidPose riflePose;
        [SerializeField, InspectorName("预览步枪模板")] bool previewRifle;
        [SerializeField, InspectorName("灰潮港战斗刀使用紫袖手")] bool knifeSleeves;
        [SerializeField, InspectorName("灰潮港战斗刀使用 FPP 49")] bool knifeFpp;
        [SerializeField, InspectorName("摄影棚战斗刀手模（默认 04）")] OrchidHandModel studioKnifeHands;
#if !UNITY_EDITOR
        const string OldKey = "DarkWoods.Orchid.Framing.v1";
        const string LocalKey = "DarkWoods.Orchid.Framing.v2";
#endif
        OrchidViews Settings
        {
            get => new OrchidViews { pistol = pose, rifle = riflePose, previewRifle = previewRifle,
                knifeSleeves = knifeSleeves, knifeFpp = knifeFpp, studioKnifeHands = studioKnifeHands };
            set
            {
                pose = value.pistol;
                riflePose = value.rifle;
                previewRifle = value.previewRifle;
                knifeSleeves = value.knifeSleeves;
                knifeFpp = value.knifeFpp;
                studioKnifeHands = value.studioKnifeHands;
            }
        }

        internal OrchidViews Read()
        {
            var value = Settings;
#if !UNITY_EDITOR
            try
            {
                if (PlayerPrefs.HasKey(LocalKey))
                    value = JsonUtility.FromJson<OrchidViews>(PlayerPrefs.GetString(LocalKey));
                else if (PlayerPrefs.HasKey(OldKey))
                    value.pistol = JsonUtility.FromJson<OrchidPose>(PlayerPrefs.GetString(OldKey));
            }
            catch (System.ArgumentException) { value = Settings; }
#endif
            for (int i = 0; i < 6; i++)
            {
                value.pistol[i] = value.pistol[i];
                value.rifle[i] = value.rifle[i];
            }
            return value;
        }

        internal bool Save(OrchidViews value)
        {
#if UNITY_EDITOR
            if (!UnityEditor.AssetDatabase.IsOpenForEdit(this)) return false;
            UnityEditor.Undo.RecordObject(this, "保存第一人称取景");
            var previous = Settings;
            Settings = value;
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.AssetDatabase.SaveAssetIfDirty(this);
            if (!UnityEditor.EditorUtility.IsDirty(this)) return true;
            Settings = previous;
            return false;
#else
            PlayerPrefs.SetString(LocalKey, JsonUtility.ToJson(value));
            PlayerPrefs.Save();
            return true;
#endif
        }
    }
}
