using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    // Sonny 创建急救包后再换外观。搜箱、准星和拾取仍由原来的物资与碰撞体处理。
    [DefaultExecutionOrder(100), DisallowMultipleComponent]
    public sealed class SvalbardCases : MonoBehaviour
    {
        [SerializeField] GameObject supplyCase;
        [SerializeField] GameObject medicalCase;
        [SerializeField] GameObject pistol;

        readonly List<GameObject> shells = new();
        readonly List<Renderer> originals = new();

        readonly HashSet<ArenaObject> dressed = new();
        Arena arena;
        ArenaObject[] known;

        void Start()
        {
            var h = Hunter.Current;
            if (!h || !h.Prologue || h.gameObject.scene != gameObject.scene) return;
            arena = h.arena;
            Refresh();
        }

        // 战斗奖励可能延迟落地。Arena.RefreshObjects 会在生成或恢复宝箱时替换数组。
        void LateUpdate()
        {
            if (arena && known != arena.objects) Refresh();
        }

        void Refresh()
        {
            known = arena ? arena.objects : null;
            if (known == null) return;

            foreach (var item in known)
            {
                if (!item || item.gameObject.scene != gameObject.scene || dressed.Contains(item)) continue;
                if (item.类型 == Role.散落物资 && item.LooseKind is Item.红枪 or Item.蓝枪)
                {
                    DressPistol(item);
                    continue;
                }
                bool rescue = item.类型 == Role.急救包 && item.name == "Sonny · 医疗补给";
                if (!rescue && item.类型 != Role.搜索容器) continue;
                var old = rescue ? item.transform : item.transform.Find("箱身");
                if (!old || !item.TryGetComponent<BoxCollider>(out var box)) continue;

                var model = rescue ? medicalCase : supplyCase;
                if (!model) continue;
                foreach (var r in old.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!r.enabled) continue;
                    originals.Add(r);
                    r.enabled = false;
                }
                var shell = Instantiate(model, item.transform, false);
                shell.name = rescue ? "急救硬包" : "密封后勤箱";
                // 后勤箱以底面中心为基准。急救包以背面为基准，向前厚 163 毫米。
                shell.transform.localPosition = new Vector3(box.center.x, 0,
                    box.center.z + (rescue ? .0815f : 0f));
                if(!rescue && item.TryGetComponent<LootContainer>(out var chest) && shell.transform.Find("后铰链") is Transform hinge)
                {
                    if(chest.箱盖)
                        foreach(var renderer in chest.箱盖.GetComponentsInChildren<MeshRenderer>())
                        {
                            if(!renderer.enabled)continue;
                            originals.Add(renderer);
                            renderer.enabled=false;
                        }
                    chest.BindSupplyLid(hinge);
                    if (item.TryGetComponent<ChestOutline>(out var outline)) outline.Bind(shell);
                }
                shells.Add(shell);
                dressed.Add(item);
            }
        }

        // 只装配巨构关里的拾取物。KV5 原件不含手臂，涂装取自手持枪的同一套材质和色道。
        void DressPistol(ArenaObject item)
        {
            if (!pistol || !item.TryGetComponent<BoxCollider>(out var box)) return;
            var rig = Resources.Load<GameObject>("StudioKV5");
            var paint = rig ? rig.GetComponentInChildren<MeshRenderer>() : null;
            if (!paint || !paint.sharedMaterial) return;

            foreach (var part in item.GetComponentsInChildren<MeshRenderer>())
            {
                if (!part.enabled) continue;
                originals.Add(part);
                part.enabled = false;
            }

            // 先在原点平放量取包围盒，再沿原物资的局部 Z 轴对齐。保持底面、准星和拾取范围。
            var model = Instantiate(pistol, Vector3.zero, Quaternion.Euler(0, 0, 90));
            var parts = model.GetComponentsInChildren<MeshRenderer>();
            var bounds = parts[0].bounds;
            var properties = new MaterialPropertyBlock();
            properties.SetFloat(Studio.KV2Guard.RedChannel, item.LooseKind == Item.红枪 ? 1 : 0);
            // 地面枪没有手指的接触阴影。
            properties.SetMatrix("_KV2GunFromWorld", Matrix4x4.identity);
            foreach (var part in parts)
            {
                bounds.Encapsulate(part.bounds);
                part.sharedMaterial = paint.sharedMaterial;
                part.SetPropertyBlock(properties);
            }
            var scale = box.size.z / bounds.size.z;
            model.transform.SetParent(item.transform, false);
            model.transform.localScale = Vector3.one * scale;
            model.transform.localPosition = new Vector3(box.center.x - bounds.center.x * scale,
                -bounds.min.y * scale, box.center.z - bounds.center.z * scale);
            shells.Add(model);
            dressed.Add(item);
        }

        void OnEnable() => Display(true);
        void OnDisable() => Display(false);

        void Display(bool visible)
        {
            foreach (var original in originals) if (original) original.enabled = !visible;
            foreach (var shell in shells) if (shell) shell.SetActive(visible);
        }

        void OnDestroy()
        {
            foreach (var shell in shells) if (shell) Destroy(shell);
        }
    }
}
