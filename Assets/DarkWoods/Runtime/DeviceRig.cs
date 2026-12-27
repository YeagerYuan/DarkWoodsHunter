using UnityEngine;

namespace DarkWoods
{
    /// <summary>Blender 刚体动作按玩法进度采样。各实例共享网格、材质和动画。</summary>
    [AddComponentMenu("")]
    public sealed class DeviceRig : MonoBehaviour
    {
        [HideInInspector] public AnimationClip motion;
        [HideInInspector] public Material white;
        [HideInInspector] public Material portSage, portHarbor, portTerminal;
        [HideInInspector] public Renderer[] painted;

        internal static bool IsPort(GameObject device) =>
            device.scene.name is "修普诺斯港" or "修普诺斯港_雨后遗城";

        // 铸造厂 M1 已在场景中放好电脑，其余终端在进入关卡后生成。
        void Awake()
        {
            if (portTerminal && IsPort(gameObject)) Coat(portTerminal);
        }

        internal static DeviceRig Create(Transform parent, string model)
        {
            var asset = Resources.Load<GameObject>("Devices/" + model);
            return asset ? Instantiate(asset, parent, false).GetComponent<DeviceRig>() : null;
        }

        // 只给导入器标出的单材质外壳换漆。屏幕、舷窗、分子与孵化仓双材质槽不参与。
        internal void Coat(Material finish)
        {
            if (!finish) return;
            foreach (var panel in painted) panel.sharedMaterial = finish;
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
