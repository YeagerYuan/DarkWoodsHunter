using UnityEngine;

namespace DarkWoods
{
    internal sealed partial class SonnySignals
    {
        PassageDoor guardDoor, roomEntrance, roomExit;
        MonsterGate roomGate, roof;
        GameObject practiceKit;
        int kitLife;
        bool CanBoard => ReadyToBoard && Done("直升机") && roof && roof.Unlocked;

        // Arena.Awake 构造序章时，场景中的主门尚未执行 Start。只调整这一局的启动方式。
        void PrepareEncounters(PassageDoor entrance, MonsterGate exit)
        {
            if (gate)
            {
                gate.通关自动开门 = true;
                guardDoor = gate.GetComponent<PassageDoor>();
            }
            roomEntrance = entrance;
            roomGate = exit;
            if (roomEntrance && roomGate && roomGate != gate)
            {
                roomExit = roomGate.GetComponent<PassageDoor>();
                roomGate.遭遇启动条件.条件 = EncounterSignal.外部调用;
                roomEntrance.Opened += StartMachineRoom;
            }

            var prefab = Resources.Load<GameObject>("停机坪主门");
            if (prefab && helicopter)
            {
                roof = Object.Instantiate(prefab, helicopter.position, Quaternion.identity).GetComponent<MonsterGate>();
                roof.name = prefab.name;
            }
            else Debug.LogError("巨构教学缺少停机坪主门或直升机。", h);
        }

        void StartMachineRoom()
        {
            if (Done("治疗") && roomGate) roomGate.Activate();
        }

        bool CrossedMachineRoom()
        {
            // 死亡重置未通关波次时，入口有可能仍处于开启状态。
            if (roomEntrance && roomEntrance.FullyOpen && roomGate && roomGate.WavesStarted == 0)
                StartMachineRoom();
            return roomGate && roomGate.Unlocked && roomExit && roomExit.WasCrossed;
        }

        bool ReachRoof()
        {
            if (!Done("通过怪物门") || !roof || !InZone("直升机")) return false;
            roof.Activate();
            return true;
        }

        bool RoofCleared()
        {
            if (!roof || !Done("塔顶")) return false;
            // 复活会将未清完的外部触发主门重置。重新到达塔顶时再开战。
            if (!roof.Unlocked && roof.WavesStarted == 0) ReachRoof();
            return roof.Unlocked && roof.WavesStarted > 0;
        }

        // 弹体飞行期间发射者可能被击毁，出生时记录归属，命中扣血后再提示。
        internal static bool IsMachineRoomGuard(Monster source)
        {
            if (active == null || !active.roomGate || !source || source.spawnSettings is not GateGroup group)
                return false;
            foreach (var wave in active.roomGate.波次)
                if (wave.怪物清单.Contains(group)) return true;
            return false;
        }

        internal static void TrackerHit(Hunter player)
        {
            var s = For(player);
            if (s != null && !s.Done("通过怪物门") && player.TryGetComponent<HunterHUD>(out var hud))
                hud.WarnTutorialTracker();
        }

        internal static bool AllowReload(Hunter player)
        {
            var s = For(player);
            // 断弹时允许使用终端应急弹药打开前面的按钮门，不计作换弹教学。
            return s == null || s.Permit(s.waiting == "换弹" || s.Done("换弹") ||
                !s.Done("弹药") && player.magazine[player.slot] == 0 && player.pack.Count((Item)player.slot) > 0);
        }

        void RestorePracticeKit()
        {
            if (kitLife == h.Deaths) return;
            kitLife = h.Deaths;
            if (practiceKit && !practiceKit.activeSelf && !h.PracticedKit &&
                h.pack.Count(Item.急救包) + h.pack.CountStorage(Item.急救包) == 0)
            {
                practiceKit.SetActive(true);
                h.arena.RefreshObjects();
            }
        }
    }
}
