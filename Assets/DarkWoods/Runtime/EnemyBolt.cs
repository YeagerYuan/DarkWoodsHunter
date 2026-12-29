using UnityEngine;
namespace DarkWoods
{
    public class EnemyBolt : MonoBehaviour
    {
        public Shot kind; public int polarity; public float damage;
        Vector3 direction;float speed,turn,expires,plumeUntil; Transform owner;
        Monster pursuingGuard;
        bool furnace, machineRoomTracker;
        internal float PlinthClearance;
        GroundDroneVisual model;
        const float DiscHeight=.095f;
        public static EnemyBolt Fire(Monster source,Shot type,int color,Vector3 position,Vector3 target,float velocity,float hit,float turnRate=120)
        {
            var bolt=Spawn(source ? source.transform : null, type, color, position, target, velocity, hit, turnRate, source && source.P15);
            if (type is Shot.空中追踪 or Shot.机械鼠) bolt.pursuingGuard = source;
            bolt.machineRoomTracker = type==Shot.空中追踪 && SonnySignals.IsMachineRoomGuard(source);
            if(source && source.hatchOwner)source.hatchOwner.TrackHatchShot(bolt);
            if(source && source.data && source.data.种类==Family.叹息之柱 && type==Shot.空中追踪)
            {
                bolt.plumeUntil=Time.time+(bolt.furnace?.42f:.28f);
                CombatVfx.Exhaust(bolt.transform);
                if(bolt.furnace) bolt.FurnacePlume(source.P15);
            }
            return bolt;
        }
        void FurnacePlume(P15Rig rig)
        {
            // Emit the first roll of vapor immediately, then leave a short, dissipating wake.
            var ps = GetComponentInChildren<ParticleSystem>();
            var chimney = rig.GetComponentInChildren<ParticleSystemRenderer>();
            if (!ps || !chimney || !chimney.sharedMaterial) return;
            var core=transform.Find("弹体");
            if(core && rig.vaporCore && core.TryGetComponent<SphereCollider>(out var hit))
            {
                // Spread the luminous envelope while retaining the projectile's physical radius.
                core.localScale*=1.72f;
                hit.radius/=1.72f;
                core.GetComponent<MeshRenderer>().sharedMaterial=rig.vaporCore;
            }
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = chimney.sharedMaterial;
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.48f, .71f);
            main.startSize = new ParticleSystem.MinMaxCurve(.42f, .66f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            main.startColor = new Color(1f, 1f, 1f, 1f);
            var emission = ps.emission;
            emission.rateOverTime = 60;
            var volume = ps.sizeOverLifetime;
            volume.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .52f, 1, 1.85f));
            var noise = ps.noise;
            noise.strength = .52f;
            ps.Play();
            for (int i = 0; i < 14; i++)
            {
                float a = i * 2.4f;
                Vector3 radial = new(Mathf.Sin(a),0,Mathf.Cos(a));
                var p = new ParticleSystem.EmitParams
                {
                    position = transform.position + radial * .12f - Vector3.up * (.09f + i * .028f),
                    velocity = radial * .45f + Vector3.up * .42f,
                    startSize = .65f
                };
                ps.Emit(p, 1);
            }
        }
        public static EnemyBolt FireFrom(Transform source,Shot type,int color,Vector3 position,Vector3 target,float velocity,float hit,float turnRate)
        {
            return Spawn(source,type,color,position,target,velocity,hit,turnRate,false);
        }
        static EnemyBolt Spawn(Transform source,Shot type,int color,Vector3 position,Vector3 target,float velocity,float hit,float turnRate,bool furnace)
        {
            if (Hunter.Current) Hunter.Current.EnemyLaunch(source, type, position);
            var root=new GameObject(type.ToString());
            if (source && source.gameObject.scene != root.scene)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,source.gameObject.scene);root.transform.position=position;
            var b=root.AddComponent<EnemyBolt>();b.owner=source;b.kind=type;b.polarity=type==Shot.空中追踪||type==Shot.直线?-1:color;b.damage=hit;b.speed=velocity;b.turn=turnRate;b.direction=(target-position).normalized;b.expires=Time.time+14;
            Color tint=b.polarity<0?Color.white:Effects.Polar(color);
            b.furnace=furnace;
            if (furnace) b.PlinthClearance = 6.32f;
            if(furnace && type==Shot.机械鼠)
            {
                root.name=color==0?"红色扫地机器人":"蓝色扫地机器人";
                var hitbox=root.AddComponent<BoxCollider>();
                hitbox.size=new Vector3(.48f,.16f,.48f);
                hitbox.isTrigger=true;
                b.model=GroundDroneVisual.Mount(root.transform,true,color);
                return b;
            }
            if(type==Shot.机械鼠)
            {
                // Preserve the original scaled sphere trigger independently of the new mesh.
                var body=new GameObject("弹体");
                body.transform.SetParent(root.transform,false);
                body.transform.localScale=new Vector3(.29f,.22f,.48f);
                var hitbox=body.AddComponent<SphereCollider>();
                hitbox.radius=.5f;
                hitbox.isTrigger=true;
                b.model=GroundDroneVisual.Mount(root.transform,false,color);
                CombatVfx.Bolt(root.transform,b.model.chassis,tint,true);
                return b;
            }
            var orb=Effects.Shape("弹体",PrimitiveType.Sphere,root.transform,Vector3.zero,Vector3.one*.20f,tint,true);
            orb.GetComponent<Collider>().isTrigger=true;
            CombatVfx.Bolt(root.transform,orb.GetComponent<Renderer>(),tint,false);
            return b;
        }
        static readonly RaycastHit[] castHits = new RaycastHit[16];
        public bool OwnedBy(Transform source) => owner==source;
        bool SphereCastIgnoringOwner(Vector3 origin, float radius, Vector3 dir, float maxDist, out RaycastHit nearest)
        {
            int count = Physics.SphereCastNonAlloc(origin, radius, dir, castHits, maxDist, kind == Shot.机械鼠 || !Hunter.Current ? Physics.AllLayers : Hunter.Current.ShotMask, QueryTriggerInteraction.Ignore);
            nearest = default;
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var c = castHits[i];
                if (!c.collider || (owner && c.transform.IsChildOf(owner))) continue;
                if (c.distance < best) { best = c.distance; nearest = c; }
            }
            return best < float.PositiveInfinity;
        }
        bool RaycastGroundIgnoringOwner(Vector3 origin, float maxDist, out RaycastHit nearest)
        {
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, castHits, maxDist, -1, QueryTriggerInteraction.Ignore);
            nearest = default;
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var c = castHits[i];
                if (!c.collider || (owner && c.transform.IsChildOf(owner)) || c.collider.GetComponentInParent<Hunter>()) continue;
                if (c.distance < best) { best = c.distance; nearest = c; }
            }
            return best < float.PositiveInfinity;
        }
        void HitPlayer(Hunter h)
        {
            float before = h.health;
            h.Hit(damage,polarity,kind,direction);
            if(machineRoomTracker && h.health < before) SonnySignals.TrackerHit(h);
        }
        void Update()
        {
            if(Time.deltaTime<=0)return;
            var h=Hunter.Current;if(!h||Time.time>expires || (pursuingGuard && pursuingGuard.StandingDown)){Destroy(gameObject);return;}
            var p=transform.position;var target=h.transform.position+Vector3.up*(kind==Shot.机械鼠?.12f:h.BodyCenterHeight);
            if(Time.time<plumeUntil)
            {
                transform.position+=Vector3.up*(Time.deltaTime*(furnace?3.4f:1.56f));
                return;
            }
            if(kind!=Shot.直线){var d=target-p;if(kind==Shot.机械鼠)d.y=0;if(d.sqrMagnitude>1e-6f)direction=Vector3.RotateTowards(direction,d.normalized,turn*Mathf.Deg2Rad*Time.deltaTime,1).normalized;}
            if(kind==Shot.机械鼠)
            {
                direction.y=0;
                if(direction.sqrMagnitude>1e-6f)direction.Normalize();
                if(PlinthClearance > 0 && owner)
                {
                    // Stay outside the stationary circular plinth when the player runs around the stack.
                    var outward=Vector3.ProjectOnPlane(p-owner.position,Vector3.up);
                    if(outward.sqrMagnitude < PlinthClearance * PlinthClearance)
                    {
                        outward.Normalize();
                        if(Vector3.Dot(direction,outward)<.12f)
                        {
                            var tangent=Vector3.Cross(Vector3.up,outward);
                            if(Vector3.Dot(tangent,direction)<0)tangent=-tangent;
                            direction=(tangent+outward*.14f).normalized;
                        }
                    }
                }
                if(RaycastGroundIgnoringOwner(p+Vector3.up*.6f,2f,out var ground)) p.y=ground.point.y+(furnace?DiscHeight:.13f);
            }
            float step=speed*Time.deltaTime;
            bool climbed = false;
            if(direction.sqrMagnitude>0){
                if(SphereCastIgnoringOwner(p,.055f,direction,step,out var hit))
                {
                    bool hitHunter = hit.collider.GetComponentInParent<Hunter>();
                    bool canClimb = false;
                    if (!hitHunter && kind == Shot.机械鼠)
                    {
                        canClimb = hit.normal.y >= 0.45f;
                        if (!canClimb)
                        {
                            Vector3 highOrigin = p + Vector3.up * 0.48f;
                            bool highClear = !SphereCastIgnoringOwner(highOrigin, .055f, direction, step + .08f, out _);
                            if (highClear && RaycastGroundIgnoringOwner(p + direction * Mathf.Max(step, hit.distance + .06f) + Vector3.up * .55f, .75f, out var stepGround)
                                && stepGround.normal.y >= 0.45f && stepGround.point.y <= p.y + 0.45f)
                            {
                                p.y = stepGround.point.y + (furnace ? DiscHeight : .13f);
                                canClimb = true;
                            }
                        }
                    }
                    if (!canClimb)
                    {
                        CombatVfx.Burst(hit.distance > 0f ? hit.point : p,polarity<0?Color.white:Effects.Polar(polarity),6);
                        if(hitHunter)HitPlayer(h);
                        Destroy(gameObject);return;
                    }
                    climbed = true;
                }
                transform.rotation=Quaternion.LookRotation(direction);
            }
            if(model)model.Roll(step);
            var next=p+direction*step;
            if(climbed && RaycastGroundIgnoringOwner(next+Vector3.up*.6f,2f,out var nextGround) && nextGround.point.y<=p.y+0.55f)
                next.y=nextGround.point.y+(furnace?DiscHeight:.13f);
            var nearest=Vector3.Lerp(p,next,Mathf.Clamp01(Vector3.Dot(target-p,next-p)/Mathf.Max(.000001f,(next-p).sqrMagnitude)));
            if(Vector3.Distance(nearest,target)<.46f){CombatVfx.Burst(nearest,polarity<0?Color.white:Effects.Polar(polarity),6);HitPlayer(h);Destroy(gameObject);return;}transform.position=next;
        }
        public bool Intercept(int color)
        {
            if (kind != Shot.机械鼠 || color != polarity || !gameObject.activeInHierarchy) return false;
            if (StudioRange.Mechanical(Hunter.Current) is { } range)
            {
                if (model) MechanicalBreak.Play(range, model.transform, furnace ? "Sweeper" : "Rat");
                range.StrikePart(transform.position, Vector3.zero, StudioRange.Result.Destroyed);
            }
            gameObject.SetActive(false);
            Destroy(gameObject);
            return true;
        }
    }
}
