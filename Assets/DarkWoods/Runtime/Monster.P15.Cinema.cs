using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    public partial class Hunter
    {
        internal bool FurnaceCamera { get; private set; }
        Pose beforeFilm;
        float beforeFov;
        bool mountVisible;

        internal void FurnaceView(bool active,bool returnToFloor=false,P15RoomTemplate room=null)
        {
            if(!eye || active==FurnaceCamera)return;
            FurnaceCamera=cinematic=active;
            if(active)
            {
                beforeFilm=new Pose(eye.transform.localPosition,eye.transform.localRotation);
                beforeFov=eye.fieldOfView;
                mountVisible=weaponMount.gameObject.activeSelf;
                weaponMount.gameObject.SetActive(false);
                if(outgoing)outgoing.gameObject.SetActive(false);
                if(dressing)dressing.SetActive(false);
                guard=false;
                return;
            }
            eye.transform.SetLocalPositionAndRotation(beforeFilm.position,beforeFilm.rotation);
            eye.fieldOfView=beforeFov;
            if(weaponMount)weaponMount.gameObject.SetActive(mountVisible);
            if(!returnToFloor)return;
            RestoreFlight();
            motor.enabled=false;
            if(room)
            {
                var p=room.transform.TransformPoint(room.entry);
                if(Physics.Raycast(p+Vector3.up*.15f,Vector3.down,out var ground,2.2f,-1,QueryTriggerInteraction.Ignore))
                    p=ground.point+Vector3.up*.025f;
                transform.SetPositionAndRotation(p,room.transform.rotation*room.facing);
            }
            else transform.SetPositionAndRotation(arena.spawnPosition,arena.EntryRotation);
            motor.enabled=true;
            falling=false;
            peak=transform.position.y;
            vertical=recoil=pitch=0;
            carriedVelocity=nexusPush=Vector3.zero;
            Scope=0;
            UpdateCameraTransform();
        }
    }

    public partial class Monster
    {
        Hunter audience;
        internal Vector3? FurnaceImpact { private get; set; }
        internal bool FurnacePlaying=>audience || overloading;
        internal bool EnteringFurnace;
        P15RoomTemplate SharedPit=>portFoundry ? portFoundry.Shared : null;
        P15Fragments fragments;
        ParticleSystem dust, sparks;
        Light blast;
        static readonly int Burn=Shader.PropertyToID("_Burn");

        void BeginFurnaceShot()
        {
            audience=player;
            if(audience)audience.FurnaceView(true);
            if(!dust)
            {
                var smoke=P15.GetComponentInChildren<ParticleSystemRenderer>();
                if(smoke)dust=Ejecta(transform.position,smoke.sharedMaterial,false);
                sparks=Ejecta(transform.position,CombatVfx.Beam,true);
                blast=CombatVfx.Lamp(transform,new Color(1,.24f,.035f),18,0);
            }
        }

        void EndFurnaceShot(bool land=false)
        {
            EnteringFurnace=false;
            if(audience)audience.FurnaceView(false,land,SharedPit);
            audience=null;
            if(blast)blast.intensity=0;
            if(P15)P15.transform.localPosition=Vector3.zero;
        }

        void OnDisable()
        {
            if(FurnacePlaying)EndFurnaceShot();
            if(fragments!=null && P15)
            {
                fragments.Reset();
                fragments=null;
            }
        }

        void FrameFurnace(Vector3 from,Vector3 aim,float fov,float shake=0)
        {
            if(!audience || !audience.eye)return;
            var cam=audience.eye;
            float t=Time.time;
            aim+=new Vector3(Mathf.Sin(t*89),Mathf.Cos(t*67),Mathf.Sin(t*59))*shake;
            cam.transform.SetPositionAndRotation(transform.TransformPoint(from),
                transform.rotation*Quaternion.LookRotation(aim-from));
            cam.fieldOfView=fov;
        }

        static Vector3 Orbit(float angle,float radius,float y)=>
            Quaternion.Euler(0,angle,0)*Vector3.forward*radius+Vector3.up*y;
        static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

        // World-space dust and streaks stay behind when the furnace moves.
        void Vent(float height,float radius,int count,float speed,bool fiery)
        {
            if(dust && !dust.isPlaying)dust.Play();
            if(!sparks.isPlaying)sparks.Play();
            var rng=new System.Random(133+count+(int)(100*radius));
            float Pick(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            for(int i=0;i<count;i++)
            {
                bool smoke=dust && i%4==0;
                var dir=Orbit(i*137.51f+Pick(-9,9),1,0);
                var p=new ParticleSystem.EmitParams {
                    position=transform.position+dir*(radius*Pick(.83f,1.06f))+Vector3.up*(height+Pick(0,.21f)),
                    velocity=(dir*Pick(.48f,1.23f)+Vector3.up*Pick(.1f,1.12f))*speed*(smoke?.38f:1),
                    startLifetime=Pick(.61f,1.54f),
                    startSize=smoke?Pick(1.65f,3.25f):Pick(.028f,.084f),
                    rotation=Pick(0,360),
                    startColor=smoke && !fiery?new Color(.73f,.79f,.87f,.94f):Color.white
                };
                (smoke?dust:sparks).Emit(p,1);
            }
        }

        IEnumerator FurnaceEntrance()
        {
            EnteringFurnace=true;
            BeginFurnaceShot();
            var chimney=P15.GetComponentInChildren<ParticleSystem>();
            if(chimney)chimney.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            bool opened=false,closed=false;
            int vents=0;
            for(float t=0;t<7.45f;t+=Time.deltaTime)
            {
                float rise=Ease(.21f,3.07f,t);
                float settle=.13f*(Ease(2.68f,3.04f,t)-Ease(3.04f,3.28f,t));
                P15.transform.localPosition=Vector3.up*((rise-1)*12.65f+settle);
                if(chimney && rise>.87f && !chimney.isPlaying)chimney.Play();
                if(vents<7 && t>=.2f+vents*.49f)
                {
                    Vent(.17f,vents<4?2.21f:vents<5?3.5f:5.96f,vents>=5?164:72,vents==6?6:3.6f,false);
                    if(audience && vents is 0 or 6)audience.FieldSound("Impact",.84f,.56f);
                    vents++;
                }
                if(t<3.55f)
                {
                    float u=Ease(0,4.1f,t);
                    FrameFurnace(Orbit(51-34*u,18.6f-1.1f*u,18-3*u),Vector3.up*(1.1f+5.38f*rise),49f,
                        .047f*Mathf.Sin(Mathf.PI*rise)+.073f*Ease(2.89f,3.05f,t)*(1-Ease(3.05f,3.32f,t)));
                }
                else if(t<5.16f)
                {
                    float u=(t-3.55f)/1.61f;
                    FrameFurnace(Orbit(62-49*u,3.21f-1.31f*u,17.31f-u),Vector3.up*11.79f,44f);
                }
                else
                {
                    float u=Ease(5.16f,7.4f,t);
                    if(!opened && t>5.32f)
                    {
                        P15.SetEye(0,true,Effects.Polar(0));
                        if(audience)audience.Sound("S_PillarAlarm",.54f);
                        opened=true;
                    }
                    if(opened && !closed)
                    {
                        float flare=Ease(6.14f,6.48f,t)*(1-Ease(6.48f,6.81f,t));
                        float strength=(.8f+.65f*flare)*(1-.81f*Ease(6.56f,6.86f,t));
                        P15.SetEye(0,true,Effects.Polar(0)*strength);
                    }
                    if(!closed && t>6.86f)
                    {
                        CloseFurnace();
                        if(audience)audience.FieldSound("Impact",.57f,.68f);
                        closed=true;
                    }
                    FrameFurnace(new Vector3(1.07f-1.36f*u,8.35f-.87f*u,7.24f-1.42f*u),
                        new Vector3(0,7.45f,2.76f),36-6*u);
                }
                yield return null;
            }
            CloseFurnace();
            EndFurnaceShot();
            RunAI(Pillar());
        }

        IEnumerator FurnaceCollapse()
        {
            BeginFurnaceShot();
            var layout=portFoundry ? null : arena.GetComponent<P15Layout>();
            fragments=new P15Fragments(P15,SharedPit?SharedPit.platforms:layout?layout.四阶段飞天障碍物:null);
            var origin=transform.position+Vector3.up*9.3f;
            blast.transform.position=transform.position+Vector3.up*6.4f;
            if(!field)field=FurnaceField.Create(transform);
            bool burst=false,fieldOn=false,impact=false;
            for(float t=-.65f;t<4.42f;t+=Time.deltaTime)
            {
                if(!burst && t>=0)
                {
                    if(audience)audience.Sound("S_FieldOverload",.83f);
                    Vent(6.8f,3.14f,286,12.3f,true);
                    fragments.Burst(false);
                    burst=true;
                }
                if(t>=0)fragments.Fall(t);
                if(!impact && t>1.03f)
                {
                    if(audience)audience.FieldSound("Impact",1,.48f);
                    Vent(1.58f,4.94f,175,7.3f,false);
                    impact=true;
                }
                if(!fieldOn && t>=.16f)
                {
                    field.Begin(origin,new Color(1,.009f,.008f),true);
                    fieldOn=true;
                }
                if(fieldOn)
                {
                    if(t<.4f)field.Charge((t-.16f)/.24f);
                    else field.Expand(Mathf.Lerp(1,21,1-Mathf.Pow(1-Mathf.InverseLerp(.4f,2.83f,t),2)),21,true);
                }
                float force=t<0?0:Mathf.Exp(-t*3.81f);
                blast.intensity=t<0?(-t<.42f?(.42f+t)*200:0):684*force;
                float pan=Ease(-.65f,4.75f,t),wide=Ease(-.41f,1.97f,t);
                float reveal=portFoundry?0:Ease(1.65f,4.18f,t);
                FrameFurnace(Orbit(13+32*pan,16+(portFoundry?3:10)*wide+reveal,14.4f+(portFoundry?5:13)*wide+reveal),
                    Vector3.up*(6.48f+1.14f*wide-.93f*reveal),48+wide*6+reveal,.22f*force);
                yield return null;
            }
            field.Hide();
            fragments.Lock();
            EndFurnaceShot(fragments.Traps(audience));
            StartCoreBattle();
        }

        IEnumerator FurnaceFinale()
        {
            var origin=player.eye.transform.position;
            var hit=FurnaceImpact??P15.lava.GetComponent<Renderer>().bounds.center;
            BeginFurnaceShot();
            var tracer=new GameObject("终击 · 红色弹迹").AddComponent<LineRenderer>();
            tracer.transform.SetParent(transform,false);
            CombatVfx.Emission(tracer,new Color(1,.12f,.026f),8);
            tracer.positionCount=2;
            tracer.useWorldSpace=true;
            tracer.startWidth=.026f;
            tracer.endWidth=.067f;
            var parts=P15.GetComponentsInChildren<MeshRenderer>().Concat(fragments.Platforms)
                .Where(r=>r.enabled).ToArray();
            var block=new MaterialPropertyBlock();
            var chimney=P15.GetComponentInChildren<ParticleSystem>();
            if(chimney)chimney.Stop();
            var fire=P15.rotor.GetComponentInChildren<Light>();
            var crown=transform.position+Vector3.up*ChimneyHeight;
            var delays=parts.Select(r=>Mathf.Min(1.62f,Vector3.Distance(r.bounds.center,crown)*.087f)).ToArray();
            blast.transform.position=crown;
            bool burst=false,splash=false;
            for(float t=-.54f;t<4.58f;t+=Time.deltaTime)
            {
                if(!splash)
                {
                    tracer.SetPosition(0,Vector3.Lerp(origin,hit,Mathf.InverseLerp(-.48f,-.28f,t)));
                    tracer.SetPosition(1,Vector3.Lerp(origin,hit,Mathf.InverseLerp(-.6f,-.34f,t)));
                    if(t>=-.28f)
                    {
                        Destroy(tracer.gameObject);
                        CombatVfx.Burst(hit,new Color(1,.36f,.04f),34,.16f);
                        Vent(11.87f,.57f,52,6.3f,true);
                        splash=true;
                    }
                }
                if(!burst && t>=0)
                {
                    DeathBlast.Play(crown+Vector3.up*.7f,false,2.2f);
                    StartCoroutine(FurnaceRupture());
                    Vent(12.5f,1.45f,200,11.6f,true);
                    fragments.Burst(true);
                    burst=true;
                }
                if(t>=0)fragments.Scatter(t,true);
                blast.intensity=t<0?246*Ease(-.32f,0,t):355*Mathf.Exp(-t*5);
                if(t>.47f)
                {
                    for(int i=0;i<parts.Length;i++)
                    {
                        var r=parts[i];
                        if(!r.enabled)continue;
                        float burn=Ease(.47f,2.99f,t-delays[i]);
                        r.GetPropertyBlock(block);
                        block.SetFloat(Burn,burn);
                        r.SetPropertyBlock(block);
                        if(burn>.3f)r.shadowCastingMode=ShadowCastingMode.Off;
                        if(burn>.96f)r.enabled=false;
                    }
                    if(fire && t>2.1f)fire.enabled=false;
                }
                float u=Ease(-.48f,4.42f,t);
                FrameFurnace(Orbit(8+31*u,7.4f+(portFoundry?10:18)*u,19+10*Ease(-.17f,2.91f,t)),
                    Vector3.up*(11.84f-8.15f*u),51f,t>=0?.21f*Mathf.Exp(-4*t):0);
                yield return null;
            }
            EndFurnaceShot(!portFoundry || SharedPit);
            BossSpeech.Defeated(BossSpeaker.巴贝奇);
            Destroy(gameObject);
        }
    }
}
