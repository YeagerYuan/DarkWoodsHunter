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
                }
                shells.Add(shell);
                dressed.Add(item);
            }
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
