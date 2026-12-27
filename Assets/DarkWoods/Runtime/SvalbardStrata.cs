using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    // 仅替换同一关卡三种岩脉的表面。碰撞、判色、命中和碎裂继续由原来的机关处理。
    [DisallowMultipleComponent]
    public sealed class SvalbardStrata : MonoBehaviour
    {
        [System.Serializable]
        struct Finish
        {
            public Material source, stone, inclusion, vein;
        }

        [SerializeField] Finish[] finishes;

        sealed class Binding
        {
            public MeshRenderer renderer;
            public Material[] original, coating;
        }

        readonly List<Binding> bindings = new();
        bool started;

        void Start()
        {
            started = true;
            Collect();
        }

        void OnEnable()
        {
            if (started) Collect();
        }

        void Collect()
        {
            var h = Hunter.Current;
            if (!h || !h.Prologue || h.gameObject.scene != gameObject.scene || finishes == null) return;
            foreach (var gate in FindObjectsByType<BreakableBarrier>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (gate.gameObject.scene != gameObject.scene) continue;
                foreach (var r in gate.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!r.TryGetComponent<MeshFilter>(out var volume) || !volume.sharedMesh ||
                        volume.sharedMesh.subMeshCount != 5 || r.sharedMaterials.Length != 5) continue;
                    var surface = new Binding { renderer = r, original = r.sharedMaterials, coating = new Material[5] };
                    if (Apply(surface)) bindings.Add(surface);
                }
            }
        }

        bool Apply(Binding surface)
        {
            var r = surface.renderer;
            var source = r.sharedMaterial;
            foreach (var row in finishes)
            {
                if (!source || source != row.source || !row.stone || !row.inclusion || !row.vein) continue;
                // 原机关在重新启用或调色时仅改写首尾两个材质槽。
                r.GetSharedMaterials(scratch);
                if (scratch.Count != 5) return false;
                surface.original[0] = scratch[0];
                surface.original[4] = scratch[4];
                var m = surface.coating;
                m[0] = row.stone;
                m[1] = m[2] = m[3] = row.inclusion;
                m[4] = row.vein;
                r.sharedMaterials = m;
                return true;
            }
            return false;
        }

        readonly List<Material> scratch = new(5);

        void LateUpdate()
        {
            foreach (var item in bindings)
            {
                var r = item.renderer;
                if (r && r.sharedMaterial != item.coating[0]) Apply(item);
            }
        }

        void OnDisable()
        {
            foreach (var item in bindings)
            {
                var r = item.renderer;
                if (r && r.sharedMaterial == item.coating[0]) r.sharedMaterials = item.original;
            }
            bindings.Clear();
        }
    }
}
