using System.Linq;
using UnityEngine;

namespace DarkWoods
{
    public partial class Hunter
    {
        internal void DevEquipForGate()
        {
            for(int i=0;i<2;i++)
            {
                if(pack.Equipped(i)==null)pack.PickUp(i==0?Item.红枪:Item.蓝枪,1);
                if(pack.Count((Item)i)<24)pack.Add((Item)i,60,true);
            }
            SyncGuns();
            Select(0);
        }
        internal void DevReady()
        {
            GetComponent<HunterHUD>().DevPrepareCombat();
            HarbourMapUI.ForceClose();
            bag=wheel=map=false;
            Searching=null;
            CancelModalActions();
            stagger=0;
            if(Reconstructing)EndRecovery();
            if(health<=0)Respawn();
            Lock(true);
        }
    }

    public partial class MonsterGate
    {
        internal bool DevRunning=>IsPrimary && started && !cleared;
        internal void DevWithdraw()
        {
            if(!IsPrimary || cleared || !started)return;
            // 普通死亡重置会重启自动波次。切换试战时不要在身后又刷一组。
            StopWaves();
            started=false;
            遭遇启动条件.Listen(Activate,true);
        }

        internal void DevBegin()
        {
            if(!initialized)InitializeGate();
            StopWaves();
            cleared=started=false;
            if(骷髅标志)骷髅标志.SetActive(true);
            foreach(var g in FindObjectsByType<MonsterGate>(FindObjectsSortMode.None))
                if(g.Primary==this)g.GetComponent<PassageDoor>().DevClose();
            Activate();
            if(波次.Count==0)return;
            var groups=波次[0].怪物清单;
            // 旧教程中有整行未初始化的 Inspector 数据。试战只借用其站位，怪物仍由主门决定。
            if(Hunter.Current.Prologue && HasLegacyRoster && !groups.Any(g=>g?.怪物 && g.数量>0) &&
               groups.Any(g=>g?.怪物 && g.数量==0 && g.生命倍率==0 && g.弹速倍率==0))
            {
                var anchor=绑定的出生点.First(p=>p).transform;
                var preview=groups.Where(g=>g?.怪物 && g.数量==0 && g.生命倍率==0 && g.弹速倍率==0)
                    .Select(g=>new GateGroup{怪物=g.怪物,出生位置=g.出生位置?g.出生位置:anchor}).ToList();
                Debug.LogWarning("首波数量和倍率为零，调试按怪物原型各生成 1 只，未修改门配置。",this);
                BeginWave(preview);
            }
            else BeginWave();
        }

        internal void DevFinish()
        {
            StopWaves();
            WavesStarted=TotalWaves;
            externalMet=started=true;
            if(!cleared)
            {
                cleared=true;
                OpenGroup(false);
                Reward?.TryGrant();
                Completed?.Invoke(this);
            }
        }

        internal bool DevAdvanceWave()
        {
            int n=WavesStarted;
            if(n>=TotalWaves){DevFinish();return true;}
            StopWaves();WavesStarted=n;
            BeginWave();
            return false;
        }
    }

    public sealed partial class HypnosPort
    {
        // 只对定位和试战列表排序。E5 是盐仓到转运廊之间的外堤支线。
        static readonly string[] GateRoute =
        {
            "FAC01", "FAC02", "FAC03", "E1", "E2", "P2W", "E3", "E5", "E4",
            "RD01", "RD02", "RD03", "E6", "E7"
        };

        public Room DevRoom(MonsterGate gate) =>
            遭遇?.FirstOrDefault(r => r?.波次 && r.波次.Primary == gate);

        public static int DevRouteOrder(Room room)
        {
            int index = System.Array.IndexOf(GateRoute, room?.编号);
            return index >= 0 ? index : int.MaxValue;
        }

        public static string DevRoomLabel(Room room) =>
            room.编号 + (room.编号 == "E5" ? "（可选）" : "") + "　" + room.标题;

        internal void DevWithdraw()
        {
            EndWhale(false);
            active=null;
            if(shipStage!=0)SetGuns(0);
            if(Met("P2W") && !Met("P2"))
            {
                done.Remove("P2W");
                foreach(var core in 船上核心)if(core)core.DevResetCore();
            }
        }

        internal void DevActivate(Room room)
        {
            active=room;
            if(room==null)return;
            done.Remove(room.编号);
            if(room.编号=="P2W")
            {
                done.Remove("P2");
                if(UsesWhale){StartWhale(room);return;}
                foreach(var core in 船上核心)if(core)core.DevResetCore();
                Sync();
                hero.portHUD?.Cue(HunterHUD.PortCue.Deck,"P2");
                SetGuns(1);
            }
        }
    }

    public partial class DevDebugController
    {
        public bool CanTravel=>h && h.arena && !h.cinematic && !h.Driving && !HarbourWorld.Loading;
        internal HypnosPort Port=>h.arena.GetComponent<HypnosPort>();
        internal PortDistrict District=>h.arena.GetComponent<PortDistrict>();

        void PrepareTravel()
        {
            if(Popup)ui.SetOpen(false);
            SetFlight(false);
            h.DevReady();
            if(Port)Port.DevWithdraw();
            if(District)District.DevWithdraw(h);
            foreach(var gate in Here<MonsterGate>())gate.DevWithdraw();
            foreach(var road in Here<RoadTraining>())if(road.Running)road.CancelAttempt();
            foreach(var bolt in Here<EnemyBolt>()){bolt.gameObject.SetActive(false);Destroy(bolt.gameObject);}
            Physics.SyncTransforms();
        }

        static bool Landing(Vector3 origin, HypnosPort.Volume zone,out Vector3 point)
        {
            // 从战区内部向外找有地面且能容纳角色的落点，避开墙、货架和出生门。
            for(int i=0;i<81;i++)
            {
                float angle=i*2.4f;
                Vector3 offset=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*Mathf.Sqrt(i)*.82f;
                var ray=origin+offset+Vector3.up*.7f;
                foreach(var hit in Physics.RaycastAll(ray,Vector3.down,16,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore).OrderBy(v=>v.distance))
                {
                    if(hit.normal.y<.75f || hit.collider.GetComponentInParent<Hunter>() ||
                       hit.collider.GetComponentInParent<Monster>() || hit.collider.GetComponentInParent<PassageDoor>())continue;
                    point=hit.point+Vector3.up*.045f;
                    if(zone?.中心 && !zone.Contains(point))continue;
                    if(!Physics.CheckCapsule(point+Vector3.up*.37f,point+Vector3.up*1.49f,.34f,
                            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return true;
                }
            }
            point=default;return false;
        }

        public bool StartGate(MonsterGate gate)
        {
            gate=gate?gate.Primary:null;
            if(!CanTravel || !gate || !gate.isActiveAndEnabled || gate.gameObject.scene!=gameObject.scene)return false;
            var room=Port?Port.DevRoom(gate):null;
            var zone=room?.触发区;
            var anchors=gate.波次.SelectMany(w=>w.怪物清单).Where(m=>m?.出生位置).Select(m=>m.出生位置.position).ToArray();
            if(anchors.Length==0 && h.Prologue && gate.HasLegacyRoster)
                anchors=gate.绑定的出生点.Where(p=>p).Select(p=>p.transform.position).ToArray();
            var focus=anchors.Length>0?anchors.Aggregate(Vector3.zero,(a,b)=>a+b)/anchors.Length:gate.transform.position;
            var marker=gate.调试落点;
            var origin=marker?marker.position:zone?.中心?zone.中心.position:gate.战区中心?gate.战区中心.position:
                gate.遭遇启动条件.位置触发点?gate.遭遇启动条件.位置触发点.transform.position:
                anchors.Length>0?Vector3.MoveTowards(focus,gate.transform.position,3f):gate.transform.position-gate.transform.forward*2.5f;
            Physics.SyncTransforms();
            if(!Landing(origin,zone,out var point))
            {
                Debug.LogWarning("战区没有安全落点，请在主门指定地面上的调试落点。",gate);
                h.Notice("没有安全落点，请指定主门的调试落点");return false;
            }
            PrepareTravel();
            var direction=Vector3.ProjectOnPlane(focus-point,Vector3.up);
            float yaw=marker?marker.eulerAngles.y:direction.sqrMagnitude>.1f?Quaternion.LookRotation(direction).eulerAngles.y:gate.transform.eulerAngles.y;
            h.DevPosition(point,yaw,true);
            foreach(var road in Here<RoadTraining>())if(road.主门==gate)road.CancelAttempt();
            if(Port)Port.DevActivate(room);
            if(!(Port && Port.UsesWhale && room?.编号=="P2W"))gate.DevBegin();
            h.Notice("调试开战 · "+(room?.标题??gate.name));
            return true;
        }
    }
}
