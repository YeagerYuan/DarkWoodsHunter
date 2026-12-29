using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace DarkWoods
{
    [Serializable] public class Group { public MonsterData 怪物; [Min(1)]public int 数量=1; }
    [Serializable] public class Wave {public string 名称; public List<Group> 怪物清单=new List<Group>();}
    [DefaultExecutionOrder(-80)]
    public class Arena : MonoBehaviour
    {
        public const string HarbourScene="Assets/DarkWoods/Game/Scenes/灰潮港.unity";
        public const string NexusScene="Assets/DarkWoods/Game/Scenes/交通中枢.unity";
        public bool FreeExplore { get; private set; }
        public bool NexusBattle { get; private set; }
        public enum Mode { 极性战斗, 首领遭遇, 白盒, 经典靶场, 基础, 射击, 恐怖 }
        public Mode mode; [Range(1,4)]public int 射击示例本地玩家数=1; public LocalShooterSession localMatch{get;private set;}
        public GameLibrary library;
        public PlayerBalance balance;
        [Tooltip("仅影响瞄准、射击和视线。港区的防坠边界不遮挡射线，行走仍受限。")]
        public LayerMask 射击检测层 = Physics.AllLayers;
        public bool 手工波次,自动进波=true,训练场补给;
        public int 同屏上限=3,刷怪模式;
        public float 波次延迟=1.25f;
        public Vector3 工蜂权重=new Vector3(60,25,15);
        public List<Wave> 波次=new List<Wave>();
        [NonSerialized]public ArenaObject[] objects;
        [NonSerialized]public Vector3 spawnPosition;
        [NonSerialized]public int wave,teamKills;
        public Quaternion EntryRotation { get; private set; }
        Hunter player; readonly Queue<MonsterData> pending=new Queue<MonsterData>();readonly List<Monster> tracked=new List<Monster>();

        internal MassOrb ActiveMassOrb;
        internal readonly MassOrb[] FlyingMassOrbs = new MassOrb[2];
        public bool UsesMonsterGates { get; private set; }
        float next;int spawnSlot; bool started;
        public bool IsPolarity=>mode==Mode.极性战斗||mode==Mode.首领遭遇||mode==Mode.白盒;
        // 灰潮港的街区子场景与主场景属于同一个世界。
        bool InWorld(GameObject o)=>o.scene==gameObject.scene||HarbourWorld.SameWorld(o,gameObject);
        public void RefreshObjects()=>objects=FindObjectsByType<ArenaObject>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).Where(o=>InWorld(o.gameObject)).ToArray();
        internal Leviathan Whale {get; set;}
        public NyxEncounter Nyx {get; private set;}
        internal NyxPortal TowerGate {get; set;}
        // 西舷封锁只限制玩家移动，允许瞄准另一侧的孵化仓和跨船独眼。
        internal bool IsDeckBoundary(Collider hit)=>Whale && hit==Whale.BridgeWall;
        void Awake(){
            if(NyxFinale.IsBackdrop(gameObject.scene)){enabled=false;return;}
            Whale=GetComponent<Leviathan>();
            Nyx=GetComponent<NyxEncounter>();
            if(IsPolarity && gameObject.scene.name!="零号摄影棚")gameObject.AddComponent<BattleScore>();
            FreeExplore=gameObject.scene.path==HarbourScene;
            NexusBattle=gameObject.scene.path==NexusScene;
            UsesMonsterGates = FindObjectsByType<MonsterGate>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(g => InWorld(g.gameObject));
            RefreshObjects();var start=objects.FirstOrDefault(p=>p.类型==Role.出生点);
            spawnPosition=start?start.transform.position:new Vector3(0,.2f,0);
            if(start&&Physics.Raycast(spawnPosition+Vector3.up*.15f,Vector3.down,out var ground,2.2f,-1,QueryTriggerInteraction.Ignore))spawnPosition=ground.point+Vector3.up*.025f;
            var p=new GameObject("玩家");p.SetActive(false);EntryRotation = start ? Quaternion.Euler(0,start.transform.eulerAngles.y,0) : Quaternion.identity;p.transform.SetPositionAndRotation(spawnPosition,EntryRotation);
            var c=new GameObject("第一人称相机");c.tag="MainCamera";c.transform.SetParent(p.transform,false);var cam=c.AddComponent<Camera>();cam.nearClipPlane=.035f;cam.farClipPlane=400;cam.fieldOfView=77;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.14f,.19f,.25f);c.AddComponent<AudioListener>();
            CombatVfx.Install(this,cam);player=p.AddComponent<Hunter>();player.arena=this;player.eye=cam;p.AddComponent<HunterHUD>();p.SetActive(true);TouchControls.Install(gameObject);if(mode==Mode.射击){localMatch=gameObject.AddComponent<LocalShooterSession>();localMatch.Configure(this,player,射击示例本地玩家数);}
        }
        void Start(){HarbourWorld.WhenReady(Begin);}
        void Begin(){
            if(!this)return;
            RefreshObjects();
            UsesMonsterGates = FindObjectsByType<MonsterGate>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(g => InWorld(g.gameObject));
            tracked.AddRange(FindObjectsByType<Monster>(FindObjectsSortMode.None));
            if(!UsesMonsterGates)foreach(var point in objects.Where(o=>o.类型==Role.怪物布设&&o.波次==0))FromPoint(point);
            // 旧版铸造场也可能开启训练场补给，始终以场景实际摆放为准。
            if(训练场补给 && gameObject.scene.path!=P15Layout.ScenePath &&
               !objects.Any(o=>o.类型==Role.弹药桌) && library.补给台)
            {
                Instantiate(library.补给台,spawnPosition+player.transform.forward*2+player.transform.right*1.5f,player.transform.rotation);
                RefreshObjects();
            }
            if(!UsesMonsterGates && mode==Mode.白盒)Whitebox(0);
            next=Time.time+波次延迟;
        }
        void Whitebox(int index){
            foreach(var e in tracked)if(e)Destroy(e.gameObject);tracked.Clear();pending.Clear();wave=0;
            Vector3[] offsets=index==0?new[]{new Vector3(0,0,14),new Vector3(-3.2f,0,12.5f),new Vector3(3.2f,0,12.5f)}:index==1?new[]{new Vector3(0,0,14)}:new[]{new Vector3(-2.6f,0,14),new Vector3(2.6f,0,14)};
            for(int i=0;i<offsets.Length;i++){var e=Spawn(library.Get("DA_Drone_Standard"),spawnPosition+player.transform.rotation*offsets[i]+Vector3.up*.65f);if(e){e.startingColor=index==0?(i+2)%3:i%2;e.dummy=index==0;e.whitebox=true;}}
        }
        public void SetMode(int m){if(FreeExplore||UsesMonsterGates)return;if(mode==Mode.白盒){Whitebox(m);return;}if(mode!=Mode.极性战斗&&mode!=Mode.白盒)return;刷怪模式=m;手工波次=false;foreach(var e in tracked)if(e)Destroy(e.gameObject);tracked.Clear();pending.Clear();wave=0;started=false;next=Time.time+.25f;}
        public Monster Spawn(MonsterData m,Vector3 pos){
            if(!m||!m.外观)return null;
            var o=Instantiate(m.外观,pos,Quaternion.identity);
            var unit=o.GetComponent<Monster>();
            if(!unit)unit=o.AddComponent<Monster>();
            unit.data=m;
            unit.PlaceBaseOnGround();
            unit.health=m.生命;unit.dummy=m.name.Contains("Dummy");
            tracked.Add(unit);
            return unit;
        }
        void FromPoint(ArenaObject p){var unit=Spawn(p.怪物,p.transform.position);if(unit){unit.transform.rotation=p.transform.rotation;if(p.生命覆写>0)unit.health=p.生命覆写;}}
        Vector3 Point(){
            var places=objects.Where(p=>p&&(p.类型==(刷怪模式==2?Role.木桩出生点:Role.工蜂出生点))).ToArray();
            if(places.Length>0)return places[(spawnSlot++)%places.Length].transform.position;
            return spawnPosition+Quaternion.Euler(0,(spawnSlot++%8)*45,0)*player.transform.forward*8+Vector3.up*.65f;
        }
        MonsterData Standard(){
            if(刷怪模式==2)return library.Get("DA_Drone_Dummy");
            float roll=UnityEngine.Random.value*(工蜂权重.x+工蜂权重.y+工蜂权重.z);
            return library.Get(roll<工蜂权重.x?"DA_Drone_Standard":roll<工蜂权重.x+工蜂权重.y?"DA_Drone_Striker":"DA_Drone_Tanker");
        }
        public void NextWave(){
            if (FreeExplore || UsesMonsterGates) return;
            if (手工波次 && wave >= 波次.Count && !objects.Any(o => o && o.类型 == Role.怪物布设 && o.波次 > wave)) return;
            started=true;wave++;player.WaveChanged(wave);foreach(var p in objects.Where(o=>o.类型==Role.怪物布设&&o.波次==wave))FromPoint(p);
            if(手工波次){if(wave<=波次.Count)foreach(var g in 波次[wave-1].怪物清单)for(int i=0;i<g.数量;i++)if(g.怪物)pending.Enqueue(g.怪物);}
            else if(mode==Mode.极性战斗||mode==Mode.白盒||mode==Mode.射击){int n=刷怪模式==2?1:Mathf.Max(1,同屏上限);for(int i=0;i<n;i++)pending.Enqueue(Standard());}
            next=Time.time+波次延迟;
        }
        internal void DevDiscardPending()=>pending.Clear();
        internal bool DevHasEncounter=>!FreeExplore && !UsesMonsterGates &&
            (pending.Count>0 || tracked.Any(m=>m && m.health>0) ||
             (手工波次 && started && wave<波次.Count));
        internal void DevFinishWaves()
        {
            pending.Clear();
            foreach(var m in tracked)if(m)m.DevEndBoss();
            tracked.Clear();
            if(手工波次)
            {
                wave=Mathf.Max(wave,波次.Count);
                foreach(var o in objects)if(o && o.类型==Role.怪物布设)wave=Mathf.Max(wave,o.波次);
            }
            // 阻止无限训练场在下一帧补兵。手动再开波次仍可正常使用。
            next=float.PositiveInfinity;
        }
        void Update(){
            if(Time.timeScale<=0)return;
            if(DevDebugController.FrozenAI)return;

            if(!player||player.health<=0)return;
            tracked.RemoveAll(e=>!e||e.health<=0);
            foreach(var platform in objects.Where(o=>o&&o.类型==Role.弹射浮台)){
                var tower=tracked.Find(e=>e.Pulsing&&e.data.种类==Family.叹息之塔&&Mathf.Abs(e.LockedHeight-platform.transform.position.y)<=e.data.共鸣半宽);platform.Alarm(tower,tower?tower.warningColor:0);}
            if(FreeExplore || mode!=Mode.极性战斗 || UsesMonsterGates)return;
            if(pending.Count>0&&tracked.Count<同屏上限){Spawn(pending.Dequeue(),Point());return;}
            if (手工波次 && pending.Count == 0 && tracked.Count == 0 && wave >= 波次.Count &&
                !objects.Any(o => o && o.类型 == Role.怪物布设 && o.波次 > wave))
                return;
            if(手工波次&&波次.Count==0&&!objects.Any(o=>o.类型==Role.怪物布设))return;
            if(Time.time<next)return;
            if(!手工波次 && 刷怪模式==1&&tracked.Count<同屏上限){Spawn(Standard(),Point());next=Time.time+.75f;}
            else if(pending.Count==0&&tracked.Count==0&&(!started||自动进波))NextWave();
        }
        public System.Collections.Generic.IReadOnlyList<Monster> Monsters=>tracked;
        internal void TrackResident(Monster boss)
        {
            if(boss && !tracked.Contains(boss))tracked.Add(boss);
        }
        public Monster Boss=>tracked.FirstOrDefault(m=>m&&m.Major&&!m.EnteringFurnace);
        public ArenaObject Nearby(Hunter p){
            var ray=new Ray(p.eye.transform.position,p.eye.transform.forward);
            float reach = p.ThirdPersonPreview
                ? Vector3.Distance(p.eye.transform.position, p.transform.position + Vector3.up * 1.4f) + 3.6f
                : 3.6f;
            float closest=reach;
            ArenaObject best=null;
            foreach(var hit in Physics.RaycastAll(ray,closest,-1,QueryTriggerInteraction.Collide))
            {
                if(hit.distance>closest || hit.transform.IsChildOf(p.transform)) continue;
                var car = hit.collider.GetComponentInParent<TrafficCarMonster>();
                if(car && car.Dead) continue;
                var item=hit.collider.GetComponentInParent<ArenaObject>();
                bool pickup=item && item.isActiveAndEnabled && item.Interactable && item.类型!=Role.弹射浮台;
                if(hit.collider.isTrigger && !pickup) continue;
                closest=hit.distance;
                best=pickup ? item : null;
            }
            foreach(var item in objects)
                if(item && item.isActiveAndEnabled && item.Interactable && item.AimAtVisual(ray,ref closest)) best=item;
            if(!best)
            {
                float sphereClosest = closest;
                foreach(var hit in Physics.SphereCastAll(ray, .16f, closest, -1, QueryTriggerInteraction.Collide))
                {
                    if(hit.distance>sphereClosest || hit.transform.IsChildOf(p.transform)) continue;
                    var item=hit.collider.GetComponentInParent<ArenaObject>();
                    bool pickup=item && item.isActiveAndEnabled && item.Interactable && item.类型!=Role.弹射浮台;
                    if(!pickup) continue;
                    if(Physics.Linecast(p.eye.transform.position, item.Focus, out var wall, -1, QueryTriggerInteraction.Ignore)
                        && !wall.transform.IsChildOf(p.transform) && !wall.transform.IsChildOf(item.transform)
                        && !(wall.collider.GetComponentInParent<TrafficCarMonster>() is TrafficCarMonster wreck && wreck.Dead))
                        continue;
                    sphereClosest=hit.distance;
                    best=item;
                }
            }
            // Loose loot still needs the reticle. Tables also respond at arm's reach.
            if(!best && p.portHUD){
                var eye=p.eye.transform.position;
                float nearest=2.25f*2.25f;
                foreach(var prop in objects){
                    if(!prop || !prop.isActiveAndEnabled || prop.类型!=Role.弹药桌)continue;
                    var delta=prop.Focus-eye;
                    float dist=delta.sqrMagnitude;
                    if(dist>nearest || Vector3.Dot(p.eye.transform.forward,delta)<0)continue;
                    if(Physics.Linecast(eye,prop.Focus,out var wall,-1,QueryTriggerInteraction.Ignore)
                        && !wall.transform.IsChildOf(prop.transform) && !wall.transform.IsChildOf(p.transform))continue;
                    best=prop;nearest=dist;
                }
            }
            return best;
        }
        public void Interact(Hunter p){var prop=Nearby(p);if(prop)prop.Use(p);
        }
    }
}
