using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace DarkWoods
{
    public partial class Monster : MonoBehaviour
    {
        public MonsterData data; public float health; public bool dummy; public int polarity;
        public string cue; public bool Vulnerable {get;private set;}
        public int PhaseIndex {get;private set;}
        public bool Major=>data&&data.种类!=Family.工蜂&&data.种类!=Family.射击敌人&&data.种类!=Family.共享单车;
        public bool SpawnStunned => AIClock < spawnStunEnd;
        float spawnStunEnd, nextMeleeTime;
        Transform wheelFront, wheelRear;
        readonly List<GameObject> eyes=new List<GameObject>();readonly List<float> cooldown=new List<float>{0,0,0};
        public float firstDamage=-1;public float MaxLife{get;private set;}=1;public bool Changing=>changing;public string Signal{get;private set;}="";
        LamentVisuals visuals;MonsterData liveData;Renderer beacon;Transform[] shutters;Vector3[] closed;Quaternion[] closedRot;float[] lifts;bool[] opening;bool changing,threshold;int real=-1;
        internal EncounterMonster spawnSettings;
        float DamageScale => spawnSettings == null ? 1 : Mathf.Max(0, spawnSettings.伤害倍率);
        float BoltSpeedScale => spawnSettings == null ? 1 : Mathf.Max(.01f, spawnSettings.弹速倍率);
        Arena arena; Hunter player=>Hunter.Current;
        public float LockedHeight {get;private set;} public bool Pulsing {get;private set;}
        public int warningColor; public int startingColor=-1; public bool whitebox; public bool flyingWorker; public Shot? forcedShot;
        void Start()
        {
            arena=FindFirstObjectByType<Arena>();if(!data)return;liveData=Instantiate(data);data=liveData;
            if (spawnSettings != null)
            {
                data.生命 *= Mathf.Max(.01f, spawnSettings.生命倍率);
                data.移速 *= Mathf.Max(0, spawnSettings.移速倍率);
            }
            if(health<=0)health=data.生命;MaxLife=health;
            polarity=startingColor>=0?startingColor:(data.固定极性>=0?data.固定极性:Random.Range(0,2));
            float stun = spawnSettings != null && spawnSettings.出生僵直覆写 >= 0 ? spawnSettings.出生僵直覆写 : Mathf.Max(0f, data.出生僵直时间);
            spawnStunEnd = AIClock + stun;
            var shape=GetComponentsInChildren<Renderer>(true);
            beacon=shape.FirstOrDefault(r=>r.name=="AttackBeacon"||r.name=="WarningStripe");
            shutters=shape.Where(r=>r.name.StartsWith("HydraulicShutter")).Select(r=>r.transform).ToArray();closed=shutters.Select(t=>t.localPosition).ToArray();closedRot=shutters.Select(t=>t.localRotation).ToArray();lifts=new float[closed.Length];opening=new bool[closed.Length];
            visuals=gameObject.AddComponent<LamentVisuals>();visuals.Bind(this,shape,beacon);
            if(!Major){
                if(data.种类==Family.射击敌人 && !GetComponent<CharacterPoseRig>())gameObject.AddComponent<CharacterPoseRig>();
                foreach(var r in shape.Where(r=>r.name=="ImmuneField"))r.gameObject.SetActive(false);
                if(data.种类==Family.共享单车){
                    wheelFront = transform.Find("WheelFront");
                    wheelRear = transform.Find("WheelRear");
                    var headlight = transform.Find("头部弱点");
                    if(headlight) eyes.Add(headlight.gameObject);
                    else eyes.Add(Effects.Shape("头部弱点",PrimitiveType.Sphere,transform,data.核心挂点.Length>0?data.核心挂点[0]:new Vector3(0,1.02f,.52f),Vector3.one*.28f,Effects.Polar(polarity),true));
                    if(!GetComponent<Collider>()){var box=gameObject.AddComponent<BoxCollider>();box.center=new Vector3(0,.62f,0);box.size=new Vector3(.62f,1.18f,1.62f);}
                    SetColor();RunAI(BikeAI());return;
                }
                var eye=Effects.Shape("头部弱点",PrimitiveType.Sphere,transform,data.核心挂点.Length>0?data.核心挂点[0]:new Vector3(0,.45f,.40f),Vector3.one*.36f,Effects.Polar(polarity),true);eyes.Add(eye);
                var body=gameObject.AddComponent<CapsuleCollider>();body.radius=.42f;body.height=1.05f;body.center=Vector3.up*.22f;
                SetColor();RunAI(Drone());return;
            }
            foreach(var p in data.核心挂点){
                float factor=data.种类==Family.叹息之石?.3f:1;
                Vector3 center=p*factor;
                var eye=Effects.Shape("核心 "+(eyes.Count+1),PrimitiveType.Sphere,transform,center,Vector3.one*(data.种类==Family.叹息之石?.22f:data.种类==Family.蜂王?.42f:.56f),Color.gray,true);
                CombatVfx.Lamp(eye.transform,Color.white,data.种类==Family.叹息之石?1:3,0);eye.SetActive(false);eyes.Add(eye);
            }
            foreach(var r in shape.Where(r=>r.name.StartsWith("WaveArc")||r.name=="DeflectionField"||r.name=="RoyalField"))r.gameObject.SetActive(false);
            if (spawnSettings != null && !spawnSettings.允许攻击) RunAI(PassiveCore());
            else if(data.种类==Family.蜂王)RunAI(Queen());else RunAI(Pillar());
        }
        float AIClock =>
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            DevDebugController.AITime;
#else
            Time.time;
#endif
        void RunAI(IEnumerator routine){
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            StartCoroutine(DevRun(routine));
#else
            StartCoroutine(routine);
#endif
        }
        object WaitAI(float seconds){
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            return DevWait(seconds);
#else
            return new WaitForSeconds(seconds);
#endif
        }
        void SetColor(){foreach(var r in GetComponentsInChildren<Renderer>())if(r.name=="ChargeCore"||r.name=="PolarArmor"||r.name=="头部弱点"||r.name=="BikeFrame")Effects.Tint(r,Effects.Polar(changing?2:polarity));}
        void Glow(bool on,int color){visuals.Warn(on,color,Pulsing);if(!on)Signal="";}
        void OnDestroy(){if(liveData)Destroy(liveData);}
        IEnumerator WaitSpawnStun(){
            if (!SpawnStunned) yield break;
            Signal = "出生僵直";
            while (SpawnStunned && health > 0) yield return null;
            if (Signal == "出生僵直") Signal = "";
        }
        IEnumerator BikeAI(){
            yield return WaitSpawnStun();
            while (health > 0)
            {
                if (!player || player.health <= 0 || dummy || (spawnSettings != null && !spawnSettings.允许攻击)) { yield return null; continue; }
                Vector3 delta = player.transform.position - transform.position;
                float flatDist = new Vector2(delta.x, delta.z).magnitude;
                float heightDiff = Mathf.Abs(delta.y);
                if (flatDist <= Mathf.Max(.5f, data.近战攻击距离) && heightDiff <= 1.65f && AIClock >= nextMeleeTime)
                {
                    nextMeleeTime = AIClock + Mathf.Max(.15f, data.近战攻击冷却);
                    Vector3 pushDir = new Vector3(delta.x, 0f, delta.z);
                    if (pushDir.sqrMagnitude < .0001f) pushDir = transform.forward;
                    pushDir.Normalize();
                    CombatVfx.Burst(player.transform.position + Vector3.up * .85f, Effects.Polar(polarity), 14, .11f);
                    player.Hit(data.伤害 * DamageScale, polarity, Shot.近战, pushDir);
                    player.ApplyKnockback(pushDir, data.近战击退力度, .22f);
                }
                yield return null;
            }
        }
        IEnumerator Drone(){
            yield return WaitSpawnStun();
            yield return WaitAI(.8f);float swap=AIClock+data.换色间隔;
            while(health>0){
                if(!player||player.health<=0||dummy){yield return null;continue;}
                if(data.种类!=Family.射击敌人&&data.换色间隔>0&&AIClock>=swap){yield return Change();swap=AIClock+data.换色间隔;}
                if (spawnSettings != null && !spawnSettings.允许攻击) { yield return null; continue; }
                var options=data.弹种;float total=0;for(int i=0;i<3;i++)if(cooldown[i]<=AIClock)total+=Mathf.Max(0,options[i].权重);
                if(total<=0&&!forcedShot.HasValue){yield return null;continue;}
                float roll=Random.value*total;int choice=0;
                for(int i=0;i<3;i++)if(cooldown[i]<=AIClock&&options[i].权重>0){choice=i;roll-=options[i].权重;if(roll<=0)break;}
                if(forcedShot.HasValue)choice=(int)forcedShot.Value;
                var opt=options[choice];Signal=new[]{"直线弹预警","追踪弹预警","机械鼠预警"}[choice];Glow(true,polarity);yield return WaitAI(opt.预警<0?data.预警:opt.预警);
                Glow(false,polarity);for(int i=0;i<Mathf.Max(1,data.连发);i++){Shoot((Shot)choice,polarity,data.弹速*opt.弹速倍率,data.伤害);if(i+1<data.连发)yield return WaitAI(data.连发间隔);}
                cooldown[choice]=AIClock+opt.冷却;yield return WaitAI(Mathf.Max(.08f,data.开火间隔));
            }
        }
        IEnumerator Change(){
#if UNITY_EDITOR || DEVELOPMENT_BUILD
if(DevDebugController.ColorLock>=0)yield break;
#endif
if(changing)yield break;changing=true;Signal="中间态 · 免疫";var field=transform.Find("ImmuneField");if(field){CombatVfx.Emission(field.GetComponent<Renderer>(),Effects.Polar(2),2,true);field.gameObject.SetActive(true);}SetColor();yield return WaitAI(.18f);polarity=1-polarity;changing=false;Signal="";if(field)field.gameObject.SetActive(false);SetColor();}
        UnityEngine.AI.NavMeshPath path; float replan;
        void Update(){
#if UNITY_EDITOR || DEVELOPMENT_BUILD
if(DevDebugController.FrozenAI)return;
#endif

            if(Major&&opening!=null)for(int i=0;i<shutters.Length;i++){
                float lift=Mathf.MoveTowards(lifts[i],opening[i]?1:0,Time.deltaTime*4);
                if(Mathf.Approximately(lift,lifts[i]))continue;lifts[i]=lift;
                float scale=data.种类==Family.叹息之石?.3f:1;
                var outwards=Vector3.ProjectOnPlane(closed[i],Vector3.up).normalized;
                shutters[i].localPosition=closed[i]+(Vector3.up*.89f+outwards*.12f)*lift*scale;
                shutters[i].localRotation=closedRot[i]*Quaternion.Euler(-72*lift,0,0);
            }
            var field = arena && data && FieldAffectsMovement ? arena.ActiveMassOrb : null;
            if (field && health > 0 && field.Displace(this)) return;
            if(SpawnStunned)return;
            if(!player||health<=0||!data||Major||dummy||!arena || (spawnSettings != null && !spawnSettings.允许移动))return;
            bool bike = data.种类 == Family.共享单车;
            var d=player.transform.position-transform.position;d.y=0;
            if(d.sqrMagnitude>.01f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(d),Time.deltaTime*(bike?260:155));
            Vector3 move = bike ? (d.magnitude > .75f ? d.normalized : Vector3.zero) : (d.magnitude>9?d.normalized:d.magnitude<4?-d.normalized:transform.right*.38f);
            if(!flyingWorker && d.magnitude>(bike?4.5f:8f) && arena.GetComponent<ArenaNavigation>()){
                if(AIClock>=replan){replan=AIClock+.6f;path??=new UnityEngine.AI.NavMeshPath();
                    if(UnityEngine.AI.NavMesh.SamplePosition(transform.position,out var start,2,-1)&&UnityEngine.AI.NavMesh.SamplePosition(player.transform.position,out var end,2,-1))UnityEngine.AI.NavMesh.CalculatePath(start.position,end.position,-1,path);}
                if(path!=null && path.corners.Length>1){Vector3 corner=path.corners.Skip(1).FirstOrDefault(c=>Vector3.Distance(new Vector3(c.x,0,c.z),new Vector3(transform.position.x,0,transform.position.z))>.45f);if(corner!=Vector3.zero){move=corner-transform.position;move.y=0;move.Normalize();}}
            }
            var anim=GetComponentInChildren<Animator>();if(anim&&anim.runtimeAnimatorController)anim.SetFloat("Speed",data.移速);
            Vector3 step = move * data.移速 * Time.deltaTime;
            bool blocked = (field && field.BlocksStep(transform.position, transform.position + step)) ||
                (move.sqrMagnitude > .001f && Physics.SphereCast(transform.position + Vector3.up * (bike ? .55f : .35f), bike ? .36f : .28f, move, out var obs, bike ? .72f : .62f, -1, QueryTriggerInteraction.Ignore) && !obs.transform.IsChildOf(player.transform) && !obs.transform.IsChildOf(transform));
            if(!blocked)
            {
                transform.position += step;
                if(bike && step.sqrMagnitude > .00001f)
                {
                    float spin = step.magnitude * 210f;
                    if(wheelFront) wheelFront.Rotate(spin, 0, 0, Space.Self);
                    if(wheelRear) wheelRear.Rotate(spin, 0, 0, Space.Self);
                }
            }
            if(Physics.Raycast(transform.position+Vector3.up*.5f,Vector3.down,out var g,4,-1,QueryTriggerInteraction.Ignore)&&!g.transform.IsChildOf(transform))transform.position=new Vector3(transform.position.x,g.point.y+(bike?0f:flyingWorker?1.4f:.66f),transform.position.z);
        }
        void Shoot(Shot kind,int color,float speed,float damage,Vector3? mount=null,float turn=120){
            if(!player)return;var target=player.transform.position+Vector3.up*(kind==Shot.机械鼠?.1f:1.1f);
            var p=mount??(transform.position+Vector3.up*(Major?1.5f:.55f));if(kind==Shot.机械鼠&&Physics.Raycast(p+Vector3.up*.25f,Vector3.down,out var ground,25,-1,QueryTriggerInteraction.Ignore))p.y=ground.point.y+.14f;
            var dir=(target-p).normalized;EnemyBolt.Fire(this,kind,color,p+dir*.55f,target,Mathf.Max(.1f,speed)*BoltSpeedScale,damage*DamageScale,turn);
        }
        IEnumerator Pillar(){
            yield return WaitSpawnStun();
            yield return WaitAI(2);
            while(health>0){var phases=data.阶段;var phase=phases.Length==0?new Phase():phases[Mathf.Min(PhaseIndex,phases.Length-1)];
                for(int loop=0;loop<Mathf.Max(1,phase.轮数);loop++){
                    int color=Random.Range(0,2);cue="普通齐射  "+(loop+1)+" / "+phase.轮数;Glow(true,color);
                    yield return WaitAI(phase.预备);Glow(false,color);
                    var shots=new List<(float time,Emitter e,int color,float speed)>();float end=0,lastStart=0;
                    foreach(var s in phase.序列){var e=System.Array.Find(data.发射器,x=>x.名称==s.发射器);if(e==null||e.弹种==Shot.领域)continue;
                        float start=(s.并行?lastStart:end)+s.延迟;int n=s.数量>0?s.数量:e.数量;
                        for(int i=0;i<n;i++)shots.Add((start+i*e.间隔,e,e.极性>=0?e.极性:e.弹种==Shot.机械鼠?color:1-color,e.速度*s.倍速));
                        end=Mathf.Max(end,start+(n-1)*e.间隔);lastStart=start;}
                    float began=AIClock;foreach(var shot in shots.OrderBy(s=>s.time)){
                        while(AIClock<began+shot.time)yield return null;
                        var e=shot.e;float k=data.种类==Family.叹息之石?.3f:1;
                        Shoot(e.弹种,shot.color,shot.speed,e.弹种==Shot.机械鼠?22:18,transform.TransformPoint(e.挂点*k),e.转向);}
                    yield return WaitAI(phase.休息);
                }
                if(data.种类==Family.叹息之塔)for(int n=0;n<Mathf.Clamp(data.共鸣次数[PhaseIndex],1,6);n++)yield return Pulse(true,n,phase);
                if(data.种类==Family.叹息之柱)yield return Pulse(false,0,phase);
                yield return Open(phase.暴露);yield return WaitAI(.8f);
            }
        }
        IEnumerator Pulse(bool tower,int index,Phase phase){
            if(!player)yield break;Pulsing=true;LockedHeight=player.transform.position.y;warningColor=
#if UNITY_EDITOR || DEVELOPMENT_BUILD
debugPulse>=0?debugPulse:
#endif
index==0?Random.Range(0,2):1-warningColor;
            float delay=tower?data.共鸣预警[PhaseIndex]:phase.预警;
            cue=(tower?"断层共鸣 "+(index+1):"领域冲击")+"  "+(warningColor==0?"红":"蓝")+"  ·  "+(tower?"换层或用同色盾":"面向柱身举同色盾");
            Glow(true,warningColor);var ring=Effects.Ring(transform,Effects.Polar(warningColor),.22f);
            ring.transform.position=new Vector3(transform.position.x,tower?LockedHeight+.65f:transform.position.y+.3f,transform.position.z);
            ring.useWorldSpace=false;ring.transform.rotation=Quaternion.identity;ring.transform.localScale=new Vector3(1/transform.lossyScale.x,1/transform.lossyScale.y,1/transform.lossyScale.z);var shock=ring.gameObject.AddComponent<ResonanceWave>();shock.Configure(ring,Effects.Polar(warningColor));float until=AIClock+delay,next=0;
            while(AIClock<until){shock.Radius(1.83f+.08f*Mathf.Sin(AIClock*7));cue=(tower?"断层共鸣 "+(index+1)+" / "+data.共鸣次数[PhaseIndex]:"领域冲击")+"　"+(warningColor==0?"红环":"蓝环")+"　"+(until-AIClock).ToString("0.0")+" 秒　·　"+(tower?"换层或面向塔举同色盾":"面向柱身举同色盾");if(AIClock>=next){player.Sound("S_PillarAlarm",1.2f);next=AIClock+Mathf.Clamp((until-AIClock)*.35f,.18f,.85f);}yield return null;}
            cue=(warningColor==0?"红色":"蓝色")+"冲击环正在扫层";float radius=0;bool resolved=false;
            while(radius<22){radius+=Time.deltaTime*(tower?data.共鸣速度:12);shock.Radius(radius);
                Vector3 delta=player.transform.position-transform.position;delta.y=0;
                if(!resolved&&delta.magnitude<=radius+.25f){resolved=true;if(!tower||Mathf.Abs(player.transform.position.y-LockedHeight)<=data.共鸣半宽)player.Hit((tower?data.共鸣伤害:90)*DamageScale,warningColor,Shot.领域,delta.normalized);}
                yield return null;}
            Destroy(ring.gameObject);Pulsing=false;Glow(false,warningColor);
        }
        IEnumerator Open(float seconds){
            if(eyes.Count==0)yield break;polarity=
#if UNITY_EDITOR || DEVELOPMENT_BUILD
DevDebugController.ColorLock is 0 or 1?DevDebugController.ColorLock:
#endif
Random.Range(0,2);var indices=new List<int>();
            if(data.种类==Family.叹息之塔){foreach(int tier in Enumerable.Range(0,3).OrderBy(_=>Random.value).Take(PhaseIndex+1))for(int k=0;k<4;k++)if(tier*4+k<eyes.Count)indices.Add(tier*4+k);}
            else indices.AddRange(Enumerable.Range(0,eyes.Count));var barrier=transform.Find("BroodBarrier");if(barrier)barrier.gameObject.SetActive(false);real=indices[Random.Range(0,indices.Count)];Vulnerable=true;threshold=false;
            foreach(int i in indices){eyes[i].SetActive(true);var tint=i==real?Effects.Polar(polarity):new Color(.28f,.5f,.12f);CombatVfx.Emission(eyes[i].GetComponent<Renderer>(),tint,i==real?16:1.1f);var light=eyes[i].GetComponentInChildren<Light>();light.color=tint;light.intensity=i==real?7:0;}
            for(int i=0;i<shutters.Length;i++)if(int.TryParse(shutters[i].name.Substring("HydraulicShutter".Length),out int n)&&indices.Contains(n))opening[i]=true;
            cue="核心暴露 · 寻找最亮的"+(polarity==0?"红":"蓝")+"眼";float end=AIClock+seconds;while(AIClock<end&&!threshold)yield return null;
            foreach(var o in eyes)o.SetActive(false);System.Array.Clear(opening,0,opening.Length);Vulnerable=false;if(barrier)barrier.gameObject.SetActive(true);
        }
        IEnumerator PassiveCore()
        {
            while (health > 0 && eyes.Count > 0) { yield return Open(float.PositiveInfinity); yield return null; }
        }
        IEnumerator Queen(){
            yield return WaitSpawnStun();
            yield return WaitAI(1.5f);while(health>0){
                cue="蜂群护卫 · 本体无敌";var guards=new List<Monster>();int n=data.蜂群数量[PhaseIndex];
                for(int i=0;i<n;i++){float a=2*Mathf.PI*i/n;var g=arena.Spawn(arena.library.Get("Grunt_Drone"),transform.position+new Vector3(Mathf.Sin(a)*4,1.3f,Mathf.Cos(a)*4));if(g){g.forcedShot=(Shot)((i+PhaseIndex)%3);g.flyingWorker=true;guards.Add(g);}}
                int last=-1;while(guards.Exists(g=>g&&g.health>0)){int left=guards.Count(g=>g&&g.health>0);if(last!=left){last=left;cue=$"蜂王无敌　／　剩余 {left} 只工蜂，瞄准蜂头光点";}yield return null;}
                yield return Open(data.蜂王暴露);var aim=player.transform.position+Vector3.up;var origin=transform.position+Vector3.up*1.55f;cue="蜂王振翅　／　横移躲开三枚蜂刺";if(eyes.Count>0){eyes[0].SetActive(true);CombatVfx.Emission(eyes[0].GetComponent<Renderer>(),Effects.Polar(polarity),3);}yield return WaitAI(.9f);
                if(eyes.Count>0)eyes[0].SetActive(false);for(int i=-1;i<=1;i++)EnemyBolt.Fire(this,Shot.直线,polarity,origin,origin+Quaternion.Euler(0,i*13,0)*(aim-origin),10*BoltSpeedScale,18*DamageScale);
            }
        }
        public bool Hit(Collider hit,int gun,float damage,float multiplier){
            
#if UNITY_EDITOR || DEVELOPMENT_BUILD
if(DevDebugController.ColorLock==2)return false;
#endif
if(health<=0||!data)return false;int eye=eyes.FindIndex(e=>e&&hit.transform.IsChildOf(e.transform));bool blade=gun==2;
            if(Major){
                if(threshold||Pulsing)return false;
                if(eye>=0){if(!Vulnerable||eye!=real||gun!=polarity)return false;damage*=multiplier*(data.核心伤害/35f);}
                else {if(data.种类==Family.蜂王||data.种类==Family.叹息之塔)return false;damage*=1-Mathf.Clamp01(data.装甲抵抗);}
            }
            else{if(changing)return false;if(!blade&&polarity!=2&&gun!=polarity&&data.种类!=Family.射击敌人){if(data.种类!=Family.共享单车&&data.固定极性<0)RunAI(Change());return false;}if(eye>=0&&!blade)damage*=multiplier;}
            ApplyHealthDamage(damage);
            return eye>=0;
        }
        void ApplyHealthDamage(float damage)
        {
            float next=health-damage;if(Major&&data.种类!=Family.叹息之石&&PhaseIndex<2){float fraction=data.阶段.Length>PhaseIndex+1?data.阶段[PhaseIndex+1].生命比例:(PhaseIndex==0?.67f:.34f);float bound=data.生命*fraction;if(next<=bound){next=bound;PhaseIndex++;threshold=true;}}
            health=Mathf.Max(0,next);if(health<=0){if(data.种类==Family.射击敌人)arena.teamKills++;gameObject.SetActive(false);Destroy(gameObject);}
        }
    }
}
