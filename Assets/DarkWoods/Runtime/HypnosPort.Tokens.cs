using UnityEngine;

namespace DarkWoods
{
    public sealed partial class HypnosPort
    {
        [Header("首领信物 · 移动场景里的物资实例设置掉落点")]
        public ArenaObject 工业核心掉落点, 守卫核心掉落点, 通讯核心掉落点;

        ArenaObject TokenFor(string id) => id switch
        {
            "P1" => 工业核心掉落点,
            "P2" => 守卫核心掉落点,
            "P3" => 通讯核心掉落点,
            _ => null
        };

        void PrepareToken(ref ArenaObject prop, Item expected)
        {
            if (!prop) return;
            if (!ValidToken(prop) || prop.LooseKind != expected)
            {
                Debug.LogError($"{name} 的{expected}掉落点必须绑定本场景对应的散落信物预制体。", this);
                prop = null;
                return;
            }
            prop.gameObject.SetActive(false);
        }

        bool ValidToken(ArenaObject prop) => prop && prop.gameObject.scene == gameObject.scene &&
            prop.类型 == Role.散落物资 && TokenAccess.Kind(prop.LooseKind) != BossTokens.无;

        void RestoreTokens()
        {
            foreach (var id in new[] { "P1", "P2", "P3" })
                if (Met(id)) RevealToken(id);
            foreach (var door in FindObjectsByType<PassageDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                door.信物门禁.Restore(this, door);
            foreach (var gate in FindObjectsByType<ColorGate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                gate.信物门禁.Restore(this, gate);
        }

        void RevealToken(string id)
        {
            var prop = TokenFor(id);
            if (!ValidToken(prop) || Met("taken/" + id)) return;
            prop.gameObject.SetActive(true);
        }

        internal void TookToken(ArenaObject prop)
        {
            // 只接受本关结算点的成功拾取。单独摆放的核心仍可开门。
            if (!prop) return;
            string id = prop == 工业核心掉落点 ? "P1" : prop == 守卫核心掉落点 ? "P2" :
                prop == 通讯核心掉落点 ? "P3" : null;
            if (id == null || !Met(id) || !done.Add("taken/" + id)) return;
            HunterHUD.CollectBossCard(id switch
            {
                "P1" => "babbage", "P2" => "leviathan", _ => "hermes"
            });
        }
    }
}
