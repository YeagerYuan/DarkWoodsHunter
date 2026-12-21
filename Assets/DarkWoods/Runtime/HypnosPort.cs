using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;

namespace DarkWoods
{
    // All references are local to the authored scene. No changes to the open-world progress save.
    [DisallowMultipleComponent,AddComponentMenu("黑暗森林/修普诺斯港/通路与战斗")]
    public sealed class HypnosPort : MonoBehaviour
    {
        [Serializable] public sealed class Volume
        {
            public Transform 中心;
            public Vector3 尺寸;
            public bool Contains(Vector3 p)
            {
                if (!中心) return false;
                Vector3 q=中心.InverseTransformPoint(p);
                return Mathf.Abs(q.x)*2<=尺寸.x && Mathf.Abs(q.y)*2<=尺寸.y && Mathf.Abs(q.z)*2<=尺寸.z;
            }
        }
        [Serializable] public sealed class Room
        {
            public string 编号, 前提, 标题;
            public Volume 触发区;
            public MonsterGate 波次;
        }
        [Serializable] public sealed class Seal
        {
            public string 解除条件;
            public GameObject 防爆门;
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
        [Header("离开战区多远时撤回未完成的波次")]
        [Min(3)]public float 脱战余量=14f;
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
        Room active;
        Hunter hero;
        float armedAt,noticeAfter;
        bool live;
        int shipStage;
        internal bool Met(string id)=>string.IsNullOrEmpty(id)||done.Contains(id);
        [Header("港区镜头")]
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
            if(hero.TryGetComponent<HunterHUD>(out var hud))hud.JoinPort();
            HypnosTransit.Restore(this,hero);
            hero.eye.clearFlags=CameraClearFlags.Skybox;
            hero.eye.farClipPlane=505f;
            ApplyLook();
            foreach(var c in 开关)
                if(c.门 && Met(c.编号) && !c.门.HasOpened)c.门.TryOpen(c.门.颜色);
            foreach(var r in 遭遇)if(Met(r.编号)&&r.波次)r.波次.enabled=false;
            foreach(var obj in 一次物件)if(obj && Met("gone/"+obj.name))obj.SetActive(false);
            armedAt=Time.time+.75f;
            Sync();
            live=true;
        }
        void Say(string s)
        {
            if(string.IsNullOrEmpty(s))return;
            if(hero.portHUD)hero.portHUD.PortRoute(s);
            else hero.Notice(s);
            noticeAfter=Time.time+2.05f;
        }
        static void Set(GameObject go,bool show){if(go && go.activeSelf!=show)go.SetActive(show);}
        void Sync()
        {
            foreach(var g in 闸门)Set(g.防爆门,!Met(g.解除条件));
            foreach(var c in 开关)if(c.按钮)Set(c.按钮.gameObject,Met(c.前提)&&!Met(c.编号));
            foreach(var core in 船上核心)if(core)Set(core.gameObject,Met("P2W")&&!Met("P2"));
            if(Met("P2"))SetGuns(0);
            if(Met("P2W")&&!Met("P2"))SetGuns(3);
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
        void Finish(string id,string msg)
        {
            if(!done.Add(id))return;
            Sync();Say(msg);
        }
        void Update()
        {
            if(!live || !hero || Time.timeScale<=0 || hero.cinematic)return;
            Vector3 p=hero.transform.position;
            if(hero.health<=0 || p.y<落水高度)
            {
                if(hero.health>0)hero.Kill("落入外海");
                if(active!=null && active.波次)active.波次.ResetEncounter();
                active=null;if(shipStage!=0)SetGuns(0);
                return;
            }
            foreach(var c in 开关)
                if(!Met(c.编号)&&c.门&&c.门.HasOpened)Finish(c.编号,c.提示);
            if(active!=null && active.波次.Unlocked)
            {
                string id=active.编号;
                active=null;
                Finish(id,hero.portHUD ? PortDialogue.Cleared(id)
                    : id=="P2W"?"护航已清除，射击舰桥下的红蓝火控核心":"区域肃清　·　通路已恢复");
            }
            if(Met("P2W")&&!Met("P2"))
            {
                bool destroyed=船上核心.Length>0;
                foreach(var core in 船上核心)if(core && core.Remaining>0)destroyed=false;
                if(destroyed)Finish("P2","运输船停火　·　沿原桥返岸，北闸已开");
                else if(shipStage==0)
                    foreach(var room in 遭遇)if(room.编号=="P2W"&&room.触发区.Contains(p))SetGuns(3);
            }
            if(Time.time<armedAt)return;
            if(active==null)
            {
                foreach(var r in 遭遇)
                {
                    if(!r.波次||!Met(r.前提)||Met(r.编号)||!r.触发区.Contains(p))continue;
                    active=r;
                    r.波次.Activate();
                    Say(r.标题);break;
                }
            }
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
                        Say("已离开战区　·　返回时重新挑战本场");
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
                else {armedAt=Time.time+3;Say("无法载入战场，请查看构建场景列表");}
                return;
            }
            if(塔门&&Met("B3")&&Met("R2")&&!Met("P4")&&(p-塔门.position).sqrMagnitude<24)
                Finish("P4","修普诺斯塔　·　人类意识封存库　／　到达入口");
            foreach(var s in 提示牌)
            {
                bool inside=Met(s.前提)&&(string.IsNullOrEmpty(s.失效)||!Met(s.失效))&&s.位置.Contains(p);
                if(!inside)s.here=false;
                else if(!s.here && Time.time>noticeAfter){Say(s.提示);s.here=true;}
            }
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