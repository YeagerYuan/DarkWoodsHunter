using UnityEngine;

namespace DarkWoods
{
    public partial class Hunter
    {
        internal EncounterBoundary encounterBoundary;

        // 走路、冲刺、滑铲、击退及弹射共用。只限制角色位移，射线、投射物和车流照常通行。
        CollisionFlags MoveInEncounter(Vector3 step)
        {
            if (encounterBoundary == null || health <= 0 || Reconstructing) return motor.Move(step);

            Vector3 from = transform.position;
            Vector3 limited = encounterBoundary.Limit(from, step);
            var flags = motor.Move(limited);
            if (limited != step) flags |= CollisionFlags.Sides;

            // CharacterController 会沿斜面、墙角滑动，实际位移可能再次穿过入口。
            Vector3 moved = transform.position - from;
            Vector3 correction = encounterBoundary.Limit(from, moved) - moved;
            if (correction.sqrMagnitude > 1e-8f)
                flags |= motor.Move(correction) | CollisionFlags.Sides;
            return flags;
        }
    }

    public partial class Monster
    {
        // 普通移动、出生让位和力场推动都从当前实际位置出发，不把来路外的单位吸到墙上。
        internal Vector3 LimitEncounterStep(Vector3 step)
        {
            var h = player;
            if (!h || h.encounterBoundary == null || !Ordinary || dummy ||
                gameObject.scene != h.gameObject.scene) return step;
            // 单车转向时也给车头留出半个车长，巡逻机按机体胶囊半径留空。
            float radius = data.种类 == Family.共享单车 ? .81f : IsManta ? .36f : .42f;
            return portRoom != null
                ? EncounterBoundary.LimitRoom(portRoom, transform.position, step, radius)
                : h.encounterBoundary.LimitMonster(transform.position, step, radius);
        }
    }

    public sealed partial class PortDistrict
    {
        internal GameObject ActivePitWall => fighting ? entranceWall : null;
    }

    // 只保存本关的引用。每次移动都读当前战斗状态，清场、撤回和跳关无需另发开墙事件。
    internal sealed class EncounterBoundary
    {
        readonly Arena arena;
        readonly HypnosPort port;
        readonly PortDistrict district;
        MonsterGate guards, gallery, roof;

        internal static EncounterBoundary Create(Arena arena)
        {
            return arena.gameObject.scene.path switch
            {
                "Assets/DarkWoods/Game/Scenes/新手教程关_巨构版.unity" or
                "Assets/DarkWoods/Game/Scenes/修普诺斯港.unity" or
                NyxEncounter.ScenePath => new EncounterBoundary(arena),
                _ => null
            };
        }

        EncounterBoundary(Arena arena)
        {
            this.arena = arena;
            port = arena.GetComponent<HypnosPort>();
            if (port) district = arena.GetComponent<PortDistrict>();
        }

        internal void RegisterTutorialGate(MonsterGate gate)
        {
            if (gate.gameObject.scene != arena.gameObject.scene) return;
            // 根据位置区分锁定场景的两扇同名旧门。停机坪主门可在运行时创建。
            var p = gate.transform.position;
            if ((p - new Vector3(62.14f, 7.98f, 121.03f)).sqrMagnitude < 9) guards = gate;
            else if ((p - new Vector3(132, -11.13f, 106.08f)).sqrMagnitude < 9) gallery = gate;
            else roof = gate;
        }

        internal Vector3 Limit(Vector3 from, Vector3 step) => LimitMovement(from, step, 0);

        internal Vector3 LimitMonster(Vector3 from, Vector3 step, float radius)
        {
            if (port && port.isActiveAndEnabled && port.ActiveRoom is { } room && room.编号 != "P2W")
                return LimitRoom(room, from, step, radius);
            if (port && port.isActiveAndEnabled && district)
            {
                // 两道已有的实体墙也要检查整步，防止高速移动越过探障距离。
                var pit = district.ActivePitWall;
                if (pit && pit.TryGetComponent<BoxCollider>(out var shutter))
                    return LimitWall(shutter, Vector3.left, from, step, radius);
                if (arena.Whale && arena.Whale.BridgeWall is BoxCollider bridge && bridge)
                    return LimitWall(bridge, Vector3.right, from, step, radius);

                var nexus = district.路口;
                // 路口的绝对坐标钳制只适用于已经进场的单位，路外出生的敌人仍可正常接近。
                if (nexus && nexus.Active && nexus.LimitPlayer(from, Vector3.zero).sqrMagnitude < 1e-6f)
                {
                    var limited = nexus.LimitPlayer(from, step);
                    limited.y = step.y;
                    return limited;
                }
            }
            return LimitMovement(from, step, radius);
        }

        static Vector3 LimitWall(BoxCollider wall, Vector3 inward, Vector3 from, Vector3 step, float radius)
        {
            if (!wall.enabled || !wall.gameObject.activeInHierarchy) return step;
            var frame = wall.transform;
            var half = wall.size * .5f;
            var delta = frame.InverseTransformVector(step);
            var before = delta;
            Seal(frame.InverseTransformPoint(from), ref delta, wall.center, inward,
                half.z, half.y, half.x + radius);
            return step + frame.TransformVector(delta - before);
        }

        Vector3 LimitMovement(Vector3 from, Vector3 step, float radius)
        {
            // 正式港区的小关入口只限制怪物，三个首领战保留各自的实体墙或路口边界。
            if (port) return step;
            if (arena.Nyx)
            {
                var nyx = arena.Nyx;
                if (nyx.isActiveAndEnabled && nyx.Phase > 0 && nyx.Action != NyxEncounter.Move.沉眠)
                {
                    // 从出生点向后留出转身空间，两端伸进环形封存架。第四阶段重新苏醒时同样生效。
                    var inward = arena.EntryRotation * Vector3.forward;
                    Seal(from, ref step, arena.spawnPosition - inward * 1.6f, inward, 12, 5, radius);
                }
            }
            else
            {
                if (guards && guards.EncounterActive)
                    Seal(from, ref step, new Vector3(43.4f, 10, 121), Vector3.right, 17, 8, radius);
                if (gallery && gallery.EncounterActive)
                    Seal(from, ref step, new Vector3(97.55f, -22, 106), Vector3.right, 11, 4, radius);
                if (roof && roof.EncounterActive)
                {
                    // 七段梯向南登顶，楼梯井还可从顶板两侧和北端跳回。允许从井内向外走。
                    Seal(from, ref step, new Vector3(214.5f, 50.4f, 94.25f), Vector3.back, 1.75f, 4, radius);
                    Seal(from, ref step, new Vector3(214.5f, 50.4f, 118.75f), Vector3.forward, 1.75f, 4, radius);
                    Seal(from, ref step, new Vector3(212.75f, 50.4f, 106.5f), Vector3.left, 12.25f, 4, radius);
                    Seal(from, ref step, new Vector3(216.25f, 50.4f, 106.5f), Vector3.right, 12.25f, 4, radius);
                }
            }
            return step;
        }

        internal static Vector3 LimitRoom(HypnosPort.Room room, Vector3 from, Vector3 step, float radius)
        {
            if (!room.波次 || !room.波次.EncounterActive || !room.触发区.中心) return step;
            var zone = room.触发区;
            var frame = zone.中心;
            var half = zone.尺寸 * .5f;
            var p = frame.InverseTransformPoint(from);
            var delta = frame.InverseTransformVector(step);
            var original = delta;
            // 用触发区局部轴。空气墙略退到区外，覆盖整条入口含门边，给刚触发的玩家留余量。
            float height = half.y + 1.25f;
            switch (room.编号)
            {
                case "FAC01": case "FAC02": case "FAC03": case "E6":
                    Seal(p, ref delta, Vector3.right * (half.x + .4f), Vector3.left, half.z + 1, height, radius);
                    break;
                case "E2": // 泵站二层西侧的坡道与跳石
                    // 触发区比楼板宽。进场的前半米只允许向内，不把角色推向跳石与楼板之间的缝隙。
                    float edge = Mathf.Clamp(p.x, -half.x, -half.x + .55f);
                    Seal(p, ref delta, Vector3.right * edge, Vector3.right, half.z + 1, height, radius);
                    break;
                case "RD02": // 东侧南口进、北口出，不能封掉通往 RD03 的门
                    Seal(p, ref delta, new Vector3(half.x + .4f, 0, -17), Vector3.left, 9, height, radius);
                    break;
                case "E4": // 外堤支路和盐仓直达路均可进入转运廊
                    Seal(p, ref delta, Vector3.right * (half.x + .4f), Vector3.left, 5, height, radius);
                    goto case "E3";
                case "E1": case "E3": case "E5": case "E7": case "RD01": case "RD03":
                    Seal(p, ref delta, Vector3.back * (half.z + .4f), Vector3.forward, half.x + 1, height, radius);
                    break;
            }
            return step + frame.TransformVector(delta - original);
        }

        // 沿整个位移线段求穿越点。只有从战区内穿向来路才截断，不拉回在外的复活、传送或进场角色。
        static void Seal(Vector3 from, ref Vector3 step, Vector3 center, Vector3 inward, float span, float height, float radius)
        {
            Vector3 offset = from - center;
            float depth = Vector3.Dot(offset, inward);
            float travel = Vector3.Dot(step, inward);
            if (depth < -.001f || travel >= 0 || depth + travel >= radius) return;
            // 仍在真实门面上判定横向范围。提前在留空处判定会漏掉斜穿门边的一步。
            float t = Mathf.Clamp01(-depth / travel);
            var crossing = offset + step * t;
            if (Mathf.Abs(crossing.y) > height ||
                Mathf.Abs(crossing.x * inward.z - crossing.z * inward.x) > span) return;
            // 位于留空内的单位只截住外移分量，不把它强行推回留空线。
            step -= inward * (travel + Mathf.Max(0, depth - radius));
        }
    }
}
