using UnityEngine;

namespace DarkWoods
{
    /// <summary>Blender 刚体动作按玩法进度采样。各实例共享网格、材质和动画。</summary>
    [AddComponentMenu("")]
    public sealed class DeviceRig : MonoBehaviour
    {
        [HideInInspector] public AnimationClip motion;
        [HideInInspector] public Material white;
        [HideInInspector] public Renderer[] painted;

        internal static DeviceRig Create(Transform parent, string model)
        {
            var asset = Resources.Load<GameObject>("Devices/" + model);
            return asset ? Instantiate(asset, parent, false).GetComponent<DeviceRig>() : null;
        }

        internal void WhiteShell()
        {
            foreach (var renderer in painted)
            {
                var materials = renderer.sharedMaterials;
                materials[materials.Length - 1] = white;
                renderer.sharedMaterials = materials;
            }
        }

        internal void Frame(float frame) =>
            motion.SampleAnimation(gameObject, Mathf.Clamp((frame - 1) / motion.frameRate, 0, motion.length));
    }
}
