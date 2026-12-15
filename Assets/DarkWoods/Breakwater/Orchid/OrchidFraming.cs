using UnityEngine;

namespace DarkWoods
{
    // Offsets are relative to the original rig. Zero always reproduces the imported view.
    [System.Serializable]
    public struct OrchidPose
    {
        [InspectorName("右移 % / 上移 % / 推近 mm")] public Vector3 position;
        [InspectorName("仰角 / 水平 / 侧倾 (度)")] public Vector3 angles;
        [InspectorName("使用原版材质")] public bool originalMaterials;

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

    public sealed class OrchidFraming : ScriptableObject
    {
        [SerializeField, InspectorName("第一人称取景")] OrchidPose pose;
#if !UNITY_EDITOR
        const string LocalKey = "DarkWoods.Orchid.Framing.v1";
#endif
        internal OrchidPose Read()
        {
            var value = pose;
#if !UNITY_EDITOR
            if (PlayerPrefs.HasKey(LocalKey))
            {
                try { value = JsonUtility.FromJson<OrchidPose>(PlayerPrefs.GetString(LocalKey)); }
                catch (System.ArgumentException) { value = pose; }
            }
#endif
            // Also clamp values edited directly in the Inspector or read from local storage.
            var bounded = value;
            for (int i = 0; i < 6; i++) bounded[i] = value[i];
            return bounded;
        }

        internal bool Save(OrchidPose value)
        {
#if UNITY_EDITOR
            if (!UnityEditor.AssetDatabase.IsOpenForEdit(this)) return false;
            UnityEditor.Undo.RecordObject(this, "保存第一人称取景");
            var previous = pose;
            pose = value;
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.AssetDatabase.SaveAssetIfDirty(this);
            if (!UnityEditor.EditorUtility.IsDirty(this)) return true;
            pose = previous;
            return false;
#else
            PlayerPrefs.SetString(LocalKey, JsonUtility.ToJson(value));
            PlayerPrefs.Save();
            return true;
#endif
        }
    }
}
