using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    // 位于运输船甲板中心，船长为 Z 轴。所有时间只在玩家存活时推进。
    public sealed partial class Leviathan : MonoBehaviour
    {
        public LeviathanSettings 配置;
        public Material 白模材质;
        public enum Stage { 潜航, 水圈, 喷发, 间隔, 浮出, 拦截, 上浮, 预警, 激光, 僵直, 下潜, 击破, 护卫, 入场 }
        public Stage State { get; private set; }
        public float Life { get; private set; }
        public float Shield { get; private set; }
        public bool Alive => Life>0 || changingPhase;
        public string Cue => State switch {
            Stage.水圈 or Stage.喷发 or Stage.间隔 => podStage.HasValue ? "避开水柱，蓝枪击破蓝仓" : "避开甲板水柱",
            Stage.浮出 or Stage.拦截 => "蓝枪击破蓝仓，避开白仓",
            Stage.预警 or Stage.激光 => Sweeping ? "跟随圆阵举蓝盾，瞄准独眼" : "进入蓝线举蓝盾，瞄准独眼",
            Stage.僵直 => "红枪攻击独眼",
            Stage.击破 => "已击破",
            _ => "潜航"
        };

        static readonly Color Blue=new(.025f,.38f,1);
        static readonly Color Steel=new(.23f,.32f,.38f);
        MarineRig body;
        float pose, divePose;
        Transform whale;
        GameObject shell, stripe, eye;
        WhaleBeam beamArt;
        readonly List<GameObject> marks=new();
        readonly List<MarineSpray> jets=new();
        MarineSpray breach,impact,contactMist;
        DeckTorrent torrents;
        float sprayAge, impactAge;
        Vector3 entryPoint, exitPoint;
        readonly Dictionary<Collider,float> buoys=new();
        readonly Dictionary<Collider,DeviceRig> incubators=new();
        LeviathanStorm storm;
        internal Collider BridgeWall;
        readonly RaycastHit[] reflectedHits=new RaycastHit[8];
        internal float SeaLevel=>PortDeck?-1.54f:-2.88f;
        float left, duration, lane, nextHit, side;
        int wave;
        bool sprayed;
        Hunter Player=>Hunter.Current;
        public int PhaseIndex {get;private set;}
        public LeviathanPhase CurrentPhase=>配置.阶段[PhaseIndex];
        LeviathanPhase C=>CurrentPhase;
        float diveDepth,originalShell;
        internal bool PortDeck;
        Vector3 Head=>transform.TransformPoint(side*C.鲸首离中线,配置.核心高度+leap,Sweeping ? whaleLane : lane);
        float Progress=>1-Mathf.Clamp01(left/Mathf.Max(.001f,duration));
        GameObject Shape(string label,PrimitiveType type,Transform parent,Vector3 pos,Vector3 size,Color color,bool solid=false)
        {
            var o=Effects.Shape(label,type,parent,pos,size,color,solid);
            var r=o.GetComponent<Renderer>();
            r.sharedMaterial=白模材质;
            Effects.Tint(r,color);
            return o;
        }
        void Start()
        {
            if(!配置 || 配置.Count==0 || !白模材质){enabled=false;return;}
            if(PortDeck && showArrival){StartArrival();return;}
            if(!PortDeck)Player.eye.backgroundColor=RenderSettings.fogColor;
            if(!PortDeck)
            {
                if(TryGetComponent<Arena>(out var arena))
                    arena.射击检测层 = arena.射击检测层.value & Physics.DefaultRaycastLayers;
                foreach(var root in gameObject.scene.GetRootGameObjects())
                    if(root.name=="运输船 · P2 白盒")LeviathanDeck.Dress(root.transform);
                BuildApproach();
            }
            BuildWhale();
            storm=LeviathanStorm.StartFor(this);
            beamArt=new WhaleBeam(transform);
            WarmDeck();
            BeginPhase(startPhase);
        }
        void BuildWhale()
        {
            whale=new GameObject("独眼鲸").transform;
            whale.SetParent(transform,false);
            float scale=Mathf.Max(1,配置.鲸体倍率);
            if(!PortDeck)RenderSettings.fogEndDistance=Mathf.Max(RenderSettings.fogEndDistance,scale*72);
            if(!PortDeck)Player.eye.farClipPlane=Mathf.Max(Player.eye.farClipPlane,scale*70);
            body=MarineRig.Create(whale,"LV01");
            torrents=DeckTorrent.Create(transform);
            breach=MarineSpray.Create(transform,false);
            impact=MarineSpray.Create(transform,false);
            BuildBreakers();
            contactMist=MarineSpray.Create(transform,false);
            // The logical target stays in metres regardless of visual scale or pose.
            eye=Shape("红色核心",PrimitiveType.Sphere,whale,Vector3.zero,Vector3.one*配置.核心半径*2,Color.red,true);
            eye.GetComponent<Renderer>().enabled=false;
            shell=new GameObject("蓝色护盾");
            shell.transform.SetParent(whale,false);
            float r=originalShell=ShellRadius;
            for(int i=0;i<9;i++)
            {
                var ring=Effects.Ring(shell.transform,Color.Lerp(Blue,new Color(.1f,.68f,.94f),i/9f),r*(i==0?.018f:.009f));
                ring.transform.localRotation=Quaternion.Euler(90,0,0);
                float z=Mathf.Sin(i*.173f);
                ring.transform.localPosition=Vector3.back*r*z;
                Effects.Radius(ring,r*Mathf.Sqrt(1-z*z)*.94f);
            }
            diveDepth=配置.核心高度+scale*15+5;
            whale.gameObject.SetActive(false);
        }
        void AlignBody(float frame)
        {
            pose=frame;
            body.Sample(frame);
            var model=body.transform;
            float scale=Mathf.Max(1,配置.鲸体倍率)*.245f;
            model.localScale=new Vector3(scale,scale,!Crossing && Sweeping && sweepDirection>0?-scale:scale);
            if(Crossing)OrientCrossing(model);
            else
            {
                float roll=Sweeping?Mathf.Sin(Mathf.Clamp01((frame-1f/6)*1.5f)*Mathf.PI)*-10f:0;
                model.rotation=transform.rotation*Quaternion.Euler(0,sweepDirection*roll,roll);
                if(Sweeping)
                {
                    // 同侧跃起时向甲板侧倾，避免从下方只能看到镜组边缘。保持鲸吻沿船长方向。
                    var axis=Vector3.ProjectOnPlane(body.Lens.TransformVector(Pupil),transform.forward);
                    var aim=Vector3.ProjectOnPlane(DeckFocus-Head,transform.forward);
                    float weight=Mathf.SmoothStep(0,1,Mathf.Min(frame,1-frame)*6);
                    model.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(axis,aim),weight)*model.rotation;
                }
            }
            model.position+=whale.position-body.Lens.TransformPoint(Pupil);
        }
        void LateUpdate()
        {
            if(!body || State==Stage.入场)return;
            if(!whale.gameObject.activeSelf)return;
            float launch=Sweeping?1f/6:.48f;
            switch(State)
            {
                case Stage.上浮:
                case Stage.预警: AlignBody(launch*RiseProgress);break;
                case Stage.激光: if(!Sweeping)AlignBody(.48f+.05f*Progress);break;
                case Stage.下潜:
                    if(!Crossing || left<=C.下潜时间)AlignBody(Mathf.SmoothStep(divePose,1,SinkProgress));
                    break;
            }
        }
        float ShellRadius=>Mathf.Max(配置.核心半径+.15f,C.护盾半径);
        void Enter(Stage stage,float seconds){State=stage;duration=left=seconds;}
        void MarkDeck()
        {
            wave++;
            sprayed=false;
            var sites=WaterSites(C.水柱覆盖率);
            if(sites.Count==0){Surface();return;}
            PrepareWaterWarnings(sites);
            torrents.Prepare(marks,PortDeck,C,WaterRadius);
            Enter(Stage.水圈,C.水柱预警);
            podsWithWater=C.水柱与孵化仓同时出现 && wave>=C.水柱波数;
            if(podsWithWater)BeginPods();
        }
        RaycastHit[] deckHits=new RaycastHit[12];
        float DeckTop(float x,float z)
        {
            float y=0;
            var origin=transform.TransformPoint(x,7,z);
            int count;
            while((count=Physics.RaycastNonAlloc(origin,Vector3.down,deckHits,8,-1,QueryTriggerInteraction.Ignore))==deckHits.Length)
                System.Array.Resize(ref deckHits,deckHits.Length*2);
            for(int i=0;i<count;i++)
            {
                var hit=deckHits[i];
                if(!hit.collider.GetComponentInParent<Hunter>() && !hit.collider.GetComponentInParent<Monster>())
                    y=Mathf.Max(y,hit.point.y-transform.position.y);
            }
            return y+.07f;
        }
        readonly List<MarineSpray> jetPool=new();
        void WarmDeck()
        {
            WarmTelegraphs();
            StartCoroutine(PrimeSpray());
        }
        System.Collections.IEnumerator PrimeSpray()
        {
            var deck=WaterBounds();
            float area=deck.width*deck.height;
            int count=0;
            foreach(var stage in 配置.阶段)
            {
                if(stage==null || stage.水柱覆盖率<=0)continue;
                var radius=Mathf.Max(.1f,stage.水柱半径);
                int target=Mathf.CeilToInt(area*stage.水柱覆盖率*.017f/(Mathf.PI*radius*radius))+4;
                count=Mathf.Max(count,Mathf.Min(248,target));
            }
            yield return null;
            torrents.ReserveGeometry(count);
            while(jetPool.Count<count)
            {
                PrimeSlots(Mathf.Min(count,jetPool.Count+5));
                yield return null;
            }
        }
        void PrimeSlots(int count)
        {
            EnsureSites(count);
            while(jetPool.Count<count)jetPool.Add(MarineSpray.Create(transform,true));
            torrents.Reserve(count);
        }
        void HideJets()
        {
            foreach(var jet in jets)jet.Frame(Vector3.zero,0,0,0,true);
            jets.Clear();
        }
        void Spray()
        {
            torrents.Frame(0);
            PrimeSlots(marks.Count);
            for(int i=0;i<marks.Count;i++)jets.Add(jetPool[i]);
            Enter(Stage.喷发,C.水柱持续);
            // Show the first foam sample on the exact frame that closes the inner ring.
            for(int i=0;i<jets.Count;i++)
                jets[i].Frame(marks[i].transform.position,.001f,3.73f*WaterRadius,1.51f*C.水柱高度,true);
        }
        void TickSpray()
        {
            torrents.Frame(Progress*C.水柱持续);
            float height=C.水柱高度*Mathf.Clamp01((1-Progress)*6)*Mathf.Clamp01(Progress*9+.05f);
            for(int i=0;i<jets.Count;i++)
            {
                var p=marks[i].transform.position;
                jets[i].Frame(p,Progress,3.73f*WaterRadius,1.51f*C.水柱高度,true);
                var d=Player.transform.position-p;
                if(!sprayed && d.y<height && d.x*d.x+d.z*d.z<=WaterRadius*WaterRadius)
                {
                    Player.Hit(C.水柱伤害,1,Shot.近战,Vector3.up);
                    sprayed=true;
                }
            }
        }
        void Surface()
        {
            BeginPods();
            Enter(Stage.浮出,podLeft);
        }
        void BeginPods()
        {
            podStage=Stage.浮出;
            podLeft=C.浮出时间;
            int blue=Mathf.Min(C.蓝光数量,C.浮标总数);
            for(int i=0;i<C.浮标总数;i++)
            {
                bool live=Random.Range(0,C.浮标总数-i)<blue;
                if(live)blue--;
                int edge=i%2==0?1:-1;
                var surface=BuoySite(edge);
                var o=Shape(live?"蓝光浮标":"白色浮标",PrimitiveType.Sphere,transform,
                    new Vector3(surface.x,-6,surface.z),Vector3.one*(C.浮标半径*2),live?Blue:Color.white,true);
                if(live)CombatVfx.Emission(o.GetComponent<Renderer>(),Blue,4);
                var target=o.GetComponent<Collider>();
                var rig = DeviceRig.Create(o.transform, "Pod");
                if (rig)
                {
                    // 原球继续提供命中体，外壳半径在建模时为 1 米。
                    o.GetComponent<Renderer>().enabled = false;
                    rig.transform.localScale = Vector3.one * .5f;
                    var direction = Vector3.ProjectOnPlane(Player.transform.position - o.transform.position, Vector3.up);
                    if (direction.sqrMagnitude > .01f) rig.transform.rotation = Quaternion.LookRotation(direction);
                    if (live) incubators.Add(target, rig);
                    else rig.WhiteShell();
                }
                buoys.Add(target,live?C.蓝标生命:0);
                heights[target]=surface.y;
                podOrigins[target]=surface.z;
            }
        }
        void FinishPods()
        {
            podStage=null;
            podOrigins.Clear();
            hatchlings.RemoveAll(m=>!m || m.health<=0);
            foreach(var b in buoys)
            {
                if(b.Value<=0){RetireWhite(b.Key,false);continue;}
                Hatch(b.Key.transform.position);
                b.Key.gameObject.SetActive(false);
                Destroy(b.Key.gameObject);
            }
            buoys.Clear();heights.Clear();incubators.Clear();
        }
        void Launch()
        {
            if(podStage.HasValue)FinishPods();
            PrepareRoute();
            whale.rotation=Quaternion.LookRotation(transform.right*side);
            whale.position=Head-Vector3.up*Depth;
            whale.gameObject.SetActive(true);
            AlignBody(0);
            shell.transform.localScale=Vector3.one*(ShellRadius/originalShell);
            shell.SetActive(Shield>0);
            // 预警与上浮共用开火时刻。较长预警的额外时间全部留在水下。
            Enter(Stage.上浮,Shield>0?Mathf.Max(C.上浮时间,C.激光预警):C.上浮时间);
            if(Shield>0 && left<=C.激光预警)Warn();
        }
        void Warn()
        {
            State=Stage.预警;
            BeginBeamWarning();
        }
        void StopBeam()
        {
            beamArt?.Hide();
            if(contactMist)contactMist.gameObject.SetActive(false);
            if(Player)Player.ReflectingBeam=false;
            if(stripe){stripe.SetActive(false);Destroy(stripe);stripe=null;}
            landing=null;
        }
        void TickLaser(float dt)
        {
            Vector3 p=transform.InverseTransformPoint(Player.transform.position);
            bool inside=p.y>=-.5f && p.y<=5f && (Sweeping
                ? p.x*p.x+(p.z-lane)*(p.z-lane)<=C.落点半径*C.落点半径
                : Mathf.Abs(p.z-lane)<=C.激光宽度*.5f && Mathf.Abs(p.x)<=15.8f);
            bool guarding=inside && Player.guard && Player.slot==1;
            float threshold=Mathf.Clamp(C.反射体力门槛,0,LeviathanPhase.MaxReflectionThreshold);
            bool reflect=guarding && Player.stamina>Player.balance.体力上限*threshold/100f;
            Player.ReflectingBeam=reflect;
            var camera=Player.eye.transform;
            // Keep the rendered near end below the reticle. The reflection ray still follows the exact aim.
            float half=1.18f*Mathf.Tan(Player.eye.fieldOfView*.5f*Mathf.Deg2Rad);
            var contact=camera.position+camera.forward*1.18f+half*(camera.right*.14f-camera.up*.68f);
            contactMist.gameObject.SetActive(!reflect && Sweeping);
            if(!reflect && Sweeping)
            {
                var target=DeckFocus;
                beamArt.Show(Head,target,target,false,false,ShellRadius,C.激光宽度);
                contactMist.Frame(target,.44f+.18f*Mathf.Sin(17*Time.time),C.落点半径*3.14f,8.2f,false);
            }
            else if(!reflect)beamArt.Show(Head,transform.TransformPoint(side*16,1.1f,lane),
                transform.TransformPoint(-side*19,1.1f,lane),false,false,ShellRadius,C.激光宽度);
            if(reflect)
            {
                Ray ray=new(camera.position,camera.forward);
                float t=Vector3.Dot(Head-ray.origin,ray.direction);
                float sq=(ray.GetPoint(t)-Head).sqrMagnitude;
                bool hit=t>0 && sq<=ShellRadius*ShellRadius;
                float distance=hit?t-Mathf.Sqrt(ShellRadius*ShellRadius-sq):100;
                var blockNormal=Vector3.zero;
                int count=Physics.RaycastNonAlloc(ray,reflectedHits,distance,Player.ShotMask,QueryTriggerInteraction.Ignore);
                var blocks=count<reflectedHits.Length ? reflectedHits : Physics.RaycastAll(ray,distance,Player.ShotMask,QueryTriggerInteraction.Ignore);
                if(blocks!=reflectedHits)count=blocks.Length;
                for(int i=0;i<count;i++)
                {
                    var block=blocks[i];
                    if(block.collider==BridgeWall || block.distance>distance)continue;
                    distance=block.distance;hit=false;blockNormal=block.normal;
                }
                beamArt.Show(Head,contact,ray.GetPoint(distance),true,hit,ShellRadius,C.激光宽度,blockNormal);
                if(hit)
                {
                    Shield=Mathf.Max(0,Shield-dt);
                    if(Shield<.0001f)Shield=0;
                }
                if(Shield<=0)ExposeCore();
            }
            else if(inside && Time.time>=nextHit)
            {
                Player.Hit(C.激光伤害,1,Shot.近战,Crossing?(DeckFocus-Head).normalized:-transform.right*side);
                if(guarding && Player.health>0)Player.Notice($"体力不足，反射激光需高于 {threshold:0.##}%");
                nextHit=Time.time+C.激光伤害间隔;
            }
        }
        internal bool IsPod(Collider target) => buoys.ContainsKey(target);

        // 保留关卡验收工具的三参数入口，实战另传射线命中点用于跳字。
        internal bool Strike(Collider target,int gun,float damage) =>
            StrikeAt(target,gun,damage,target.bounds.center);

        internal bool StrikeAt(Collider target,int gun,float damage,Vector3 point)
        {
            if(!Alive || changingPhase)return false;
            if(target.gameObject==eye && State==Stage.僵直 && gun==0)
            {
                float previous=Life;
                Life=Mathf.Max(0,Life-damage*C.核心伤害倍率);
                Player.ReportDamage(target.transform,point,previous-Life,true,Life<=0);
                if(!Alive)
                {
                    // 激光停止时已解除孵化怪的战斗能力。保留回海动画直到入水。
                    if(HasNext)
                    {
                        changingPhase=true;
                        Dive();
                        return true;
                    }
                    RestoreWeather();
                    Player.kills++;
                    BossSpeech.Defeated(BossSpeaker.利维坦);
                    CombatVfx.Burst(Head,Color.red,80);
                    Dive();
                }
                return true;
            }
            if((gun!=0 && gun!=1) || damage<=0 || !buoys.TryGetValue(target,out float hp))return false;
            if(hp<=0)
            {
                // 不给命中确认或击杀奖励。先移出集合，避免同帧多发子弹重复孵化。
                buoys.Remove(target);
                heights.Remove(target);
                RetireWhite(target,true);
                return false;
            }
            if(gun!=1)return false;
            Player.ReportDamage(target.transform,point,Mathf.Min(hp,damage),false,hp<=damage);
            if(hp>damage)buoys[target]=hp-damage;
            else
            {
                buoys.Remove(target);heights.Remove(target);
                target.enabled=false;
                if (incubators.Remove(target, out var pod) && pod && StudioRange.Mechanical(Player) is { } range)
                    MechanicalBreak.Play(range, pod.transform, "Pod");
                else DeathBlast.Play(target.transform.position, true, C.浮标半径);
                Destroy(target.gameObject);
            }
            return true;
        }
        void RestoreWeather()
        {
            if(storm)storm.StopStorm();
            storm=null;
        }
        void OnDisable()
        {
            ReleaseCamera();
            HideWaterWarnings();
            ClearSplashes();
            StopBeam();
            RestoreWeather();
            ClearGuards();
            ClearHatchlings();
            ClearRetiringPods();
            if(Player)Player.ReflectingBeam=false;
        }
        void OnDestroy()
        {
            DisposeTelegraphs();
            beamArt?.Dispose();
            if(breakerMesh)Destroy(breakerMesh);
            if(breakerMaterial)Destroy(breakerMaterial);
        }
        void Dive()
        {
            if(State==Stage.激光)RecallHatchlings();
            StopBeam();
            diveAngle=whale.localRotation;
            divePose=Crossing?5f/6:pose;
            Enter(Stage.下潜,C.下潜时间+(Crossing?(1-routeTime)*C.激光持续:0));
        }
        void TickFoam(float dt)
        {
            float scale=Mathf.Max(1,配置.鲸体倍率);
            // 跨船时鲸吻先于独眼入水。以 02L 为参照取实际鲸吻位置。
            bool crossing=Crossing && whale.gameObject.activeSelf;
            float sea=SeaLevel;
            var tip=crossing ? transform.InverseTransformPoint(body.Lens.TransformPoint(10,0,-20)) : Vector3.zero;
            void Burst(MarineSpray spray,ref float age,ref Vector3 point,bool trigger,float width)
            {
                if(trigger && age<0)
                {
                    age=0;
                    point=transform.TransformPoint(C.鲸首离中线-scale*.68f,sea,Sweeping?whaleLane:lane);
                    if(crossing)
                    {
                        var contact=Vector3.Lerp(tip,whale.localPosition,.35f);
                        // 西舷的港池止于码头。越过驳岸的鲸吻只在水面上激起浪花。
                        float x=PortDeck ? Mathf.Max(-31,contact.x) : contact.x;
                        point=transform.TransformPoint(x,sea,contact.z);
                    }
                }
                if(age<0)return;
                age+=dt;
                // 战斗近景降低正面雾幕，水线以上的浪头由弹道飞沫补足。
                ShowSplash(spray,point,age/3.1f,width*scale*.82f,width*scale*(spray==breach?.46f:.64f));
                if(age>3.1f && !trigger)age=-1;
            }
            Burst(breach,ref sprayAge,ref entryPoint,(State is Stage.上浮 or Stage.预警) && RiseProgress>(Crossing?.67f:.52f),22);
            bool touching=crossing && (State is Stage.激光 or Stage.僵直 or Stage.下潜) && routeTime>.65f && tip.y<sea+4;
            Burst(impact,ref impactAge,ref exitPoint,touching || State==Stage.下潜 && SinkProgress>.055f,26);
        }
        void Update()
        {
            if(State==Stage.入场){TickArrival();return;}
            if(!Player || Player.health<=0 || Player.Reconstructing || Time.deltaTime<=0)return;
            if(State==Stage.击破){TickReturns(Time.deltaTime);return;}
            if(DevDebugController.FrozenAI)return;
            if(Player.transform.position.y < -2) { Player.Hit(99999,-1,Shot.近战,Vector3.up); return; }
            float dt=Time.deltaTime;
            left-=dt;
            TickFoam(dt);
            TickReturns(dt);
            TickRetiringPods(dt);
            if(podStage.HasValue)TickPods(dt);
            switch(State)
            {
                case Stage.护卫:
                    guards.RemoveAll(g=>!g || g.health<=0 || !g.isActiveAndEnabled);
                    if(guards.Count==0)Enter(Stage.潜航,C.入场等待);
                    break;
                case Stage.潜航: if(left<=0){wave=0;MarkDeck();}break;
                case Stage.水圈:
                    UpdateWaterWarnings(Progress);
                    if(left<=0)Spray();
                    else torrents.Frame(-left);
                    break;
                case Stage.喷发:
                    TickSpray();
                    if(left<=0)
                    {
                        HideWaterWarnings();
                        HideJets();
                        torrents.Hide();marks.Clear();
                        Enter(Stage.间隔,C.水柱间隔);
                    }
                    break;
                case Stage.间隔:
                    if(left>0)break;
                    if(wave<C.水柱波数)MarkDeck();
                    else if(!podsWithWater)Surface();
                    else ContinueAfterWater();
                    break;
                case Stage.浮出:
                case Stage.拦截:
                    ContinueAfterWater();
                    break;
                case Stage.上浮:
                case Stage.预警:
                    Rise();
                    break;
                case Stage.激光:
                    if(Sweeping)MoveSweep(Progress);
                    TickLaser(Mathf.Min(dt,left+dt));
                    if(State==Stage.激光 && left<=0)Dive();
                    break;
                case Stage.僵直:
                    if(Sweeping)MoveSweep(Mathf.Lerp(exposedFrom,1,Progress));
                    if(left<=0){Shield=C.破盾所需累计反射秒数*C.僵直结束重建比例;Dive();}
                    break;
                case Stage.下潜:
                    Descend();
                    if(left<=0)
                    {
                        whale.gameObject.SetActive(false);
                        if(changingPhase)BeginPhase(PhaseIndex+1);
                        else
                        {
                            if(!Alive)ClearSplashes();
                            Enter(Alive?Stage.潜航:Stage.击破,C.轮间休息);
                        }
                    }
                    break;
            }
        }
    }
}
