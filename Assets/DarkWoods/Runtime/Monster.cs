using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace DarkWoods
{
    public partial class Monster : MonoBehaviour
    {
        internal readonly DamageBar hitBar = new();
        public MonsterData data; public float health; public bool dummy; public int polarity;
        public string cue; public bool Vulnerable {get;private set;}
        public int PhaseIndex {get;private set;}
        public bool Major=>data&&data.种类!=Family.工蜂&&data.种类!=Family.射击敌人&&data.种类!=Family.共享单车;
        // 叹息之石沿用首领的弱点判定，但击破表现属于普通怪。
        internal bool Ordinary => data && (!Major || data.种类 == Family.叹息之石);
        public bool SpawnStunned => AIClock < spawnStunEnd;
        public bool SteppingAside => steppingAside;
        float spawnStunEnd, nextMeleeTime, startY, nextEngageCheck, fallSpeed;
        bool engaged;
        bool steppingAside;
        Vector3 stepAsideOrigin, stepAsideDir;
        float stepAsideTargetDist, stepAsideMaxDuration, stepAsideStartTime = -1f, stepAsideBlockedTime;
        internal bool InCombat => !StandingDown && (Signal.EndsWith("预警") ||
            (engaged && player && player.health>0 && (player.transform.position-transform.position).sqrMagnitude<=52f*52f &&
             (spawnSettings==null || spawnSettings.允许移动 || spawnSettings.允许攻击)));
        Transform wheelFront, wheelRear;
        PatrolOptics optics;
        PowerMillRig mill;
        readonly List<GameObject> eyes=new List<GameObject>();readonly List<float> cooldown=new List<float>{0,0,0};
        readonly List<Monster> summonedGuards=new List<Monster>();
        static readonly RaycastHit[] castHits = new RaycastHit[32];
        public float firstDamage=-1;public float MaxLife{get;private set;}=1;public bool Changing=>changing;public string Signal{get;private set;}="";
        LamentVisuals visuals;MonsterData liveData;Renderer beacon;Transform[] shutters;Vector3[] closed;Quaternion[] closedRot;float[] lifts;bool[] opening;bool changing,threshold;int real=-1;
        internal SpawnSettings spawnSettings;
        internal Leviathan hatchOwner;
        bool IsManta => data.种类==Family.工蜂 && data.飞行蝠鲼;
        internal bool MechanicalWreck => !dummy && data && (IsManta || data.种类 == Family.共享单车 || mill);
        float DamageScale => spawnSettings == null ? 1 : Mathf.Max(0, spawnSettings.伤害倍率);
        float BoltSpeedScale => spawnSettings == null ? 1 : Mathf.Max(.01f, spawnSettings.弹速倍率);
        Arena arena; Hunter player=>Hunter.Current;
        public float LockedHeight {get;private set;} public bool Pulsing {get;private set;}
        public int warningColor; public int startingColor=-1; public bool whitebox; public bool flyingWorker; public Shot? forcedShot;
        void Start()
        {
            startY = transform.position.y;
            arena=FindFirstObjectByType<Arena>();if(!data)return;liveData=Instantiate(data);data=liveData;
            if(HasStages) data.生命=Remaining(0);
            if (spawnSettings != null)
            {
                data.生命 *= Mathf.Max(.01f, spawnSettings.生命倍率);
                data.移速 *= Mathf.Max(0, spawnSettings.移速倍率);
            }
            if(HasStages||health<=0)health=data.生命;MaxLife=health;
            if(data.近战追踪 || IsManta)flyingWorker=true;
            polarity=data.近战追踪?Mathf.Clamp(data.固定极性,0,1):startingColor>=0?startingColor:(data.固定极性>=0?data.固定极性:Random.Range(0,2));
            float stun = spawnSettings != null && spawnSettings.出生僵直覆写 >= 0 ? spawnSettings.出生僵直覆写 : Mathf.Max(0f, data.出生僵直时间);
            spawnStunEnd = AIClock + stun;
            if (data.种类==Family.叹息之柱 && (gameObject.scene.name=="Boss_PillarOfLament" || GetComponentInParent<PortFoundry>()) && BindP15())return;
            if (data.种类 == Family.叹息之石 && (mill = GetComponentInChildren<PowerMillRig>()))
            {
                mill.Bind(data.核心挂点, eyes);
                RunAI(spawnSettings != null && !spawnSettings.允许攻击 ? PassiveCore() : Pillar());
                return;
            }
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
                    var weakPoint = transform.Find("头部弱点");
                    if (!weakPoint)
                        weakPoint = CreateBikeWeakPoint(transform, data.核心挂点.Length > 0 ? data.核心挂点[0] : new Vector3(0,1.02f,.52f));
                    else if (weakPoint.TryGetComponent<Renderer>(out var oldLamp))
                        oldLamp.enabled = false;
                    eyes.Add(weakPoint.gameObject);
                    if(!GetComponent<Collider>()){var box=gameObject.AddComponent<BoxCollider>();box.center=new Vector3(0,.62f,0);box.size=new Vector3(.62f,1.18f,1.62f);}
                    SetColor();RunAI(BikeAI());return;
                }
                if(IsManta)
                {
                    var core=transform.Find("头部弱点");
                    if(core)
                    {
                        eyes.Add(core.gameObject);
                        if(data.核心挂点.Length>0)core.localPosition=data.核心挂点[0];
                        var rig=MarineRig.Create(transform,"MR02");
                        if(rig)
                        {
                            foreach(var r in shape)if(r!=beacon)r.enabled=false;
                            rig.Glide(this,core);
                        }
                    }
                    var hull=gameObject.AddComponent<BoxCollider>();
                    hull.center=new(0,0,-.09f);hull.size=new(.92f,.47f,1.27f);
                    SetColor();RunAI(Drone());return;
                }
                var eye=Effects.Shape("头部弱点",PrimitiveType.Sphere,transform,data.核心挂点.Length>0?data.核心挂点[0]:new Vector3(0,.45f,.40f),Vector3.one*.36f,Effects.Polar(polarity),true);eyes.Add(eye);
                if(data.种类==Family.工蜂 && (optics=GetComponentInChildren<PatrolOptics>()))
                {
                    // Keep the combat collider. Only the imported lens is visible.
                    eye.GetComponent<Renderer>().enabled=false;
                    optics.Bind(this);
                }
                var body=gameObject.AddComponent<CapsuleCollider>();body.radius=.42f;body.height=1.05f;body.center=Vector3.up*.22f;
                SetColor();RunAI(data.近战追踪?BikeAI():Drone());return;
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
        float AIClock => (PauseGuardClock ? sleepSince : DevDebugController.AITime) - slept;
        void RunAI(IEnumerator routine){
            StartCoroutine(DevRun(routine));
        }
        object WaitAI(float seconds){
            return DevWait(seconds);
        }
        internal Color PolarLight => changing || polarity==2 ? Color.white : Effects.Polar(polarity);
        void SetColor()
        {
            foreach(var r in GetComponentsInChildren<Renderer>())
            {
                if(IsManta && r.name=="头部弱点")CombatVfx.Emission(r,PolarLight,2.6f);
                else if(r.name=="ChargeCore"||r.name=="PolarArmor"||r.name=="头部弱点"||r.name=="BikeFrame")Effects.Tint(r,PolarLight);
            }
        }
        void Glow(bool on,int color){
            if(P15)P15.Warn(Effects.Polar(color),on);
            else if (mill) mill.Warn(on, Effects.Polar(color));
            else visuals.Warn(on,color,Pulsing);
            if(!on && !changing)Signal="";
        }
        internal void CleanupSummons()
        {
            for (int i = 0; i < summonedGuards.Count; i++)
            {
                var g = summonedGuards[i];
                if (g) { g.health = 0; g.gameObject.SetActive(false); Destroy(g.gameObject); }
            }
            summonedGuards.Clear();
        }
        // 三种固定底座的根节点就在底面。只校正动态生成的位置，保留场景预置机关的装配高度。
        internal void PlaceBaseOnGround()
        {
            if (data.种类 is not (Family.叹息之柱 or Family.叹息之塔 or Family.叹息之石)) return;
            var position = transform.position;
            // 出生点略埋进地板时也能命中。每只怪物按编队偏移后的水平位置独立找地面。
            const float above = 1f, below = 64f;
            if (!TryRaycastGround(position + Vector3.up * above, above + below, out var ground,
                    requireWalkableNormal: true, ignoreMonsters: true)) return;
            position.y = ground.point.y;
            transform.position = position;
        }

        bool TryRaycastGround(Vector3 origin, float maxDist, out RaycastHit nearest, bool requireWalkableNormal = false, bool ignoreMonsters = false)
        {
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, castHits, maxDist, -1, QueryTriggerInteraction.Ignore);
            RaycastHit[] source = castHits;
            if (count == castHits.Length)
            {
                source = Physics.RaycastAll(origin, Vector3.down, maxDist, -1, QueryTriggerInteraction.Ignore);
                count = source.Length;
            }
            nearest = default;
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var c = source[i];
                if (!c.collider || c.transform.IsChildOf(transform)
                    || c.collider.GetComponentInParent<Hunter>()
                    || c.collider.GetComponentInParent<EnemyBolt>())
                    continue;
                if (ignoreMonsters && c.collider.GetComponentInParent<Monster>()) continue;
                if (requireWalkableNormal && c.normal.y <= .45f) continue;
                if (c.distance < best) { best = c.distance; nearest = c; }
            }
            return best < float.PositiveInfinity;
        }
        bool HasMoveObstacle(Vector3 origin, float radius, Vector3 dir, float maxDist, bool bike)
        {
            if (dir.sqrMagnitude < 1e-6f) return false;
            dir.Normalize();
            int count = Physics.SphereCastNonAlloc(origin, radius, dir, castHits, maxDist, -1, QueryTriggerInteraction.Ignore);
            RaycastHit[] source = castHits;
            if (count == castHits.Length)
            {
                source = Physics.SphereCastAll(origin, radius, dir, maxDist, -1, QueryTriggerInteraction.Ignore);
                count = source.Length;
            }
            float maxWalkableHeight = transform.position.y + (bike ? .42f : .35f);
            for (int i = 0; i < count; i++)
            {
                var c = source[i];
                if (!c.collider || c.transform.IsChildOf(transform)
                    || (player && c.transform.IsChildOf(player.transform))
                    || c.collider.GetComponentInParent<EnemyBolt>())
                    continue;
                if (c.distance > 0f && c.normal.y > .45f && c.point.y <= maxWalkableHeight)
                    continue;
                return true;
            }
            return false;
        }
        void OnDestroy(){if(summonedGuards.Count>0)CleanupSummons();if(liveData)Destroy(liveData);}
        IEnumerator WaitSpawnStun(){
            if (!SpawnStunned) yield break;
            Signal = "出生僵直";
            while (SpawnStunned && health > 0) yield return null;
            if (Signal == "出生僵直") Signal = "";
        }
        // 道路训练的 B03/B04 和旧单车预制体共用车头判定，不在车筐前绘制弱点球。
        public static Transform CreateBikeWeakPoint(Transform bike, Vector3 position)
        {
            var point = new GameObject("头部弱点", typeof(SphereCollider)).transform;
            point.SetParent(bike, false);
            point.localPosition = position;
            point.localScale = Vector3.one * .28f;
            return point;
        }
        IEnumerator BikeAI(){
            yield return WaitSpawnStun();
            while (health > 0)
            {
                if (StandingDown || !player || player.health <= 0 || dummy || (spawnSettings != null && !spawnSettings.允许攻击)) { yield return null; continue; }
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
        bool CanSeePlayer(float maxRange)
        {
            if (StandingDown || !player || player.health <= 0) return false;
            if (Mathf.Abs(player.transform.position.y - transform.position.y) > 16f) return false;
            Vector3 from = transform.position + Vector3.up * .75f;
            Vector3 to = player.transform.position + Vector3.up * 1.1f;
            Vector3 diff = to - from;
            if (diff.sqrMagnitude > maxRange * maxRange) return false;
            if (Physics.Linecast(from, to, out var hit, player.ShotMask, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(player.transform) && !hit.transform.IsChildOf(transform))
                return false;
            return true;
        }
        IEnumerator Drone(){
            yield return WaitSpawnStun();
            yield return WaitAI(.8f);float swap=AIClock+data.换色间隔;
            while(health>0){
                if(StandingDown||!player||player.health<=0||dummy){yield return null;continue;}
                if(data.种类!=Family.射击敌人&&data.固定极性<0&&data.换色间隔>0&&AIClock>=swap){yield return Change();swap=AIClock+data.换色间隔;}
                if (spawnSettings != null && !spawnSettings.允许攻击) { yield return null; continue; }
                if (changing) { yield return null; continue; }
                if (!CanSeePlayer(42f)) { yield return WaitAI(.25f); continue; }
                var options=data.弹种;
                int count=Mathf.Min(options.Length,IsManta?2:3);
                bool forced=forcedShot.HasValue && (uint)forcedShot.Value<(uint)count;
                float total=0;for(int i=0;i<count;i++)if(cooldown[i]<=AIClock)total+=Mathf.Max(0,options[i].权重);
                if(total<=0&&!forced){yield return null;continue;}
                float roll=Random.value*total;int choice=0;
                for(int i=0;i<count;i++)if(cooldown[i]<=AIClock&&options[i].权重>0){choice=i;roll-=options[i].权重;if(roll<=0)break;}
                if(forced)choice=(int)forcedShot.Value;
                var opt=options[choice];
                int shotPolarity=polarity;
                Signal=new[]{"直线弹预警","追踪弹预警","机械鼠预警"}[choice];
                Glow(true,shotPolarity);
                yield return WaitAI(opt.预警<0?data.预警:opt.预警);
                Glow(false,shotPolarity);
                if (health <= 0 || !player || player.health <= 0 || changing || polarity != shotPolarity) { yield return null; continue; }
                if (!CanSeePlayer(46f)) { yield return WaitAI(.2f); continue; }
                for(int i=0;i<Mathf.Max(1,data.连发);i++){
                    if (health <= 0 || !player || player.health <= 0 || changing || polarity != shotPolarity) break;
                    Shoot((Shot)choice,shotPolarity,data.弹速*opt.弹速倍率,data.伤害);
                    if(i+1<data.连发)yield return WaitAI(data.连发间隔);
                }
                cooldown[choice]=AIClock+opt.冷却;yield return WaitAI(Mathf.Max(.08f,data.开火间隔));
            }
        }
        IEnumerator Change(){
            if(DevDebugController.ColorLock>=0)yield break;
            if(changing) yield break;
            changing=true;
            Signal="中间态 · 免疫";
            SetColor();
            yield return WaitAI(.18f);
            polarity=1-polarity;
            changing=false;
            Signal="";
            SetColor();
        }
        UnityEngine.AI.NavMeshPath path;
        Vector3[] route;
        int nextCorner;
        float replan;

        // 每次规划只取一次拐点，经过的点不再倒回去追。采样点只作方向参考。
        Vector3 FollowRoute(Vector3 fallback)
        {
            if (flyingWorker || !arena.GetComponent<ArenaNavigation>()) return fallback;
            if (AIClock >= replan)
            {
                replan = AIClock + .6f;
                path ??= new UnityEngine.AI.NavMeshPath();
                route = null;
                nextCorner = 1;
                if (UnityEngine.AI.NavMesh.SamplePosition(transform.position, out var start, 2, -1)
                    && UnityEngine.AI.NavMesh.SamplePosition(player.transform.position, out var end, 2, -1)
                    && UnityEngine.AI.NavMesh.CalculatePath(start.position, end.position, -1, path)
                    && path.status != UnityEngine.AI.NavMeshPathStatus.PathInvalid)
                    route = path.corners;
            }
            while (route != null && nextCorner < route.Length)
            {
                Vector3 offset = route[nextCorner] - transform.position;
                offset.y = 0;
                if (offset.sqrMagnitude > .45f * .45f) return offset.normalized;
                nextCorner++;
            }
            return fallback;
        }
        // 从浮标平滑飞至甲板上方。移动不依赖海面的地面射线，射击仍走巡逻机视线和预警。
        void FlyManta(MassOrb field)
        {
            Vector3 pos=transform.position;
            var delta=Vector3.ProjectOnPlane(player.transform.position-pos,Vector3.up);
            float distance=delta.magnitude;
            if(!hatchOwner && distance>52){engaged=false;return;}
            engaged=true;
            float phase=GetInstanceID()*.017f;
            var toward=distance>.01f ? delta/distance : transform.forward;
            transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(toward),175*Time.deltaTime);
            var tangent=Vector3.Cross(Vector3.up,toward);
            float radius=Mathf.Max(2,data.环绕距离)+1.2f*Mathf.Sin(phase);
            var motion=toward*Mathf.Clamp((distance-radius)*.56f,-1,1)+tangent*(distance>radius+4?.13f:.49f);
            foreach(var other in arena.Monsters)
            {
                if(!other || other==this || !other.data || !other.IsManta)continue;
                var apart=pos-other.transform.position;
                if(apart.sqrMagnitude<10f)motion+=Vector3.ProjectOnPlane(apart,Vector3.up).normalized*(1-apart.magnitude/3.2f);
            }
            float dt=Time.deltaTime;
            float deck=hatchOwner ? hatchOwner.transform.position.y : player.transform.position.y;
            float altitude=deck+Mathf.Max(1,data.飞行高度+data.浮动幅度*Mathf.Sin(phase+AIClock*1.7f));
            float rise=Mathf.Max(.1f,data.升降速度)*dt;
            var step=Vector3.ClampMagnitude(motion,1)*data.移速*dt;
            if(HasMoveObstacle(pos,.36f,step,step.magnitude+.55f,false))
            {
                altitude=Mathf.Max(altitude,pos.y+1);
                step=Vector3.zero;
            }
            step.y=Mathf.MoveTowards(pos.y,altitude,rise)-pos.y;
            step = LimitEncounterStep(step);
            if(!field || !field.BlocksStep(pos,pos+step))transform.position=pos+step;
        }
        void Update(){
            if(Time.timeScale<=0)return;
            if(DevDebugController.FrozenAI)return;

            if(P15){TurnFurnace();return;}
            if (portRoom != null && health > 0) UpdatePortGuard();
            if (mill) mill.Tick(Time.deltaTime);
            if(Major&&opening!=null)for(int i=0;i<shutters.Length;i++){
                float lift=Mathf.MoveTowards(lifts[i],opening[i]?1:0,Time.deltaTime*4);
                if(Mathf.Approximately(lift,lifts[i]))continue;lifts[i]=lift;
                float scale=data.种类==Family.叹息之石?.3f:1;
                var outwards=Vector3.ProjectOnPlane(closed[i],Vector3.up).normalized;
                shutters[i].localPosition=closed[i]+(Vector3.up*.89f+outwards*.12f)*lift*scale;
                shutters[i].localRotation=closedRot[i]*Quaternion.Euler(-72*lift,0,0);
            }
            var field = arena && data && FieldAffectsMovement ? arena.ActiveMassOrb : null;
            bool displaced = field && health > 0 && field.Displace(this);
            // 悬浮机在力场里由力场控制高度，脱离后再平滑恢复离地距离。
            if (!displaced || !flyingWorker) TickGroundGravity();
            if (!Major && health > 0 && transform.position.y < startY - 28f)
            {
                ApplyHealthDamage(health + 1f);
                return;
            }
            if (displaced) { ResetPatrolMove(); return; }
            if (steppingAside)
            {
                TickSpawnStepAside();
                // 同点出兵时，前一只让开后的落脚处才是它的独立驻点。
                if (!steppingAside && portRoom != null) SetGuardPost();
                return;
            }
            if (SpawnStunned) return;
            if (health <= 0 || !data || Major || dummy || !arena) return;
            if (!player || player.health <= 0) { engaged = false; ResetPatrolMove(); return; }
            if (spawnSettings != null && !spawnSettings.允许移动) return;
            if (StandingDown) { ReturnToPost(field); return; }
            if(IsManta){FlyManta(field);return;}
            bool bike = data.种类 == Family.共享单车;
            var d=player.transform.position-transform.position;
            float dy = Mathf.Abs(d.y);
            d.y=0;
            if (d.sqrMagnitude > 52f * 52f || dy > 16f) { engaged = false; ResetPatrolMove(); return; }
            if (!engaged)
            {
                if (Time.time >= nextEngageCheck)
                {
                    nextEngageCheck = Time.time + .25f;
                    if (CanSeePlayer(42f)) engaged = true;
                }
                if (!engaged) return;
            }
            if(IsPatrolBot)
            {
                MovePatrol(d, field);
                return;
            }
            if(d.sqrMagnitude>.01f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(d),Time.deltaTime*(bike||data.近战追踪?260:155));
            Vector3 move = bike || data.近战追踪 ? (d.magnitude > .75f ? d.normalized : Vector3.zero) : (d.magnitude>9?d.normalized:d.magnitude<4?-d.normalized:transform.right*.38f);
            if(d.magnitude>(bike?4.5f:8f)) move = FollowRoute(move);
            var anim=GetComponentInChildren<Animator>();if(anim&&anim.runtimeAnimatorController)anim.SetFloat("Speed",data.移速);
            Vector3 step = LimitEncounterStep(move * data.移速 * Time.deltaTime);
            bool ledgeBlocked = false;
            if (!flyingWorker && step.sqrMagnitude > .00001f)
            {
                float probeDist = Mathf.Max(step.magnitude, bike ? .65f : .42f);
                Vector3 probePos = transform.position + step.normalized * probeDist;
                ledgeBlocked = !TryRaycastGround(probePos + Vector3.up * .9f, bike ? 2.15f : 2.75f, out _, true);
            }
            bool blocked = ledgeBlocked || (field && field.BlocksStep(transform.position, transform.position + step)) ||
                (step.sqrMagnitude > 1e-8f && HasMoveObstacle(transform.position + Vector3.up * (bike ? .68f : .35f), bike ? .34f : .28f, step, Mathf.Max(step.magnitude, bike ? .72f : .62f), bike));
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
            if(fallSpeed <= 0f && TryRaycastGround(transform.position+Vector3.up*.5f,4f,out var g,true))
            {
                float targetY = g.point.y+(bike?0f:flyingWorker?1.4f:.66f);
                if (flyingWorker || transform.position.y <= targetY + 1.25f)
                    transform.position=new Vector3(transform.position.x,targetY,transform.position.z);
            }
        }
        internal void BeginSpawnStepAside(Vector3 origin, Vector3 direction, float distance, float maxDuration)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-4f) direction = transform.right;
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-4f) direction = Vector3.right;
            stepAsideOrigin = origin;
            stepAsideDir = direction.normalized;
            stepAsideTargetDist = Mathf.Max(.5f, distance);
            stepAsideMaxDuration = Mathf.Max(.4f, maxDuration);
            stepAsideStartTime = -1f;
            stepAsideBlockedTime = 0f;
            steppingAside = true;
        }

        void TickSpawnStepAside()
        {
            if (health <= 0 || !data || Major || dummy || (spawnSettings != null && !spawnSettings.允许移动))
            {
                steppingAside = false;
                return;
            }
            if (stepAsideStartTime < 0f) stepAsideStartTime = AIClock;
            Vector3 flatOffset = transform.position - stepAsideOrigin;
            flatOffset.y = 0f;
            if (flatOffset.magnitude >= stepAsideTargetDist || AIClock - stepAsideStartTime >= stepAsideMaxDuration)
            {
                steppingAside = false;
                return;
            }

            bool bike = data.种类 == Family.共享单车;
            float moveSpeed = Mathf.Max(data.移速, 2.5f);
            float dt = Time.deltaTime;
            var field = arena && FieldAffectsMovement ? arena.ActiveMassOrb : null;

            bool CanAdvance(Vector3 dir, out Vector3 candidateStep)
            {
                candidateStep = LimitEncounterStep(dir * (IsPatrolBot ? Mathf.Min(.3f,moveSpeed * dt) : moveSpeed * dt));
                if (candidateStep.sqrMagnitude <= 1e-6f) return false;
                dir = candidateStep.normalized;
                if (!flyingWorker)
                {
                    float probeDist = Mathf.Max(candidateStep.magnitude, bike ? .65f : .42f);
                    Vector3 probePos = transform.position + dir * probeDist;
                    if (!TryRaycastGround(probePos + Vector3.up * .9f, bike ? 2.15f : 2.75f, out _, true, true))
                        return false;
                }
                if (field && field.BlocksStep(transform.position, transform.position + candidateStep))
                    return false;
                return !HasMoveObstacle(
                    transform.position + Vector3.up * (bike ? .68f : .35f),
                    bike ? .34f : .28f,
                    dir,
                    Mathf.Max(candidateStep.magnitude, bike ? .72f : .62f),
                    bike);
            }

            Vector3 step;
            if (!CanAdvance(stepAsideDir, out step))
            {
                bool foundAlt = false;
                float[] angles = { 45f, -45f, 90f, -90f, 135f, -135f, 180f };
                foreach (float angle in angles)
                {
                    Vector3 alt = Quaternion.Euler(0f, angle, 0f) * stepAsideDir;
                    alt.y = 0f;
                    if (alt.sqrMagnitude < 1e-4f) continue;
                    alt.Normalize();
                    if (CanAdvance(alt, out step))
                    {
                        stepAsideDir = alt;
                        foundAlt = true;
                        break;
                    }
                }
                if (!foundAlt)
                {
                    stepAsideBlockedTime += dt;
                    if (stepAsideBlockedTime >= .45f) steppingAside = false;
                    return;
                }
            }

            stepAsideBlockedTime = 0f;
            if (stepAsideDir.sqrMagnitude > .01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(stepAsideDir), dt * (bike || data.近战追踪 ? 300f : 220f));
            var anim = GetComponentInChildren<Animator>();
            if (anim && anim.runtimeAnimatorController) anim.SetFloat("Speed", moveSpeed);
            transform.position += step;
            if (bike && step.sqrMagnitude > .00001f)
            {
                float spin = step.magnitude * 210f;
                if (wheelFront) wheelFront.Rotate(spin, 0, 0, Space.Self);
                if (wheelRear) wheelRear.Rotate(spin, 0, 0, Space.Self);
            }
            if (!IsPatrolBot && fallSpeed <= 0f && TryRaycastGround(transform.position + Vector3.up * .5f, 4f, out var g, true))
            {
                float targetY = g.point.y + (bike ? 0f : flyingWorker ? 1.4f : .66f);
                if (flyingWorker || transform.position.y <= targetY + 1.25f)
                    transform.position = new Vector3(transform.position.x, targetY, transform.position.z);
            }
        }

        void TickGroundGravity()
        {
            if (!data || Major || dummy || health <= 0) return;
            if (spawnSettings != null && !spawnSettings.允许移动 && data.力场位移 != FieldResponse.可以位移) return;
            if (IsPatrolBot) { FollowPatrolGround(); return; }
            if (flyingWorker) return;
            bool bike = data.种类 == Family.共享单车;
            float clearance = bike ? 0f : .66f;
            if (TryRaycastGround(transform.position + Vector3.up * .5f, 4f, out var g, true))
            {
                float targetY = g.point.y + clearance;
                if (transform.position.y > targetY + .25f)
                {
                    fallSpeed = Mathf.Min(fallSpeed + 18f * Time.deltaTime, 32f);
                    float nextY = Mathf.Max(targetY, transform.position.y - fallSpeed * Time.deltaTime);
                    transform.position = new Vector3(transform.position.x, nextY, transform.position.z);
                    if (nextY <= targetY + .001f) fallSpeed = 0f;
                }
                else
                {
                    fallSpeed = 0f;
                }
                return;
            }
            fallSpeed = Mathf.Min(fallSpeed + 18f * Time.deltaTime, 32f);
            transform.position += Vector3.down * (fallSpeed * Time.deltaTime);
        }
        void Shoot(Shot kind,int color,float speed,float damage,Vector3? mount=null,float turn=120){
            if(StandingDown || !player || (IsManta && kind==Shot.机械鼠))return;
            if(P15){FurnaceShot(kind,color,speed,damage,turn);return;}
            var target=player.transform.position+Vector3.up*(kind==Shot.机械鼠?.1f:1.1f);
            var p=mount??(transform.position+Vector3.up*(Major?1.5f:.55f));
            if(IsManta && eyes.Count>0)p=eyes[0].transform.position;
            Vector3 spawnPos;
            if(kind==Shot.机械鼠)
            {
                if(TryRaycastGround(p+Vector3.up*.25f,25f,out var ground,false,true))p.y=ground.point.y+.14f;
                Vector3 flatDir=target-p;flatDir.y=0f;
                if(flatDir.sqrMagnitude<1e-6f){flatDir=transform.forward;flatDir.y=0f;}
                flatDir=flatDir.sqrMagnitude>1e-6f?flatDir.normalized:Vector3.forward;
                spawnPos = mill ? p + transform.forward * .21f : p + flatDir * .55f;
            }
            else
            {
                var dir=(target-p).normalized;
                spawnPos=mill ? p + Vector3.up * .22f : p+dir*.55f;
            }
            if(optics)
            {
                optics.Fire();
                if(kind!=Shot.机械鼠)
                {
                    Vector3 socket=optics.Port;
                    Vector3 launch=socket+(target-socket).normalized*.125f;
                    // Avoid shooting through cover or backwards when a stationary enemy faces away.
                    if(Vector3.Dot(transform.forward,target-socket)>0 && optics.ClearPath(p,launch))
                        spawnPos=launch;
                }
            }
            var bolt = EnemyBolt.Fire(this,kind,color,spawnPos,target,Mathf.Max(.1f,speed)*BoltSpeedScale,damage*DamageScale,turn);
            if (mill && kind == Shot.机械鼠) bolt.PlinthClearance = 1.14f;
        }
        IEnumerator Pillar(){
            yield return WaitSpawnStun();
            if(P15 && enteredPhase!=PhaseIndex)
                yield return EnterFurnaceStage(HasStages ? data.阶段[PhaseIndex] : new Phase());
            yield return WaitVolley(2);
            while(health>0){threshold=false;var phases=data.阶段;var phase=phases.Length==0?new Phase():phases[Mathf.Min(PhaseIndex,phases.Length-1)];
                if(P15 && enteredPhase!=PhaseIndex)yield return EnterFurnaceStage(phase);
                int groups=P15 ? Random.Range(1,5) : Mathf.Max(1,phase.轮数);
                for(int loop=0;loop<groups;loop++){
                    int color=Random.Range(0,2);cue=P15?"扫地机器人 · 白烟追踪  第 "+(loop+1)+" 组":"普通齐射  "+(loop+1)+" / "+groups;Glow(true,color);
                    yield return WaitVolley(phase.预备);Glow(false,color);
                    if(P15 && threshold)break;
                    var shots=new List<(float time,Emitter emitter,int color,float speed,Step summon)>();
                    float end=0,lastStart=0;
                    foreach(var step in phase.序列)
                    {
                        if(step==null)continue;
                        float start=(step.并行?lastStart:end)+step.延迟;
                        if(P15 && step.召唤敌人)
                        {
                            if(step.数量<=0 || !Phase.CanSummon(step.怪物))continue;
                            // 召唤只占一个时间点，不中断已排好的弹幕，也不进入开场无敌状态。
                            shots.Add((start,null,0,0,step));
                            end=Mathf.Max(end,start);
                        }
                        else
                        {
                            var e=System.Array.Find(data.发射器,x=>x.名称==step.发射器);
                            if(e==null || e.弹种==Shot.领域)continue;
                            int n=step.数量>0?step.数量:e.数量;
                            int tint=e.极性>=0?e.极性:e.弹种==Shot.机械鼠?color:1-color;
                            for(int i=0;i<n;i++)shots.Add((start+i*e.间隔,e,tint,e.速度*step.倍速,null));
                            end=Mathf.Max(end,start+(n-1)*e.间隔);
                        }
                        lastStart=start;
                    }
                    float began=AIClock;
                    foreach(var shot in shots.OrderBy(s=>s.time))
                    {
                        while(AIClock<began+shot.time && !(P15 && threshold))yield return null;
                        if(P15 && threshold)break;
                        if(shot.summon!=null)
                        {
                            SpawnFurnaceGroup(phase,shot.summon.怪物,shot.summon.数量, inSequence: true);
                            continue;
                        }
                        var e=shot.emitter;
                        float k=data.种类==Family.叹息之石 && !mill ? .3f : 1;
                        Shoot(e.弹种,shot.color,shot.speed,e.弹种==Shot.机械鼠?22:18,transform.TransformPoint(e.挂点*k),e.转向);
                    }
                    // 末轮休息时转向并开盖，亮眼后的可攻击时间保持完整。
                    if (mill && loop == groups - 1) yield return PrepareMill(phase.休息);
                    else yield return WaitVolley(phase.休息);
                    if(P15 && threshold)break;
                }
                if(P15 && threshold)continue;
                if(data.种类==Family.叹息之塔)for(int n=0;n<Mathf.Clamp(data.共鸣次数[Mathf.Min(2,PhaseIndex)],1,6);n++)yield return Pulse(true,n,phase);
                if(data.种类==Family.叹息之柱)yield return Pulse(false,0,phase);
                yield return Open(phase.暴露);yield return WaitAI(.8f);
            }
        }
        IEnumerator WaitVolley(float seconds)
        {
            if(!P15){yield return WaitAI(seconds);yield break;}
            float until=AIClock+seconds;
            while(!threshold && AIClock<until)yield return null;
        }
        IEnumerator Pulse(bool tower,int index,Phase phase){
            if(!player)yield break;
            if(P15){yield return FurnacePulse(phase.预警,phase.大招扩散速度);yield break;}
            Pulsing=true;LockedHeight=player.transform.position.y;
            warningColor=debugPulse>=0?debugPulse:index==0?Random.Range(0,2):1-warningColor;
            float delay=tower?data.共鸣预警[Mathf.Min(2,PhaseIndex)]:phase.预警;
            cue=(tower?"断层共鸣 "+(index+1):"领域冲击")+"  "+(warningColor==0?"红":"蓝")+"  ·  "+(tower?"换层或用同色盾":"面向柱身举同色盾");
            Glow(true,warningColor);var ring=new GameObject("断层共鸣 · 扫层波前");
            ring.transform.SetParent(transform,false);
            ring.transform.position=new Vector3(transform.position.x,tower?LockedHeight+.65f:transform.position.y+.3f,transform.position.z);
            ring.transform.rotation=Quaternion.identity;ring.transform.localScale=new Vector3(1/transform.lossyScale.x,1/transform.lossyScale.y,1/transform.lossyScale.z);var shock=ring.gameObject.AddComponent<ResonanceWave>();shock.Configure(Effects.Polar(warningColor));float until=AIClock+delay,next=0;
            while(AIClock<until){shock.Radius(1.83f+.08f*Mathf.Sin(AIClock*7));cue=(tower?"断层共鸣 "+(index+1)+" / "+data.共鸣次数[Mathf.Min(2,PhaseIndex)]:"领域冲击")+"　"+(warningColor==0?"红环":"蓝环")+"　"+(until-AIClock).ToString("0.0")+" 秒　·　"+(tower?"换层或面向塔举同色盾":"面向柱身举同色盾");if(AIClock>=next){player.Sound("S_PillarAlarm",1.2f);next=AIClock+Mathf.Clamp((until-AIClock)*.35f,.18f,.85f);}yield return null;}
            cue=(warningColor==0?"红色":"蓝色")+"冲击环正在扫层";float radius=0;bool resolved=false;
            while(radius<22){radius+=Time.deltaTime*(tower?data.共鸣速度:12);shock.Radius(radius);
                Vector3 delta=player.transform.position-transform.position;delta.y=0;
                if(!resolved&&delta.magnitude<=radius+.25f){resolved=true;if(!tower||Mathf.Abs(player.transform.position.y-LockedHeight)<=data.共鸣半宽)player.Hit((tower?data.共鸣伤害:90)*DamageScale,warningColor,Shot.领域,delta.normalized);}
                yield return null;}
            Destroy(ring.gameObject);Pulsing=false;Glow(false,warningColor);
        }
        IEnumerator PrepareMill(float rest)
        {
            real = Random.Range(0, eyes.Count);
            float start = AIClock;
            float turn = Mathf.Min(.65f, rest);
            while (AIClock < start + rest)
            {
                float t = Mathf.InverseLerp(rest - turn, rest, AIClock - start);
                if (t > 0 && player) mill.Aim(player.transform.position, real, t);
                yield return null;
            }
            mill.Aim(player ? player.transform.position : transform.position, real, 1);
        }

        IEnumerator Open(float seconds){
            if(eyes.Count==0)yield break;
            if(P15){yield return ExposeFurnace(seconds);yield break;}
            polarity=DevDebugController.ColorLock is 0 or 1?DevDebugController.ColorLock:Random.Range(0,2);
            if (mill)
            {
                if (real < 0) yield return PrepareMill(.65f); // 禁止攻击的主门没有前置齐射。
                mill.SetEyes(real, Effects.Polar(polarity));
                Vulnerable = true;
                cue = "核心暴露 · 瞄准" + (polarity == 0 ? "红" : "蓝") + "色亮眼";
                yield return WaitAI(seconds);
                Vulnerable = false;
                real = -1;
                mill.SetEyes(-1, Color.black);
                cue = "";
                yield break;
            }
            var indices=new List<int>();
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
                threshold=false;
                cue="蜂群护卫 · 本体无敌";summonedGuards.Clear();int n=data.蜂群数量[Mathf.Min(2,PhaseIndex)];
                for(int i=0;i<n;i++){float a=2*Mathf.PI*i/n;var g=arena.Spawn(arena.library.Get("Grunt_Drone"),transform.position+new Vector3(Mathf.Sin(a)*4,1.3f,Mathf.Cos(a)*4));if(g){g.forcedShot=(Shot)((i+PhaseIndex)%3);g.flyingWorker=true;summonedGuards.Add(g);}}
                int last=-1;while(summonedGuards.Exists(g=>g&&g.health>0)){int left=summonedGuards.Count(g=>g&&g.health>0);if(last!=left){last=left;cue=$"蜂王无敌　／　剩余 {left} 台巡逻机器人，瞄准头部光点";}yield return null;}
                yield return Open(data.蜂王暴露);var aim=player.transform.position+Vector3.up;var origin=transform.position+Vector3.up*1.55f;cue="蜂王振翅　／　横移躲开三枚蜂刺";if(eyes.Count>0){eyes[0].SetActive(true);CombatVfx.Emission(eyes[0].GetComponent<Renderer>(),Effects.Polar(polarity),3);}yield return WaitAI(.9f);
                if(eyes.Count>0)eyes[0].SetActive(false);for(int i=-1;i<=1;i++)EnemyBolt.Fire(this,Shot.直线,polarity,origin,origin+Quaternion.Euler(0,i*13,0)*(aim-origin),10*BoltSpeedScale,18*DamageScale);
            }
        }
        public bool Hit(Collider hit,int gun,float damage,float multiplier,bool useImpact=false){
            if(DevDebugController.ColorLock==2)return false;
            if(health<=0||!data||!hit||FurnacePlaying)return false;
            engaged = true;
            if(P15Final)return FinishFurnace(hit,gun);
            int eye=eyes.FindIndex(e=>e&&hit.transform.IsChildOf(e.transform));bool blade=gun==2;
            if(Major){
                if(threshold||Pulsing||summoning || (!blade && gun!=polarity))return false;
                if(eye>=0){if(!Vulnerable||eye!=real||gun!=polarity||((P15||mill)&&!hit.enabled))return false;damage*=multiplier*(data.核心伤害/35f);}
                else {if(data.种类==Family.蜂王||data.种类==Family.叹息之塔)return false;damage*=1-Mathf.Clamp01(data.装甲抵抗);}
            }
            else
            {
                if (changing || polarity==2) return false;
                if (!blade && gun!=polarity && (data.种类!=Family.射击敌人 || (arena && arena.IsPolarity))) return false;
                if (eye>=0 && !blade) damage*=multiplier;
            }
            if(!Major && damage>0)hitBar.Hit(health/MaxLife);
            ApplyHealthDamage(damage, useImpact);
            return eye>=0;
        }
        bool HasStages => Major && data.种类!=Family.叹息之石 && data.阶段.Length>0;
        float Remaining(int first)
        {
            float hp=0;
            for(int i=first;i<data.阶段.Length;i++)hp+=Mathf.Max(1,data.阶段[i].阶段生命);
            return hp;
        }
        float StageBase(int index)=>HasStages ? MaxLife*(Remaining(index+1)/Remaining(0)) : 0;
        public float StageHP => overloading ? 0 : Mathf.Max(0,health-StageBase(PhaseIndex));
        public float StageMax => P15Final ? 1 : HasStages ? (PhaseIndex==0 ? MaxLife : StageBase(PhaseIndex-1))-StageBase(PhaseIndex) : MaxLife;
        public string StageTitle => P15Final ? "终焉 · 炉心" : HasStages ? data.阶段[PhaseIndex].阶段名 : "";
        internal void KillByHazard()
        {
            if (health > 0) ApplyHealthDamage(health + 1f);
        }
        void ApplyHealthDamage(float damage, bool useImpact=false)
        {
            if(health<=0 || FurnacePlaying || P15Final || summoning || (threshold && HasStages))return;
            float next=health-damage;
            if(HasStages && PhaseIndex+1<data.阶段.Length && next<=StageBase(PhaseIndex))
            {
                next=StageBase(PhaseIndex);
                if(P15)BreakFurnaceStage(FurnaceLens());
                PhaseIndex++; threshold=true;
                if(P15 && PhaseIndex==2)SaveFurnaceCheckpoint(true);
            }
            if(P15 && next<=0){StartOverload();return;}
            health=Mathf.Max(0,next);
            if(health>0)return;
            CleanupSummons();
            // 先复制当前姿态的可见分件。原怪物与命中体仍在本帧退出战斗。
            if (MechanicalWreck && StudioRange.Mechanical(player) is { } range)
            {
                var body = IsManta ? GetComponentInChildren<MarineRig>()?.transform : transform;
                MechanicalBreak.Play(range, body, IsManta ? "Ray" : mill ? "Mill" : "Bike");
                if (!useImpact) range.StrikePart(transform.position + Vector3.up * (IsManta ? 0 : mill ? 1.2f : .7f),
                    Vector3.zero, StudioRange.Result.Destroyed);
            }
            else if(!dummy && Ordinary && !(useImpact && StudioRange.CanWreck(this)))
                DeathBlast.Play(transform.position + Vector3.up * (IsManta || flyingWorker ? 0 : mill ? 1.2f : .7f), false);
            if(data.种类==Family.射击敌人)arena.teamKills++;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
