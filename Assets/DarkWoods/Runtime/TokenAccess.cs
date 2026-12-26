using System;
using UnityEngine;

namespace DarkWoods
{
    public partial class Hunter
    {
        // Input and the green HUD prompt must choose the same target, even if a key is at the door.
        internal void InteractionTargets(out PassageDoor door, out ColorGate signalDoor, out ArenaObject loot, bool allowLoot = true)
        {
            door = PassageDoor.Nearby(this);
            signalDoor = !door || door.Locked ? ColorGate.NearbySubmission(this) : null;
            loot = null;
            if (!arena || !allowLoot) return;
            var target = arena.Nearby(this);
            if (!target) return;
            bool token = target.类型 == Role.散落物资 && TokenAccess.Kind(target.LooseKind) != BossTokens.无;
            if (!token && (signalDoor || (door && !door.Locked))) return;
            loot = target;
            door = null;
            signalDoor = null;
        }
    }

    [Flags]
    public enum BossTokens { 无 = 0, 工业核心 = 1, 守卫核心 = 2, 通讯核心 = 4 }

    // Door requirements are cumulative. A successful submission lasts for this run.
    [Serializable]
    public sealed class TokenAccess
    {
        public BossTokens 所需信物;
        public bool 提交后扣除;
        public bool Submitted { get; private set; }
        public bool Required => 所需信物 != BossTokens.无 && !Submitted;
        public const string Missing = "缺少通过的信物";

        public static BossTokens Kind(Item item) => item switch
        {
            Item.巴贝奇的工业核心 => BossTokens.工业核心,
            Item.利维坦的守卫核心 => BossTokens.守卫核心,
            Item.赫尔墨斯的通讯核心 => BossTokens.通讯核心,
            _ => BossTokens.无
        };

        bool Ready(Hunter player)
        {
            if (!player || player.health <= 0 || player.pack == null) return false;
            var found = BossTokens.无;
            // FieldPack.Count only counts the equipment grid. Keys also work from storage.
            foreach (var stack in player.pack.items)
                if (stack.count > 0 && stack.cell >= 0 && stack.cell < player.pack.GearStart)
                    found |= Kind(stack.kind);
            return (found & 所需信物) == 所需信物;
        }

        internal string Prompt(Hunter player) => !Ready(player) ? Missing :
            提交后扣除 ? "提交信物开门（扣除）" : "提交信物开门";

        internal bool Submit(Hunter player, Component door)
        {
            if (!Required) return true;
            if (!Ready(player)) return false;
            if (提交后扣除)
            {
                var remaining = 所需信物;
                var pack = player.pack;
                for (int i = pack.items.Count - 1; i >= 0 && remaining != 0; --i)
                {
                    var stack = pack.items[i];
                    if (stack.cell < 0 || stack.cell >= pack.GearStart || stack.count <= 0) continue;
                    var token = Kind(stack.kind);
                    if ((remaining & token) == 0) continue;
                    remaining &= ~token;
                    if (--stack.count == 0) pack.items.RemoveAt(i);
                }
            }
            Submitted = true;
            if (player.arena && player.arena.TryGetComponent<HypnosPort>(out var port))
                port.done.Add(Flag(door));
            return true;
        }

        // Original port battles can load another scene and return. Use the authored path
        // (including sibling indices for repeated 主门 / 防爆门体 names), not a transient instance ID.
        static string Flag(Component door)
        {
            string path = "";
            for (var t = door.transform; t; t = t.parent)
                path = "/" + t.name + "#" + t.GetSiblingIndex() + path;
            return "submitted/" + door.GetType().Name + path;
        }

        internal void Restore(HypnosPort port, Component door)
        {
            if (Required && port.gameObject.scene == door.gameObject.scene && port.Met(Flag(door)))
                Submitted = true;
        }
    }
}
