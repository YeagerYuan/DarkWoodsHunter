using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;

namespace DarkWoods
{
    // All references are local to the authored scene. No changes to the open-world progress save.
    [DisallowMultipleComponent,AddComponentMenu("黑暗森林/修普诺斯港/通路与战斗")]
    public sealed partial class HypnosPort : MonoBehaviour
    {
        [Serializable] public sealed class Volume
        {
            public Transform 中心;
            public Vector3 尺寸;
            public bool Contains(Vector3 p) => Contains(p, 0);
            internal bool Contains(Vector3 p, float margin)
            {
                if (!中心) return false;
                Vector3 q=中心.InverseTransformPoint(p);
                return Mathf.Abs(q.x)<=尺寸.x*.5f+margin && Mathf.Abs(q.y)<=尺寸.y*.5f+margin &&
                       Mathf.Abs(q.z)<=尺寸.z*.5f+margin;
            }
        }
        [Serializable] public sealed class Room
        {
            public string 编号, 前提, 标题;
            public Volume 触发区;
            public MonsterGate 波次;
            // 只给正式港区的小关绑定。离开后主门和敌人各自保留状态。
            internal HypnosPort Port;
            internal bool Away => Port && Port.active != this;
        }
        [Serializable] public sealed class Seal
        {
            public string 解除条件;
            public GameObject 防爆门;
            [Min(.1f)] public float 开启秒数 = 1.15f;
            [NonSerialized] internal PassageDoor drive;
        }
        [Serializable] public sealed class Control
        {
            public string 编号, 前提, 提示;
            public ColorSwitch 按钮;
            public ColorGate 门;
        }
        [Serializable] public sealed class Visit
        {
            public string 编号, 前提, 标题, 场景;
            public Volume 入口;
            public Transform 回程;
        }
        [Serializable] public sealed class Sign
        {
            public string 前提, 失效, 提示;
            public Volume 位置;
            [NonSerialized] public bool here;
        }
        [Header("小关撤离与续战（米）")]
        [Tooltip("正式港区离开触发区多远后暂停补兵和波次，保留幸存敌人；旧版港区仍按此距离重置。")]
        [Min(3)]public float 脱战余量=14f;
        [Tooltip("小兵离玩家超过此距离时停止攻击，沿来路返回驻点。")]
        [Min(2)] public float 小兵回位距离=24f;
        [Tooltip("回位中的小兵在此距离内重新警戒，实际值不超过回位距离。")]
        [Min(1)] public float 小兵重新警戒距离=18f;
        public Room[] 遭遇;
        public Seal[] 闸门;
        public Control[] 开关;
        public Visit[] 战场;
        public Sign[] 提示牌;
        public GameObject[] 一次物件;
        public MemoryTerminal[] 记忆体;
        public BreakableBarrier[] 船上核心;
        public ProjectileEmitter[] 甲板炮;
        public Transform 塔门;
        public float 落水高度=-3.25f;

        internal readonly HashSet<string> done=new();
        internal Dictionary<string,EncounterReward.State> rewards;
        internal EncounterReward.State RewardState(string id)
            => rewards!=null && rewards.TryGetValue(id,out var value) ? value : null;
        internal Dictionary<string,EncounterReward.State> CaptureRewards()
        {
            var result=new Dictionary<string,EncounterReward.State>();
            void Save(string id,EncounterReward award)
            {
                if(award && award.Granted) result[id]=award.Capture();
            }
            foreach(var r in 遭遇)if(r.波次)Save(r.编号,r.波次.Reward);
            if(TryGetComponent<PortDistrict>(out var district))
            {
                Save("P1",district.铸造场奖励);
                Save("P3",district.中枢奖励);
            }
            return result;
        }
        Room active;
        internal Room ActiveRoom => active;
        Hunter hero;
        float armedAt;
        bool live;
        int shipStage;
        internal bool ShipBattle => active?.编号=="P2W" || (Met("P2W") && !Met("P2") && shipStage!=0);
        internal bool Met(string id)=>string.IsNullOrEmpty(id)||done.Contains(id);
        // 场景可只替换打印机外壳。未指定的关卡沿用设备导入时的涂装。
        [HideInInspector] public Material 打印机原漆, 打印机海蓝漆, 打印机灰绿漆;
        [HideInInspector] public Mesh 记忆体机柜;

        [Serializable]
        public struct SignalFinish
        {
            public Material 原材质, 港区材质;
        }
        [HideInInspector] public SignalFinish[] 中枢外壳;

        // T20 在 TrafficNexus.Awake 内装配。只换本关登记的机壳，不碰灯镜和战斗状态。
        void DressSignalTower()
        {
            if (中枢外壳 == null || 中枢外壳.Length == 0 || !TryGetComponent<PortDistrict>(out var district)
                || !district.路口 || !district.路口.机体) return;
            var slots = new List<Material>();
            foreach (var shell in district.路口.机体.GetComponentsInChildren<MeshRenderer>())
            {
                if (!shell.enabled) continue;
                shell.GetSharedMaterials(slots);
                bool changed = false;
                for (int i = 0; i < slots.Count; i++)
                    foreach (var pair in 中枢外壳)
                    {
                        if (!pair.原材质 || slots[i] != pair.原材质 || !pair.港区材质) continue;
                        slots[i] = pair.港区材质;
                        changed = true;
                        break;
                    }
                if (changed) shell.SetSharedMaterials(slots);
            }
        }

        [Header("港区镜头")]
        [Tooltip("场景相机可见距离（米）。正式港区需覆盖南端至封存塔塔冠的最长斜距。")]
        [Min(100)] public float 远景距离=505f;
        [Tooltip("仅调整本关的战斗相机。关闭后沿用通用战斗后处理。")]
        public bool 港区调色=true;
        [Tooltip("桌面端在单相机上平滑远处标牌、格栅和反光。关闭时使用高质量 SMAA。")]
        public bool 时域抗锯齿=true;
        [Range(-20,25)] public float 对比度=8;
        [Range(-25,25)] public float 饱和度=-4;
        [Range(-1,1)] public float 曝光补偿=.11f;

        void ApplyLook()
        {
            if(!港区调色 || !hero.eye || !hero.arena)return;
            var lens=hero.eye.GetUniversalAdditionalCameraData();
            if(!Application.isMobilePlatform)
            {
                bool temporal=时域抗锯齿 && SystemInfo.supportsMotionVectors &&
                    lens.renderType==CameraRenderType.Base && (lens.cameraStack==null || lens.cameraStack.Count==0) &&
                    hero.eye.stereoEnabled==false;
                if(temporal)
                {
                    hero.eye.allowMSAA=false;
                    hero.eye.allowDynamicResolution=false;
                    lens.taaSettings.quality=TemporalAAQuality.High;
                    lens.taaSettings.baseBlendFactor=.713f;
                    lens.taaSettings.jitterScale=.77f;
                    lens.taaSettings.mipBias=-.222f;
                    lens.taaSettings.contrastAdaptiveSharpening=.126f;
                }
                lens.antialiasing=temporal?AntialiasingMode.TemporalAntiAliasing:AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                lens.antialiasingQuality=AntialiasingQuality.High;
            }
            // CombatVfx creates this instance for the active arena only.
            if(!hero.arena.TryGetComponent<UnityEngine.Rendering.Volume>(out var volume))return;
            var look=volume.profile;
            if(look.TryGet<ColorAdjustments>(out var color))
            {
                color.postExposure.Override(曝光补偿);
                color.contrast.Override(对比度);
                color.saturation.Override(饱和度);
            }
            if(look.TryGet<Bloom>(out var bloom))bloom.intensity.Override(.25f);
            if(look.TryGet<Tonemapping>(out var mapping))mapping.mode.Override(TonemappingMode.ACES);
        }
        void Start()
        {
            hero=Hunter.Current;
            if(!hero || hero.gameObject.scene!=gameObject.scene) return;
            foreach(var core in 船上核心)if(core)core.DevShipCore=true;
            if(hero.TryGetComponent<HunterHUD>(out var hud))hud.JoinPort();
            HypnosTransit.Restore(this,hero);
            RestoreTokens();
            SetUpBossRoute();
            DressSignalTower();
            hero.eye.clearFlags=CameraClearFlags.Skybox;
            hero.eye.farClipPlane=远景距离;
            ApplyLook();
            foreach(var c in 开关)
                if(c.门 && Met(c.编号) && !c.门.HasOpened)c.门.TryOpen(c.门.颜色);
            foreach(var r in 遭遇)
            {
                if (!r.波次) continue;
                if (UsesWhale && r.编号!="P2W")
                {
                    r.Port=this;
                    r.波次.PortRoom=r;
                }
                if(Met(r.编号))r.波次.RestoreCompleted(RewardState(r.编号));
            }
            if(TryGetComponent<PortDistrict>(out var district))district.RestoreProgress(hero);
            foreach(var obj in 一次物件)if(obj && Met("gone/"+obj.name))obj.SetActive(false);
            armedAt=Time.time+.75f;
            Sync();
            live=true;
        }
        static void Set(GameObject go,bool show){if(go && go.activeSelf!=show)go.SetActive(show);}
        void Sync()
        {
            foreach(var g in 闸门)
            {
                if(!g.防爆门 || !Met(g.解除条件) || g.drive)continue;
                g.drive=RaiseShutter(g.防爆门,g.开启秒数,!live);
            }
            foreach(var c in 开关)if(c.按钮)Set(c.按钮.gameObject,Met(c.前提)&&!Met(c.编号));
            foreach(var core in 船上核心)if(core)Set(core.gameObject,!UsesWhale && Met("P2W")&&!Met("P2") && core.Remaining>0);
            if(Met("P2"))SetGuns(0);
            if(!UsesWhale && Met("P2W")&&!Met("P2"))SetGuns(3);
        }
        // The existing port shutters are a single moving assembly, including their own BoxCollider.
        internal static PassageDoor RaiseShutter(GameObject panel,float seconds,bool restored)
        {
            if(!panel)return null;
            var drive=panel.GetComponent<PassageDoor>();
            if(!drive)drive=panel.AddComponent<PassageDoor>();
            drive.上滑闸=true;
            drive.右扇=panel.transform;
            drive.开启后常开=true;
            drive.开关用时=Mathf.Max(.1f,seconds);
            drive.单扇行程=panel.TryGetComponent<BoxCollider>(out var box)
                ? Mathf.Abs(panel.transform.localScale.y)*box.size.y+.10f : 5f;
            if(restored)drive.RestoreOpen();
            else drive.OpenAutomatically();
            return drive;
        }
        void SetGuns(int stage)
        {
            shipStage=stage;
            for(int i=0;i<甲板炮.Length;i++)
            {
                var gun=甲板炮[i];if(!gun)continue;
                bool fire=stage>0 && (i==0 || stage>=2);
                if(fire && gun.enabled==false){gun.enabled=true;gun.开始喷射();}
                else if(!fire && gun.enabled){gun.停止喷射();gun.enabled=false;}
            }
        }
        internal void Finish(string id)
        {
            if(!done.Add(id))return;
            RevealToken(id);
            if(TryGetComponent<PortDistrict>(out var district))district.OnCompleted(id);
            Sync();
        }
        // 支线和主路可以先后开战。优先显示玩家实际踏入的关卡，离开后仅挂起原门。
        // 各门独立持有存活敌人、波次和出兵队列，返回时 Activate 会保留进行中的战斗。
        void FocusPortRoom(Vector3 p)
        {
            Room inside = null, nearby = null;
            foreach (var room in 遭遇)
            {
                var gate = room.波次;
                if (!gate || Met(room.编号)) continue;
                if (room.Port && gate.Unlocked) { Finish(room.编号); continue; }
                if (room.触发区.Contains(p) && (gate.EncounterActive || Met(room.前提)))
                {
                    if (inside == null || room == active) inside = room;
                }
                else if (gate.EncounterActive && room.触发区.Contains(p, 脱战余量))
                {
                    if (nearby == null || room == active) nearby = room;
                }
            }
            var next = inside ?? nearby;
            if (next == active) return;
            active = next;
            if (active == null) return;
            if (active.编号 == "P2W") StartWhale(active);
            else active.波次.Activate();
        }

        void Update()
        {
            if(!live || !hero || Time.timeScale<=0 || hero.cinematic)return;
            Vector3 p=hero.transform.position;
            if(hero.health<=0 || p.y<落水高度)
            {
                if(hero.health>0)hero.Kill(p.x>73 && p.z<52?"落入外海":"坠落");
                if(whale)EndWhale(!whale.Alive && whale.State==Leviathan.Stage.下潜);
                if(UsesWhale)
                {
                    foreach(var r in 遭遇)
                        if(r.Port && r.波次 && r.波次.EncounterActive)r.波次.ResetEncounter();
                }
                else if(active!=null && active.波次)active.波次.ResetEncounter();
                active=null;if(shipStage!=0)SetGuns(0);
                return;
            }
            foreach(var c in 开关)
                if(!Met(c.编号)&&c.门&&c.门.HasOpened){
                    Finish(c.编号);
                    hero.portHUD?.Cue(HunterHUD.PortCue.Door,"gate/"+c.编号);
                }
            if(whale)
            {
                if(whale.State==Leviathan.Stage.击破)EndWhale(true);
                return;
            }
            if(active!=null && active.波次.Unlocked)
            {
                string id=active.编号;
                active=null;
                Finish(id);
            }
            if(!UsesWhale && Met("P2W")&&!Met("P2"))
            {
                bool destroyed=船上核心.Length>0;
                foreach(var core in 船上核心)if(core && core.Remaining>0)destroyed=false;
                if(destroyed)Finish("P2");
                else if(shipStage==0)
                    foreach(var room in 遭遇)if(room.编号=="P2W"&&room.触发区.Contains(p))SetGuns(3);
            }
            if(Time.time<armedAt)return;
            if(UsesWhale)
            {
                FocusPortRoom(p);
                if (active != null) return;
            }
            else if(active==null)
            {
                foreach(var r in 遭遇)
                {
                    if(!r.波次||!Met(r.前提)||Met(r.编号)||!r.触发区.Contains(p))continue;
                    active=r;
                    if(r.编号=="P2W")hero.portHUD?.Cue(HunterHUD.PortCue.Deck,"P2");
                    r.波次.Activate();
                    break;
                }
            }
            // 港区原版调试场景保留旧的护航和撤回规则。
            if(active!=null)
            {
                var vSpace=active.触发区;
                if(vSpace.中心)
                {
                    Vector3 delta=vSpace.中心.InverseTransformPoint(p);
                    if(Mathf.Abs(delta.x)>vSpace.尺寸.x*.5f+脱战余量 || Mathf.Abs(delta.z)>vSpace.尺寸.z*.5f+脱战余量)
                    {
                        active.波次.ResetEncounter();
                        if(shipStage!=0)SetGuns(0);
                        active=null;

                        return;
                    }
                }
                if(active.编号=="P2W")
                {
                    int n=Mathf.Max(1,active.波次.WavesStarted);
                    if(n!=shipStage)SetGuns(n);
                }
                return;
            }
            foreach(var v in 战场)
            {
                if(!v.回程||!Met(v.前提)||Met(v.编号)||!v.入口.Contains(p))continue;
                if(HypnosTransit.Enter(this,v,hero))live=false;
                else {armedAt=Time.time+3;Debug.LogError("战场载入失败 "+v.场景);}
                return;
            }
            if(塔门&&Met("B3")&&Met("R2")&&!Met("P4")&&(p-塔门.position).sqrMagnitude<24)
                Finish("P4");
        }
        internal HashSet<string> Capture()
        {
            var state=new HashSet<string>(done);
            // Destroyed Unity objects lose their names. Cache the identifiers before play.
            for(int i=0;i<一次物件.Length;i++)
                if(!一次物件[i] || !一次物件[i].activeSelf)state.Add("gone/"+ids[i]);
            return state;
        }
        string[] ids;
        void Awake()
        {
            PrepareToken(ref 工业核心掉落点, Item.巴贝奇的工业核心);
            PrepareToken(ref 守卫核心掉落点, Item.利维坦的守卫核心);
            PrepareToken(ref 通讯核心掉落点, Item.赫尔墨斯的通讯核心);
            ids=new string[一次物件.Length];
            for(int i=0;i<ids.Length;i++)ids[i]=一次物件[i]?一次物件[i].name:i.ToString();
        }
        void OnDrawGizmosSelected()
        {
            void Draw(Volume v,Color col)
            {
                if(v==null||!v.中心)return;
                Gizmos.color=col;
                Gizmos.matrix=v.中心.localToWorldMatrix;Gizmos.DrawWireCube(Vector3.zero,v.尺寸);
            }
            if(遭遇!=null)foreach(var r in 遭遇)Draw(r.触发区,Color.yellow);
            if(战场!=null)foreach(var v in 战场)Draw(v.入口,Color.cyan);
            if(提示牌!=null)foreach(var s in 提示牌)Draw(s.位置,Color.white);
            Gizmos.matrix=Matrix4x4.identity;
        }
    }
}
