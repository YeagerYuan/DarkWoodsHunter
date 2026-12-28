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
            var hull=copy.mainDeck.transform;
            while(hull.parent && hull.parent!=copy.transform)hull=hull.parent;
            // 保留同步甲板的碰撞和新放置物，使用港内原件的完整外观。
            var portDeck=original.Find("主甲板");
            if(portDeck && portDeck.TryGetComponent<MeshRenderer>(out var surface))
                copy.mainDeck.GetComponent<MeshRenderer>().sharedMaterials=surface.sharedMaterials;
            Dress(hull);
            // 独立关重存会重新生成共享甲板。港区专用的管堆、舰桥和栏杆碰撞随原船移交。
            var detail = original.Find("碰撞/船体与管堆");
            var proxies = hull.Find("碰撞");
            if (detail && proxies)
            {
                foreach (var box in proxies.GetComponentsInChildren<BoxCollider>())
                {
                    if (box.name == "管堆碰撞") box.enabled = false;
                    // 保留首尾楼盒子供防坠和利维坦水圈计算使用。
                    if (box.name == "楼体碰撞") box.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
                }
                detail.SetParent(hull, false);
            }
            original.gameObject.SetActive(false);
            original.name = "实景 · 港区原件";
            copy.name = "实景";

            // Arena.Awake 可能已收集过一次物资。让独立关新放的补给台和道具可交互。
            var player = Hunter.Current;
            if (player && player.arena && player.gameObject.scene == port.gameObject.scene)
                player.arena.RefreshObjects();
            return copy.gameObject;
        }

        internal static void Dress(Transform hull)
        {
            if(!hull || hull.Find("港区运输船"))return;
            var model=Resources.Load<GameObject>("PortFreighter");
            if(!model)return;
            // 船舶网格和旧白模采用同一建模原点。只停用旧外观，不移动碰撞、物资或触发器。
            foreach(var group in hull.GetComponentsInChildren<LODGroup>(true))
                if(!group.GetComponentInParent<ArenaObject>())group.enabled=false;
            foreach(var r in hull.GetComponentsInChildren<MeshRenderer>(true))
                if(!r.GetComponentInParent<ArenaObject>())r.enabled=false;
            var skin=Instantiate(model,hull,false);
            skin.name="港区运输船";
            skin.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        }
    }
}
