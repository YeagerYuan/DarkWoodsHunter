using System.Linq;
using UnityEngine;
namespace DarkWoods
{
    public partial class Monster
    {
        internal bool DevHasNext=>!P15Final && (P15 || (HasStages && PhaseIndex+1<data.阶段.Length));
        internal void DevAdvance()
        {
            if(!liveData || health<=0)return;
            if(HasStages && PhaseIndex+1<data.阶段.Length && !P15Final)
            {
                ClearFurnaceBolts();
                DevPillar(PhaseIndex+1,-1);
            }
            else if(P15 && !P15Final)EnterFurnaceFinal();
            else DevEndBoss();
        }
        internal void DevEndBoss()
        {
            ClearFurnaceBolts();
            CleanupSummons();
            health=0;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }

    public sealed partial class TrafficNexus
    {
        internal void DevStart(Hunter player)
        {
            if(Active)End(false);
            if(marker)marker.完成=false;
            Cleared=false;ApproachOpen=true;
            机体.gameObject.SetActive(true);
            player.DevPosition(Corner(StartCorner),StartHeading.eulerAngles.y,true);
            Begin(player);
        }
        internal void DevAdvance()
        {
            if(!Active)return;
            Health=配置.Remaining(PhaseIndex+1);
            if(Health<=0){End(true);return;}
            ClearTraffic(true);ResetShell(true);Yellow(false);
        }
    }

    public sealed partial class PortDistrict
    {
        internal bool DevFighting=>fighting && room && room.炉体;
        internal void DevWithdraw(Hunter h)
        {
            if(fighting)CancelPit(h);
            if(路口 && 路口.Active)路口.End(false);
#if UNITY_EDITOR
            EndTerminalTest(h);
#endif
        }

        internal void DevPit(Hunter h)
        {
            if(room)CancelPit(h);
            finished=false;
            port.done.Remove("P1");
            if(工厂大门)工厂大门.RestoreOpen();
            LoadPit(h);
            h.DevPosition(room.Shared ? room.Shared.transform.TransformPoint(room.Shared.entry) : 炉心位置.TransformPoint(10,.09f,.7f),
                room.Shared ? (room.Shared.transform.rotation*room.Shared.facing).eulerAngles.y : 炉心位置.eulerAngles.y-90,true);
            fighting=true;
            if(炉外存档点)Checkpoint(h,炉外存档点);
            room.Wake(h.arena);
            h.portHUD?.Cue(HunterHUD.PortCue.Furnace,"P1");
        }
        internal void DevFinishPit(Hunter h)
        {
            if(!DevFighting)return;
            if(room.炉体.P15Final)
                h.DevPosition(room.Shared ? room.Shared.transform.TransformPoint(room.Shared.entry) : 炉心位置.TransformPoint(10,.09f,.7f),
                room.Shared ? (room.Shared.transform.rotation*room.Shared.facing).eulerAngles.y : 炉心位置.eulerAngles.y-90,true);
            room.炉体.DevEndBoss();
            fighting=false;finished=true;
            HypnosPort.RaiseShutter(room.内闸,内闸开启秒数,false);
            port.Finish("P1");
        }
        internal void DevJunction(Hunter h)
        {
            port.done.Remove("P3");entered=false;
            路口.DevStart(h);
        }
    }

    public sealed partial class HypnosPort
    {
        internal Room DevShip=>遭遇.FirstOrDefault(r=>r.编号=="P2W");
        internal bool DevOnShip=>active?.编号=="P2W" || (Met("P2W") && !Met("P2") && shipStage!=0);
        internal void DevShipAdvance(bool end)
        {
            if(whale){if(!end && whale.HasNext)whale.BeginPhase(whale.PhaseIndex+1);else EndWhale(true);return;}
            if(active?.编号=="P2W")
            {
                var gate=active.波次;
                if(end)gate.DevFinish();
                else if(!gate.DevAdvanceWave()){SetGuns(gate.WavesStarted);return;}
                active=null;
                Finish("P2W");
                if(!end)return;
            }
            Finish("P2");
        }
    }

    public sealed partial class Leviathan
    {
        internal void DevFinish()
        {
            ResetAttacks();
            RestoreWeather();
            Life=Shield=0;
            changingPhase=false;
            Enter(Stage.击破,0);
        }
    }

    public partial class DevDebugController
    {
        internal int ActiveFight=>District && District.DevFighting ? 0 :
            Port && Port.DevOnShip ? 1 : District && District.路口 && District.路口.Active ? 2 : -1;
        internal int NextFight=>ActiveFight>=0 ? ActiveFight+1 :
            !Port || Port.Met("P3") ? 3 : Port.Met("P2") ? 2 : Port.Met("P1") ? 1 : 0;

        public bool StartBoss(int id)
        {
            if(!CanTravel || !Port || !District)return false;
            if(id==1)return StartGate(Port.DevShip?.波次);
            if(id==0 && District.铸造场副本 && District.炉心位置)
            {
                PrepareTravel();District.DevPit(h);return true;
            }
            if(id==2 && District.路口)
            {
                PrepareTravel();District.DevJunction(h);return true;
            }
            return false;
        }
        Monster CurrentBoss=>Here<Monster>().FirstOrDefault(m=>m.health>0 && m.Major && m.data.种类!=Family.叹息之石);
        TrafficNexus Junction=>Here<TrafficNexus>().FirstOrDefault(n=>n.Active);
        internal void AdvanceFight(bool finish)
        {
            int current=ActiveFight;
            h.tuning=false;
            if(current==1){Port.DevShipAdvance(finish);return;}
            if(Junction is TrafficNexus n)
            {
                if(finish)n.End(true);else n.DevAdvance();
                if(n.Cleared && current==2)Port.Finish("P3");
                return;
            }
            var boss=current==0?District.room.炉体:CurrentBoss;
            if(!boss)return;
            if(finish || !boss.DevHasNext)
            {
                if(current==0)District.DevFinishPit(h);
                else boss.DevEndBoss();
            }
            else boss.DevAdvance();
        }
        internal void NextBoss()
        {
            int next=NextFight;
            if(ActiveFight>=0)AdvanceFight(true);
            if(next<3)StartBoss(next);
        }
    }
}
