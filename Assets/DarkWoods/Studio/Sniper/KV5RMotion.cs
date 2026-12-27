using UnityEngine;

namespace DarkWoods.Studio
{
    // All numbers refer to 60 Hz frames in KV5R_06_第一人称动作. The imported
    // clip has a second sample between frames for fast finger and bolt motion.
    internal sealed class KV5RMotion : IStudioMotion
    {
        enum Move { Draw,Idle,Jog,StopJog,Sprint,StopSprint,Slide,Stand,Air,Land,Aim,Fire,Reload,Heal }
        enum Path { Raise,Return,Lower }
        const float Hip=31,Scoped=166,Drop=184,Rack=199,Return=253,Ready=103;
        const float Load=325,Loaded=457,Empty=508,Chambered=682;
        readonly Hunter h;
        readonly KV2Rig rig;
        readonly KV2Feedback feedback;
        readonly KV2Pose previous;
        readonly KV2Pose branch;
        Move state;
        Path path;
        float age,blend,blendAge,step,focus,hold,exitMix,pace,shotAge,shotFocus,takeoff;
        Vector3 shotOffset;
        Quaternion shotRotation;
        bool trigger,jumped,fromLow,empty,scoped,queued,returning;
        public KV5ROptic Optic { get; }
        public float Frame { get; private set; }
        public float LookScale=>Mathf.Lerp(1,KV5ROptic.Power,Smooth(.20f,1,focus));
        public bool Cycling=>state==Move.Fire || trigger;
        public static float ReloadTime(bool empty)=>(empty?Chambered-Empty:Loaded-Load)/60f;
        bool Aim=>h.WantsStudioAim && !queued;
        bool Low=>state is Move.Slide or Move.Sprint;
        bool Moving=>pace>.32f && !h.Frozen;
        public string Label=>state switch
        {
            Move.Draw=>"拔枪", Move.Jog=>h.StudioCrouch>.25f?"蹲行":"持枪移动",
            Move.Sprint=>"横枪疾跑", Move.StopJog or Move.StopSprint=>"收步",
            Move.Slide=>"滑铲", Move.Stand=>"滑铲收势",
            Move.Air=>h.VerticalSpeed<=0?"下落":fromLow?"滑铲起跳":"起跳", Move.Land=>"落地",
            Move.Aim=>focus>=1?"4× 瞄准":!Aim?"落镜":path==Path.Return?"回镜":"抬镜",
            Move.Fire=>scoped && Frame<Drop?"开镜射击":scoped && Frame<Rack?"自动落镜":
                !scoped && Frame<49?"腰射":BoltLabel(),
            Move.Reload=>empty?"空仓换弹":"常规换弹", Move.Heal=>"急救",
            _=>h.StudioCrouch>.35f?"蹲下":"持枪"
        };

        string BoltLabel()
        {
            float t=Frame-(scoped?Rack:49);
            return t<13?"握住拉柄":t<23?"后拉枪机":t<32?"推回闭锁":"回握护木";
        }

        public KV5RMotion(Hunter owner,KV2Rig model)
        {
            h=owner;
            rig=model;
            Sample(1);
            previous=new KV2Pose(rig);
            branch=new KV2Pose(rig);
            feedback=new KV2Feedback(rig,sniper:true);
            Optic=new KV5ROptic(h,rig);
        }

        static float Smooth(float a,float b,float v)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
        void Sample(float frame)
        {
            Frame=frame;
            rig.Sample(0,1+(frame-1)*2);
        }

        public void Reset(bool draw)
        {
            state=draw && h.Equipping ? Move.Draw : Move.Idle;
            trigger=jumped=queued=returning=empty=scoped=fromLow=false;
            age=step=blend=blendAge=focus=hold=exitMix=pace=0;
            shotAge=10;
            Optic.Tick(0);
            Sample(1);
            if(state==Move.Draw)Draw();
            feedback.Reset();
        }

        public void Hide()
        {
            queued=trigger=false;
            Optic.Hide();
        }

        public void Jump()=>jumped=true;
        public void Shot()
        {
            trigger=true;
            shotAge=0;
            feedback.Shot(h.fired);
        }

        // During a cycle the current shot owns the bolt. R waits for hand
        // contact to end. On the last shot it can join the empty reload early.
        public bool DeferReload()
        {
            queued=Cycling || state==Move.Aim && focus>0;
            return queued;
        }

        // Fire on the actual press, even when raising or lowering the sight.
        // Hunter owns ammo, the ray and the individual weapon's shot clock.
        public void Input(bool pressed)
        {
            if(h.Healing || h.Equipping || h.ReloadFraction>=0)return;
            if(queued)
            {
                if(!Cycling && focus<=0)
                {
                    queued=false;
                    h.Reload();
                }
                return;
            }
            if(pressed && !Cycling)h.Fire();
        }

        void Start(Move next,float frames=0,float offset=0)
        {
            if(frames>0)previous.Save(rig);
            blendAge=0;
            blend=frames;
            state=next;
            age=offset;
        }

        void Draw()
        {
            Sample(1);
            float t=h.StudioDraw;
            var root=rig.nodes[KV2Rig.Gun];
            float away=1-Smooth(0,.86f,t);
            float settle=Smooth(.58f,.83f,t)*(1-Smooth(.83f,1,t));
            root.localPosition+=new Vector3(.084f,-.45f,.024f)*away+Vector3.up*(.008f*settle);
            root.localRotation=Quaternion.Euler(24*away-1.4f*settle,19*away,-28*away)*root.localRotation;
        }

        void AimIn(bool again,float offset=0)
        {
            path=again?Path.Return:Path.Raise;
            focus=hold=0;
            Start(Move.Aim,again?0:Low?7:4,offset);
        }

        void Sight(float dt)
        {
            // Reversing a partial lift retraces that curve. After full contact,
            // dropping the sight follows its own lower arc over fifteen frames.
            bool up=Aim;
            if(!up && focus>=1)path=Path.Lower;
            float old=focus;
            focus=Mathf.MoveTowards(focus,up?1:0,dt/(up?12:15));
            if(focus>.9999f)focus=1;
            if(focus<.0001f)focus=0;
            if(focus==1 && old==1)hold+=dt;
            else hold=0;
            if(path==Path.Lower && focus>=1)path=Path.Raise;
            Sample(path switch
            {
                Path.Lower=>286+(1-focus)*15,
                Path.Return=>Return+focus*12+Mathf.Min(hold,17),
                _=>135+focus*12+Mathf.Min(hold,13)
            });
        }

        void Fire()
        {
            if(trigger)
            {
                trigger=false;
                shotFocus=focus;
                scoped=Optic.Visible;
                returning=scoped;
                exitMix=0;
                float transition=state==Move.Aim ? (focus>=1?0:8)
                    : state==Move.Idle?0:Low?9:5;
                Start(Move.Fire,transition);
                if(transition>0)
                {
                    // The opening kick must survive a blend from a moving pose.
                    var gun=rig.nodes[KV2Rig.Gun];
                    gun.GetLocalPositionAndRotation(out var p,out var q);
                    Sample(scoped?147:1);
                    shotOffset=p-gun.localPosition;
                    shotRotation=q*Quaternion.Inverse(gun.localRotation);
                }
            }
            float release=scoped?Return-Scoped:Ready-Hip;
            float rack=scoped?Rack-Scoped:49-Hip;
            // If R arrived before reaching for the bolt, an empty magazine
            // goes straight to F508. Its own final stroke chambers the round.
            if(queued && h.magazine[h.slot]==0 && age>=rack && age-step<rack)
            {
                focus=0;
                Start(Move.Idle);
                queued=false;
                h.Reload();
                if(h.ReloadFraction>=0){Reload();return;}
                Start(Move.Fire,0,rack);
            }
            if(age>=release)
            {
                float rest=age-release;
                focus=0;
                if(Aim)
                {
                    AimIn(scoped,rest);
                    Sight(rest);
                }
                else
                {
                    Start(Move.Idle,5);
                    Sample(1);
                }
                return;
            }
            float frame=(scoped?Scoped:Hip)+age;
            focus=scoped?Mathf.Clamp01((Rack-frame)/(Rack-Drop)):0;
            if(age<blend)focus=Mathf.Lerp(shotFocus,focus,Smooth(0,blend,age));
            // The two authored exits coincide at F226/F76. A change of mind
            // during the push only blends the two exits, never skips the bolt.
            if(scoped && frame>=226)
            {
                if(returning){exitMix=Aim?0:1;returning=false;}
                exitMix=Mathf.MoveTowards(exitMix,Aim?0:1,step/5);
                if(exitMix>0)
                {
                    Sample(frame-150);
                    branch.Save(rig);
                }
                Sample(frame);
                if(exitMix>0)branch.Apply(rig,exitMix);
            }
            else Sample(frame);
        }

        void Reload()
        {
            if(state!=Move.Reload)
            {
                empty=h.magazine[h.slot]==0;
                Start(Move.Reload,Low?10:4);
            }
            Sample(Mathf.Lerp(empty?Empty:Load,empty?Chambered:Loaded,h.ReloadFraction));
        }

        void Travel()
        {
            bool air=jumped || h.Rising || !h.Grounded;
            if(air)
            {
                if(state!=Move.Air)
                {
                    fromLow=Low;
                    takeoff=jumped && h.VerticalSpeed>0?h.VerticalSpeed:h.JumpSpeed;
                    Start(Move.Air,fromLow?5:3);
                }
                // The authored arc lasts 35 frames. Drive the approach to
                // contact with the real vertical speed, including boosted jumps.
                float t=Mathf.Clamp(17.5f*(1-h.VerticalSpeed/takeoff),0,34);
                Sample((fromLow?1221:1053)+t);
                return;
            }
            if(state==Move.Air)
            {
                // On a level floor the last airborne sample is already the
                // direct predecessor of contact. Only blend an early impact.
                bool early=Frame<(fromLow?1253:1085);
                Start(Move.Land,early?3:0);
            }
            if(h.Sliding)
            {
                if(state!=Move.Slide)
                {
                    fromLow=state==Move.Sprint;
                    Start(Move.Slide,5);
                }
                if(fromLow && age<38)Sample(1183+age);
                else
                {
                    float t=fromLow?age-38:age-11;
                    Sample(976+(t<0?t:Mathf.Repeat(t,43)));
                }
                return;
            }
            bool sprint=Moving && h.IsSprinting;
            if(state==Move.Land && age<(Moving?9:17))
            {
                Sample((fromLow?1256:1088)+age);
                return;
            }
            if(state==Move.Slide && !sprint)Start(Move.Stand,4);
            if(state==Move.Stand && age<13 && !sprint)
            {
                Sample(1019+age);
                return;
            }
            if(state==Move.Sprint && !sprint)Start(Move.StopSprint,5,Mathf.Max(0,10-age));
            if(state==Move.StopSprint && age<11 && !sprint)
            {
                Sample(927+age);
                return;
            }
            if(sprint)
            {
                if(state!=Move.Sprint)
                {
                    bool link=state==Move.Slide;
                    Start(Move.Sprint,link?4:6,link?12:0);
                }
                Sample(age<12?837+age:849+Mathf.Repeat(age-12,39));
                return;
            }
            if(Moving)
            {
                if(state!=Move.Jog)Start(Move.Jog,6);
                Sample(age<11?704+age:715+Mathf.Repeat(age-11,46));
                return;
            }
            if(state==Move.Jog)Start(Move.StopJog,5);
            if(state==Move.StopJog && age<12)
            {
                Sample(807+age);
                return;
            }
            if(state!=Move.Idle)Start(Move.Idle,6);
            Sample(1309+Mathf.Repeat(age,120));
        }

        void Transition()
        {
            float weight=1-Smooth(0,blend,blendAge);
            if(state!=Move.Fire){previous.Apply(rig,weight);return;}
            var gun=rig.nodes[KV2Rig.Gun];
            gun.GetLocalPositionAndRotation(out var p,out var q);
            previous.Apply(rig,weight);
            gun.SetLocalPositionAndRotation(p+shotOffset*weight,
                Quaternion.Slerp(Quaternion.identity,shotRotation,weight)*q);
        }

        public void Tick(float dt)
        {
            step=dt*60;
            age+=step;
            blendAge+=step;
            shotAge+=dt;
            if(h.Frozen || h.wheel || h.Healing)queued=false;
            var v=h.LocalMoveVelocity;
            pace=Mathf.Sqrt(v.x*v.x+v.z*v.z);
            if(Cycling)Fire();
            else if(h.ReloadFraction>=0)Reload();
            else if(h.Equipping)Draw();
            else if(h.Healing)
            {
                if(state!=Move.Heal)Start(Move.Heal,10);
                focus=0;
                Sample(1);
                rig.nodes[0].localPosition+=Vector3.down*.51f;
            }
            else if(Aim || state==Move.Aim && focus>0)
            {
                if(state!=Move.Aim){AimIn(false);Sight(0);}
                else Sight(step);
            }
            else Travel();
            if(blendAge<blend)Transition();
            jumped=false;
            feedback.Tick(shotAge,h.magazine[h.slot],0,0,0);
            Optic.Tick(Smooth(.60f,.92f,focus));
        }

        public void Dispose()
        {
            feedback.Dispose();
            Optic.Dispose();
        }
    }
}
