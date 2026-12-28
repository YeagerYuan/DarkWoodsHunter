using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    [DisallowMultipleComponent, RequireComponent(typeof(LootContainer))]
    public sealed class ChestOutline : MonoBehaviour
    {
        [SerializeField] Material pickup;
        readonly List<Renderer> rims = new();
        LootContainer chest;
        bool empty;

        void Awake()
        {
            chest = GetComponent<LootContainer>();
            Bind(gameObject);
        }

        // 和信物共用材质，箱盖和箱身各自有局部中心。巨构关换壳时旧轮廓随旧箱体一起隐藏。
        internal void Bind(GameObject shell)
        {
            if (!pickup) return;
            if (shell.TryGetComponent<LODGroup>(out var group))
            {
                var levels = group.GetLODs();
                for (int i = 0; i < levels.Length; i++)
                {
                    var parts = new List<Renderer>(levels[i].renderers);
                    foreach (var part in levels[i].renderers)
                        parts.Add(Outline(part));
                    levels[i].renderers = parts.ToArray();
                }
                group.SetLODs(levels);
            }
            else
                foreach (var part in shell.GetComponentsInChildren<MeshRenderer>(true))
                    Outline(part);
        }

        Renderer Outline(Renderer part)
        {
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            var go = new GameObject("拾取描边") { layer = part.gameObject.layer };
            go.transform.SetParent(part.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rim = go.AddComponent<MeshRenderer>();
            var materials = new Material[mesh.subMeshCount];
            System.Array.Fill(materials, pickup);
            rim.sharedMaterials = materials;
            rim.shadowCastingMode = ShadowCastingMode.Off;
            rim.receiveShadows = false;
            rim.lightProbeUsage = LightProbeUsage.Off;
            rim.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var bounds = mesh.bounds;
            var properties = new MaterialPropertyBlock();
            properties.SetVector("_Center", bounds.center);
            properties.SetVector("_ClipMin", bounds.min);
            properties.SetVector("_ClipMax", bounds.max);
            rim.SetPropertyBlock(properties);
            rim.forceRenderingOff = empty;
            rims.Add(rim);
            return rim;
        }

        void LateUpdate()
        {
            // 奖励预填、搜箱和还原快照都会修改库存。仍有余量时让轮廓跟随翻盖。
            bool taken = chest.Opened && chest.Inventory.items.Count == 0;
            if (taken == empty) return;
            empty = taken;
            foreach (var rim in rims) if (rim) rim.forceRenderingOff = empty;
        }
    }
}
