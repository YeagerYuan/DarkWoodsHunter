using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    // 位于运输船甲板中心，船长为 Z 轴。所有时间只在玩家存活时推进。
    public sealed partial class Leviathan : MonoBehaviour
    {
        public LeviathanSettings 配置;
        public Material 白模材质;
        public enum Stage { 潜航, 水圈, 喷发, 间隔, 浮出, 拦截, 上浮, 预警, 激光, 僵直, 下潜, 击破, 护卫 }
        public Stage State { get; private set; }
        public float Life { get; private set; }
        public float Shield { get; private set; }
        public bool Alive => Life>0 || changingPhase;
        public string Cue => State switch {
            Stage.水圈 or Stage.喷发 or Stage.间隔 => "避开甲板水柱",
            Stage.浮出 or Stage.拦截 => "蓝枪击碎蓝色浮标",
            Stage.预警 or Stage.激光 => Sweeping ? "跟随圆阵举蓝盾，瞄准独眼" : "进入蓝线举蓝盾，瞄准独眼",
            Stage.僵直 => "红枪攻击独眼",
            Stage.击破 => "已击破",
            _ => "潜航"
        };

        static readonly Color Blue=new(.025f,.38f,1);
        static readonly Color Steel=new(.23f,.32f,.38f);
        static readonly Color Ceramic=new(.68f,.76f,.79f);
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
        readonly List<EnemyBolt> missiles=new();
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
            if(!PortDeck)Player.eye.backgroundColor=RenderSettings.fogColor;
            if(!PortDeck)BuildApproach();
            BuildWhale();
            beamArt=new WhaleBeam(transform);
            BeginPhase(startPhase);
        }
        void BuildWhale()
        {
            whale=new GameObject("独眼鲸").transform;
            whale.SetParent(transform,false);
            float scale=Mathf.Max(1,配置.鲸体倍率);
            RenderSettings.fogEndDistance=Mathf.Max(RenderSettings.fogEndDistance,scale*72);
            Player.eye.farClipPlane=Mathf.Max(Player.eye.farClipPlane,scale*70);
            body=MarineRig.Create(whale,"LV01");
            torrents=DeckTorrent.Create(transform);
            breach=MarineSpray.Create(transform,false);
            impact=MarineSpray.Create(transform,false);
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
            if(!body)return;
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
            for(int i=0;i<C.水柱数量;i++)
            {
                Vector3 p=i==0 && C.首圈锁定玩家 ? transform.InverseTransformPoint(Player.transform.position) :
                    new Vector3(Random.Range(-13f,13f),0,Random.Range(-22f,24f));
                p.y=DeckTop(p.x,p.z);
                // Retain DeckTop as the physical jet origin while painting only the deck plane.
                var anchor=new GameObject("喷发位置").transform;
                anchor.SetParent(transform,false);
                anchor.localPosition=p;
                DeckPaint.Stamp(anchor,DeckPaint.Pattern.Blast,Vector3.up*(.035f-p.y),C.水柱半径,C.水柱半径,Blue);
                marks.Add(anchor.gameObject);
            }
            // A close pair still needs both exact boundaries, but only one layer of paint inside.
            for(int i=0;i<marks.Count;i++)
            for(int j=0;j<i;j++)
            {
                if((marks[i].transform.position-marks[j].transform.position).sqrMagnitude>4*C.水柱半径*C.水柱半径)continue;
                DeckPaint.Set(marks[i].GetComponentInChildren<Renderer>(),DeckPaint.Pattern.Blast,Blue,0,1);
                DeckPaint.Set(marks[j].GetComponentInChildren<Renderer>(),DeckPaint.Pattern.Blast,Blue,0,1);
            }
            torrents.Prepare(marks,PortDeck,C);
            Enter(Stage.水圈,C.水柱预警);
        }
        float DeckTop(float x,float z)
        {
            float y=0;
            foreach(var hit in Physics.RaycastAll(transform.TransformPoint(x,7,z),Vector3.down,8,-1,QueryTriggerInteraction.Ignore))
                if(!hit.collider.GetComponentInParent<Hunter>() && (PortDeck || !hit.collider.GetComponentInParent<Monster>()))
                    y=Mathf.Max(y,hit.point.y-transform.position.y);
            return y+.07f;
        }
        void Spray()
        {
            torrents.Frame(0);
            foreach(var ring in marks)
                jets.Add(MarineSpray.Create(transform,true));
            Enter(Stage.喷发,C.水柱持续);
        }
        void TickSpray()
        {
            torrents.Frame(Progress*C.水柱持续);
            float height=C.水柱高度*Mathf.Clamp01((1-Progress)*6)*Mathf.Clamp01(Progress*9+.05f);
            for(int i=0;i<jets.Count;i++)
            {
                var p=marks[i].transform.position;
                jets[i].Frame(p,Progress,3.73f*C.水柱半径,1.51f*C.水柱高度,true);
                var d=Player.transform.position-p;
                if(!sprayed && d.y<height && d.x*d.x+d.z*d.z<=C.水柱半径*C.水柱半径)
                {
                    Player.Hit(C.水柱伤害,1,Shot.近战,Vector3.up);
                    sprayed=true;
                }
            }
        }
        void Surface()
        {
            int blue=Mathf.Min(C.蓝光数量,C.浮标总数);
            for(int i=0;i<C.浮标总数;i++)
            {
                bool live=Random.Range(0,C.浮标总数-i)<blue;
                if(live)blue--;
                int edge=PortDeck || i%2==0?1:-1;
                var surface=BuoySite(edge);
                var o=Shape(live?"蓝光浮标":"白色浮标",PrimitiveType.Sphere,transform,
                    new Vector3(surface.x,-6,surface.z),Vector3.one*(C.浮标半径*2),live?Blue:Color.white,true);
                if(live)CombatVfx.Emission(o.GetComponent<Renderer>(),Blue,4);
                var target=o.GetComponent<Collider>();
                if (!PortDeck)
                {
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
                }
                buoys.Add(target,live?C.蓝标生命:0);
                heights[target]=surface.y;
            }
            Enter(Stage.浮出,C.浮出时间);
        }
        void Launch()
        {
            missiles.RemoveAll(b=>!b);
            hatchlings.RemoveAll(m=>!m || m.health<=0);
            foreach(var b in buoys)
            {
                var p=b.Key.transform.position;
                if(b.Value>0)
                {
                    if(PortDeck)missiles.Add(EnemyBolt.Fire(null,Shot.空中追踪,-1,p,Player.transform.position+Vector3.up,C.追踪弹速度,C.追踪弹伤害,C.追踪弹转速));
                    else Hatch(p);
                }
                b.Key.gameObject.SetActive(false);
                Destroy(b.Key.gameObject);
            }
            buoys.Clear();heights.Clear();incubators.Clear();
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
            if(Sweeping){WarnSweep();return;}
            stripe=new GameObject("横贯甲板的预警带");
            stripe.transform.SetParent(transform,false);
            for(int i=-15;i<=15;i++)
            {
                const float y=.033f;
                DeckPaint.Stamp(stripe.transform,DeckPaint.Pattern.Lane,new(i,y,lane),.5f,C.激光宽度*.5f,Blue);
            }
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
            bool reflect=inside && Player.guard && Player.slot==1;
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
                if(Physics.Raycast(ray,out var block,distance,-1,QueryTriggerInteraction.Ignore))
                {
                    distance=block.distance;hit=false;
                }
                beamArt.Show(Head,contact,ray.GetPoint(distance),true,hit,ShellRadius,C.激光宽度);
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
                nextHit=Time.time+C.激光伤害间隔;
            }
        }
        internal bool Strike(Collider target,int gun,float damage)
        {
            if(!Alive || changingPhase)return false;
            if(target.gameObject==eye && State==Stage.僵直 && gun==0)
            {
                Life=Mathf.Max(0,Life-damage*C.核心伤害倍率);
                if(!Alive)
                {
                    // 激光停止时已解除孵化怪的战斗能力。保留回海动画直到入水。
                    if(HasNext)
                    {
                        changingPhase=true;
                        ClearMissiles();
                        Dive();
                        return true;
                    }
                    Player.kills++;
                    BossSpeech.Defeated(BossSpeaker.利维坦);
                    foreach(var bolt in missiles)if(bolt)Destroy(bolt.gameObject);
                    CombatVfx.Burst(Head,Color.red,80);
                    Dive();
                }
                return true;
            }
            if(gun!=1 || !buoys.TryGetValue(target,out float hp) || hp<=0)return false;
            if(hp>damage)buoys[target]=hp-damage;
            else
            {
                buoys.Remove(target);heights.Remove(target);
                target.enabled=false;
                incubators.Remove(target);
                if (PortDeck) CombatVfx.Burst(target.transform.position,Blue,14);
                else DeathBlast.Play(target.transform.position, true, C.浮标半径);
                Destroy(target.gameObject);
            }
            return true;
        }
        void OnDisable(){ClearGuards();ClearHatchlings();ClearMissiles();if(Player)Player.ReflectingBeam=false;}
        void OnDestroy()
        {
            beamArt?.Dispose();
            if(portInstance)Destroy(portInstance);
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
            float sea=PortDeck?-1.54f:-2.88f;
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
                        point=transform.TransformPoint(contact.x,sea,contact.z);
                    }
                }
                if(age<0)return;
                age+=dt;
                spray.Frame(point,age/3.1f,width*scale,width*scale*1.13f,false);
                if(age>3.1f && !trigger)age=-1;
            }
            Burst(breach,ref sprayAge,ref entryPoint,(State is Stage.上浮 or Stage.预警) && RiseProgress>(Crossing?.67f:.52f),22);
            bool touching=crossing && (State is Stage.激光 or Stage.僵直 or Stage.下潜) && routeTime>.65f && tip.y<sea+4;
            Burst(impact,ref impactAge,ref exitPoint,touching || State==Stage.下潜 && SinkProgress>.055f,26);
        }
        void Update()
        {
            if(!Player || Player.health<=0 || Player.Reconstructing || Time.deltaTime<=0)return;
            if(State==Stage.击破){TickReturns(Time.deltaTime);return;}
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(DevDebugController.FrozenAI)return;
#endif
            if(Player.transform.position.y < -2) { Player.Hit(99999,-1,Shot.近战,Vector3.up); return; }
            float dt=Time.deltaTime;
            left-=dt;
            TickFoam(dt);
            TickReturns(dt);
            switch(State)
            {
                case Stage.护卫:
                    guards.RemoveAll(g=>!g || g.health<=0 || !g.isActiveAndEnabled);
                    if(guards.Count==0)Enter(Stage.潜航,C.入场等待);
                    break;
                case Stage.潜航: if(left<=0){wave=0;MarkDeck();}break;
                case Stage.水圈:
                    if(left<=0)Spray();
                    else torrents.Frame(-left);
                    break;
                case Stage.喷发:
                    TickSpray();
                    if(left<=0)
                    {
                        foreach(var o in marks)Destroy(o);
                        foreach(var o in jets)Destroy(o.gameObject);
                        torrents.Hide();marks.Clear();jets.Clear();
                        Enter(Stage.间隔,C.水柱间隔);
                    }
                    break;
                case Stage.间隔: if(left<=0){if(wave<C.水柱波数)MarkDeck();else Surface();}break;
                case Stage.浮出:
                    foreach(var b in buoys.Keys)
                    {
                        var p=b.transform.localPosition;
                        p.y=Mathf.SmoothStep(-6,heights[b],Progress);
                        b.transform.localPosition=p;
                    }
                    if(left<=0)Enter(Stage.拦截,C.拦截时间);
                    break;
                case Stage.拦截:
                    // 末段解锁，仍可打断。原计时归零才孵化，白仓和港区均不参与。
                    if (incubators.Count > 0 && left < 1 && Phase.CanSummon(C.孵化怪物))
                    {
                        float t = 1 - Mathf.Clamp01(left / Mathf.Clamp(duration, .001f, 1));
                        foreach (var pod in incubators.Values) pod.Frame(1 + 29 * t);
                    }
                    if(left<=0)Launch();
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
                        else Enter(Alive?Stage.潜航:Stage.击破,C.轮间休息);
                    }
                    break;
            }
        }
    }
}
