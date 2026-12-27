using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    [DisallowMultipleComponent, AddComponentMenu("")]
    public sealed class LeviathanDeck : MonoBehaviour
    {
        public const string ResourceName = "SharedLeviathanDeck";
        const string ShipPath = "10  运输船 · P2 船体与舰桥";
        [HideInInspector] public Collider mainDeck;

        // 只替换正式港区的实景子树。P2W 触发、原有舰炮、奖励和信物仍由港区控制。
        public static GameObject Install(Transform port, Vector3 deck)
        {
            if (!Application.isPlaying || !port || port.gameObject.scene.name != "修普诺斯港") return null;
            // HypnosPort 挂在「00  入口、记忆与场景接驳」，运输船是它的同级分区。
            var ship = (port.parent ? port.parent : port).Find(ShipPath);
            var original = ship ? ship.Find("实景") : null;
            if (!original)
            {
                Debug.LogError("找不到运输船实景，未安装利维坦共享甲板。", port);
                return null;
            }
            if (original.TryGetComponent<LeviathanDeck>(out _)) return original.gameObject;

            var template = Resources.Load<LeviathanDeck>(ResourceName);
            if (!template || !template.mainDeck)
            {
                Debug.LogError("利维坦共享甲板缺失，请重新保存独立关。已保留港区原船体。", port);
                return null;
            }

            var copy = Instantiate(template, deck, Quaternion.identity, ship);
            // 独立关的船体是白模，材质沿用港区原件。新增道具和补给台保留自身材质。
            var hull = copy.mainDeck.transform;
            while (hull.parent && hull.parent != copy.transform) hull = hull.parent;
            ApplyPortMaterials(original, hull);
            original.gameObject.SetActive(false);
            original.name = "实景 · 港区原件";
            copy.name = "实景";

            // Arena.Awake 可能已收集过一次物资。让独立关新放的补给台和道具可交互。
            var player = Hunter.Current;
            if (player && player.arena && player.gameObject.scene == port.gameObject.scene)
                player.arena.RefreshObjects();
            return copy.gameObject;
        }

        static void ApplyPortMaterials(Transform source, Transform target)
        {
            if (source.TryGetComponent<MeshRenderer>(out var original) &&
                target.TryGetComponent<MeshRenderer>(out var replacement))
                replacement.sharedMaterials = original.sharedMaterials;

            if (source.childCount == 0 || target.childCount == 0) return;
            // 栏杆、管堆和系船柱有大量同名兄弟，逐层按同名出现顺序一一匹配。
            var groups = new Dictionary<string, Queue<Transform>>();
            foreach (Transform child in source)
            {
                var name = child.name;
                if (!groups.TryGetValue(name, out var siblings))
                    groups.Add(name, siblings = new Queue<Transform>());
                siblings.Enqueue(child);
            }
            foreach (Transform child in target)
                if (groups.TryGetValue(child.name, out var matches) && matches.Count > 0)
                    ApplyPortMaterials(matches.Dequeue(), child);
        }
    }
}
