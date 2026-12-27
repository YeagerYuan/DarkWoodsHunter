using UnityEngine;

namespace DarkWoods.Studio
{
    // All three clips use Blender frame numbers at 60 Hz. Hunter supplies
    // every gameplay decision, including ammo, movement, guard and healing.
    internal sealed class KV5Motion : IStudioMotion
    {
        internal enum Motion
        {
            Draw,Ready,Step,Stride,Settle,Run,StopRun,Sprint,Regrip,Slide,Stand,SlideToRun,
            Air,Land,Fire,Reload,Guard,Lower,Heal
        }
        const int Base=0,Steps=1,Shield=2;
        // The studio's normal two-hand carry is independent of the optional horizontal sprint.
        internal const int StepIn=382,StrideLoop=400,Period=36,StepOut=436,Settled=457;
        internal const float StrideRate=.84f;
        const float Release=103,Rest=135,Touch=122;
        const float Raise=103,High=125,Return=185,Gripped=213;
        readonly KV2Rig rig;
        readonly Hunter h;
        readonly KV5Blend blend;
        readonly KV5Gait gait;
        readonly KV5Magazine magazine;
        readonly KV2Feedback feedback;
        readonly KV2Pose rest;
        readonly float[] liftAngle=new float[18];
        readonly Transform gun;
        readonly Vector3 restPosition;
        readonly Quaternion restRotation;
        float age,time,first,phase,pace,lastY,shotAge,guardTime,crouch;
        float exitEnergy,exitTime,landingWeight,shotFrame,returnEnergy;
        bool reversing,latePickup;
        float shieldDelay,stopPhase,strideRate;
        bool grounded,wasGrounded,chain,fromRun,jump,shot,empty,timedDraw;
        Quaternion lastLook;
        Vector2 sway;
        internal Motion State { get; private set; }
        internal float Frame { get; private set; }
        internal float Energy { get; private set; }
        bool Running=>State is Motion.Stride or Motion.Run;
        bool Shielding=>State==Motion.Guard || State==Motion.Lower;
        bool Moving=>grounded && pace>.32f;
        bool Upright=>Moving && h.IsSprinting && h.StudioUpright;
        // Eye height lags behind the end of a slide. Do not dip into crouch
        // walking while the controller is already back at full carry speed.
        bool Carry=>Moving && h.StudioUseCarry &&
            (h.StudioCrouch<.25f || (State==Motion.Slide || State==Motion.SlideToRun)
             && pace>(h.balance.持枪走跑蹲.x+h.balance.持枪走跑蹲.z)*.5f);
        public string Label=>State switch
        {
            Motion.Draw=>"拔枪", Motion.Step=>h.StudioCrouch>.35f?"蹲行":"持枪慢走",
            Motion.Stride=>"横枪移动", Motion.Run=>"横枪疾跑", Motion.Settle or Motion.StopRun=>"收步",
            Motion.Sprint=>"竖枪疾跑", Motion.Regrip=>"回握", Motion.Slide=>"滑铲",
            Motion.Stand=>h.StudioCrouch>.78f?"滑铲收势":"滑铲起身",
            Motion.SlideToRun=>"滑铲接跑",
            Motion.Air=>h.VerticalSpeed>0 ? chain?"滑铲起跳":"起跳" : "下落",
            Motion.Land=>"落地", Motion.Fire=>"开火",
            Motion.Reload=>empty?"空仓换弹":"常规换弹",
            Motion.Guard=>Frame>=28?"持盾":"举盾", Motion.Lower=>"收盾",
            Motion.Heal=>"急救", _=>h.StudioCrouch>.35f?"蹲下":"持枪"
        };

        public KV5Motion(Hunter owner,KV2Rig model)
        {
            h=owner;
            rig=model;
            Sample(Base,1);
            rest=new KV2Pose(rig);
            gun=rig.nodes[KV2Rig.Gun];
            restPosition=gun.localPosition;
            restRotation=gun.localRotation;
            for(int i=1;i<liftAngle.Length;i++)
            {
                rig.Sample(Shield,i);
                liftAngle[i]=Mathf.Max(liftAngle[i-1],Quaternion.Angle(restRotation,gun.localRotation));
            }
            Sample(Base,1);
            gait=new KV5Gait(rig,rest);
            blend=new KV5Blend(rig);
            magazine=new KV5Magazine(rig);
            feedback=new KV2Feedback(rig,true);
        }

        public void Reset(bool draw)
        {
            State=draw?Motion.Draw:Motion.Ready;
            timedDraw=draw && h.Equipping;
            first=1;
            time=phase=age=guardTime=Energy=exitEnergy=crouch=0;
            shotAge=exitTime=10;
            strideRate=StrideRate;
            jump=shot=chain=fromRun=empty=reversing=false;
            lastLook=h.eye.transform.rotation;
            sway=Vector2.zero;
            lastY=h.VerticalSpeed;
            grounded=wasGrounded=h.Grounded;
            rig.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            Sample(draw?Steps:Base,1);
            feedback.Reset();
            blend.Reset();
            magazine.Clear();
        }

        public void Jump()=>jump=true;
        public void Shot()
        {
            shot=true;
            shotFrame=h.magazine[h.slot]==0?199:shotAge>.27f?43:(h.fired&1)==0?70:84;
            feedback.Shot(h.fired);
        }
        public void Dispose()=>feedback.Dispose();

        void Sample(int clip,float f)
        {
            rig.Sample(clip,f);
            Frame=f;
        }
        static float Ease(float u)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(u));
        static float Loop(float f,float start,float period)=>f<start ? f : start+Mathf.Repeat(f-start,period);

        void Change(Motion next,float seconds,float start=1,bool rebound=false)
        {
            if(next==State)return;
            reversing=State==Motion.Lower && next==Motion.Guard;
            if(reversing)returnEnergy=Energy;
            if(Shielding && next is not (Motion.Guard or Motion.Lower))
            {
                exitEnergy=Energy;
                exitTime=0;
            }
            if(next==Motion.Air)chain=State==Motion.Slide || State==Motion.SlideToRun || State==Motion.Stand;
            if(next==Motion.Slide)fromRun=Running || State==Motion.SlideToRun;
            if(State==Motion.Reload)magazine.Cancel(Frame,empty);
            if(next==Motion.Guard)
            {
                shieldDelay=magazine.Remaining;
                // Once the support hand has seated the magazine it must leave
                // on the authored guard curve, free of any residual reload pose.
                if(shieldDelay>0)seconds=Mathf.Min(seconds,shieldDelay);
            }
            if(next==Motion.Reload)
            {
                empty=h.magazine[h.slot]==0;
                latePickup=blend.Loose;
                magazine.Clear();
            }
            magazine.PrepareBlend();
            blend.Begin(rig,seconds,rebound);
            State=next;
            time=phase=0;
            first=start;
        }

        void Guard()
        {
            if(State==Motion.Guard)return;
            if(State==Motion.Lower)
            {
                // The up and down curves have different timing. Find the matching
                // angle instead of using a linear fraction of the lowering clip.
                float degrees=Quaternion.Angle(restRotation,gun.localRotation);
                int k=2;
                while(k<liftAngle.Length-1 && liftAngle[k]<degrees)k++;
                float start=k-1+Mathf.InverseLerp(liftAngle[k-1],liftAngle[k],degrees);
                if(first>=Release && Frame<110 && degrees>80)
                    start=Mathf.Lerp(24,start,Mathf.InverseLerp(104,110,Frame));
                Change(Motion.Guard,first<Release?.066f:.108f,start);
                return;
            }
            bool raised=State==Motion.Sprint && Frame>=115 || State==Motion.Regrip && Frame<196 && first>=Return;
            Change(Motion.Guard,raised?.22f:State==Motion.Ready?.06f:blend.Loose?.22f:.16f,raised?10:1);
        }

        bool ReleaseShield()
        {
            if(State==Motion.Guard)
            {
                exitEnergy=Energy;
                if(Frame<13)Change(Motion.Lower,.054f,Frame);
                else
                {
                    // The opening and closing paths only coincide at the hold.
                    float f=Release+7*(1-Ease((Frame-13)/8));
                    Change(Motion.Lower,Frame>=28?.05f:.156f,f);
                }
                return true;
            }
            if(State!=Motion.Lower || h.Sliding)return false;
            if(first<Release)return Frame>1;
            if(Upright && Frame>=106 && Frame<114)
            {
                Change(Motion.Sprint,.27f,High);
                return true;
            }
            if((!grounded || Moving) && Frame>=Touch)return false;
            return Frame<Rest-.001f;
        }

        void Choose(bool landed)
        {
            if(h.Healing){Change(Motion.Heal,.18f);return;}
            if(h.ReloadFraction>=0){Change(Motion.Reload,blend.Loose?.195f:.092f);return;}
            if(h.guard){Guard();return;}
            if(shotAge<.213f)
            {
                float angle=Quaternion.Angle(restRotation,gun.localRotation);
                float recovery=Mathf.Lerp(.166f,.257f,Mathf.InverseLerp(35,92,angle));
                Change(Motion.Fire,blend.Loose?recovery:State==Motion.Ready || State==Motion.Step?.055f:.13f);
                return;
            }
            if(State==Motion.Fire && !h.Sliding && blend.InProgress(time))return;
            if(ReleaseShield())return;
            if(State==Motion.Draw && (timedDraw ? h.Equipping : time<.6f && !Moving && grounded))return;
            if(h.Sliding && grounded)
            {
                Change(Motion.Slide,blend.Loose?.24f:Running?.137f:.084f);
                return;
            }
            if(!grounded)
            {
                float enter=State==Motion.Slide?.125f:blend.Loose?.224f:Running?.217f:.063f;
                Change(Motion.Air,enter);
                return;
            }
            if(landed && age>.09f){Change(Motion.Land,blend.Loose?.176f:.058f);return;}
            if(State==Motion.Land && time<(Moving?.19f:.313f))return;
            if(State==Motion.Slide)
            {
                if(Upright)Change(Motion.Sprint,.231f,109);
                else Change(Carry ? Motion.SlideToRun : Motion.Stand,.134f);
                return;
            }
            if(State==Motion.Stand && !Moving && time<17/60f)return;
            if(State==Motion.SlideToRun && Carry && time<.30f)return;
            if(Upright)
            {
                if(State==Motion.Regrip)
                {
                    float start=first<High ? Frame : Mathf.Lerp(High,Raise,Mathf.InverseLerp(189,209,Frame));
                    Change(Motion.Sprint,.139f,start);
                }
                else Change(Motion.Sprint,Running?.211f:.123f,Running?108:Raise);
                return;
            }
            if(State==Motion.Sprint)
            {
                Change(Motion.Regrip,Frame<High?.069f:.15f,Frame<High?Frame:Return);
                return;
            }
            if(State==Motion.Regrip && (first<High?Frame>Raise:Frame<(Carry?201:Gripped)))return;
            if(Carry)
            {
                // Both horizontal loops have 36 beats. Changing speed mid-stride
                // should not replay the lift from the ready pose.
                if(Running && (State==Motion.Run)!=h.IsSprinting)
                {
                    float beat=Mathf.Repeat(Mathf.Max(0,first+phase-(State==Motion.Stride?StrideLoop:354)),Period);
                    Change(h.IsSprinting?Motion.Run:Motion.Stride,.16f,(h.IsSprinting?354:StrideLoop)+beat);
                    return;
                }
                bool join=State==Motion.SlideToRun;
                if(h.IsSprinting)Change(Motion.Run,join?.042f:State==Motion.Regrip?.18f:.119f,join?354:343);
                else if(State!=Motion.Stride)BeginStride(join);
                return;
            }
            if(State==Motion.Stride)
            {
                if(first+phase<StrideLoop || blend.InProgress(time))
                {
                    // A short tap releases the actual partial lift. Never visit a
                    // full carry pose just to get back to the resting position.
                    float angle=Quaternion.Angle(gun.localRotation,restRotation);
                    Change(Moving?Motion.Step:Motion.Ready,Recovery(angle),rebound:true);
                }
                else
                {
                    stopPhase=Mathf.Repeat(first+phase-StrideLoop,Period);
                    Change(Motion.Settle,.128f);
                }
                return;
            }
            if(State==Motion.Settle && time*60<Settled-StepOut)return;
            if(State==Motion.Run && Frame>=350){Change(Motion.StopRun,.127f);return;}
            if(State==Motion.StopRun && time<14/60f)return;
            Change(Moving ? Motion.Step : Motion.Ready,.141f);
        }

        // The complete neutral-to-carry sweep measures about 51 degrees.
        static float Recovery(float angle)=>Mathf.Lerp(.155f,.34f,Mathf.Sqrt(Mathf.Clamp01(angle/51)));

        void BeginStride(bool join)
        {
            // Resume the ongoing step if the player presses again while easing
            // out. Starting the lift at frame one would pull the pistol down.
            if(State==Motion.Settle || State==Motion.Ready && blend.Rebounding(time))
            {
                float beat=State==Motion.Settle?Mathf.Repeat(stopPhase+time*60*strideRate,Period):0;
                float angle=gait.AngleToStride(gun.localRotation,beat);
                Change(Motion.Stride,Recovery(angle),StrideLoop+beat,true);
            }
            else if(join)Change(Motion.Stride,.104f,StrideLoop);
            else Change(Motion.Stride,State==Motion.Ready?.070f:State==Motion.Regrip?.195f:.139f,StepIn);
            strideRate=StrideRate;
        }

        void MoveInAir(float f)
        {
            // Match the authored apex to the live vertical speed. A ledge fall
            // goes directly towards the descending section of the clip.
            float v=Mathf.Clamp(h.VerticalSpeed/Mathf.Max(.1f,h.JumpSpeed),-1,1);
            float flight=v>=0 ? 19*(1-v) : 19-19*v;
            if(chain)Sample(Base,Mathf.Min(804,763+flight+3*Ease(f/16)));
            else Sample(Base,575+flight);
        }

        void Act(float dt)
        {
            float f=time*60;
            float shieldFrame=0;
            magazine.Capture(rig,dt);
            Energy=0;
            switch(State)
            {
                case Motion.Draw:
                    Sample(Steps,timedDraw?1+36*h.StudioDraw:Mathf.Min(37,1+f));
                    break;
                case Motion.Heal:
                    float duration=Mathf.Max(.1f,h.balance.治疗时间);
                    float used=duration*h.HealFraction,remaining=duration-used;
                    Sample(Steps,remaining<.5f ? 381-72*remaining : 309+Mathf.Min(23,used*71));
                    break;
                case Motion.Guard:
                case Motion.Lower:
                    float lift=reversing ? f-3.3f*(1-Mathf.Exp(-f/3.3f)) : f;
                    float frame=Loop(first+Mathf.Max(0,lift-shieldDelay*60),31,72);
                    if(State==Motion.Lower)
                        frame=first<Release ? Mathf.Max(1,first-f+1.75f*(1-Mathf.Exp(-f/1.75f))) :
                            Mathf.Min(Rest,first+f);
                    Sample(Shield,frame);
                    shieldFrame=frame;
                    Energy=rig.Energy(frame);
                    if(State==Motion.Lower)Energy=Mathf.Min(exitEnergy,Energy);
                    if(reversing)Energy=Mathf.Lerp(returnEnergy,Energy,Ease(time/.103f));
                    break;
                case Motion.Reload:
                    float travel=(empty?96:72)*h.ReloadFraction;
                    // Leave time for a high, free hand to approach from the side.
                    // Catch up before the magazine leaves the field of view.
                    if(latePickup && travel<25)
                        travel*=Mathf.Lerp(.52f,1,Ease((travel-11)/14));
                    Sample(Base,(empty?227:104)+travel);
                    break;
                case Motion.Fire:
                    Sample(Base,shotFrame+Mathf.Min(12,shotAge*60));
                    break;
                case Motion.Step:
                    Sample(Steps,46+Mathf.Repeat(phase,48));
                    rest.Apply(rig,h.StudioCrouch*.41f);
                    break;
                case Motion.Stride:
                    Sample(Steps,Loop(first+phase,StrideLoop,Period));
                    break;
                case Motion.Settle:
                    Sample(Steps,Mathf.Min(Settled,StepOut+f));
                    break;
                case Motion.Run:
                    Sample(Base,Loop(first+phase,354,36));
                    break;
                case Motion.StopRun:
                    Sample(Base,Mathf.Min(476,462+f));
                    break;
                case Motion.Sprint:
                    Sample(Steps,Loop(first+phase,High,30));
                    break;
                case Motion.Regrip:
                    Sample(Steps,first<High ? Mathf.Max(Raise,first-f+1-Mathf.Exp(-f)) : Mathf.Min(Gripped,first+f));
                    break;
                case Motion.Slide:
                    float slide=Mathf.Clamp01(time/Mathf.Max(.05f,h.balance.滑铲时长));
                    Sample(Base,fromRun ? 727+35*slide : 485+50*slide);
                    break;
                case Motion.SlideToRun:
                    Sample(Steps,239+Mathf.Min(18,f));
                    break;
                case Motion.Stand:
                    Sample(Base,535+Mathf.Min(17,f));
                    break;
                case Motion.Air:
                    MoveInAir(f);
                    break;
                case Motion.Land:
                    Sample(Base,(chain?805:614)+Mathf.Min(f,20));
                    rest.Apply(rig,.62f*(1-landingWeight));
                    break;
                default:
                    Sample(Base,1+Mathf.Repeat(age*22,38));
                    break;
            }

            gait.Apply(State,Frame,h.IsSprinting,h.StudioCrouch,stopPhase+f*strideRate);

            // Fire and trigger travel start with the shot, even while returning
            // from another pose. Apply recoil after the
            // root crossfade so a shot in motion has the same mechanical stroke.
            gun.GetLocalPositionAndRotation(out var target,out var turn);
            var slideNode=rig.nodes[3];
            var trigger=rig.nodes[KV2Rig.Trigger];
            slideNode.GetLocalPositionAndRotation(out var slideP,out var slideQ);
            trigger.GetLocalPositionAndRotation(out var triggerP,out var triggerQ);
            if(State==Motion.Fire)gun.SetLocalPositionAndRotation(restPosition,restRotation);
            blend.Apply(rig,time+dt*(blend.Rebounding(time)?1:.65f));
            // The exit already starts at the live footfall. Only the arm guides
            // need a crossfade here, or the wrist loses momentum twice.
            if(State==Motion.Settle)gun.SetLocalPositionAndRotation(target,turn);
            if(State==Motion.Fire)
            {
                gun.GetLocalPositionAndRotation(out var p,out var q);
                gun.SetLocalPositionAndRotation(p+target-restPosition,q*Quaternion.Inverse(restRotation)*turn);
                slideNode.SetLocalPositionAndRotation(slideP,slideQ);
                trigger.SetLocalPositionAndRotation(triggerP,triggerQ);
            }
            if(!Shielding && exitTime<.18f)
            {
                shieldFrame=Release+60*exitTime;
                Energy=Mathf.Min(exitEnergy,rig.Energy(shieldFrame));
            }
            magazine.Restore();
            guardTime=Shielding || Energy>0 ? guardTime+dt : 0;
            Inertia(dt);
            blend.Record(dt);
            feedback.Tick(shotAge,h.magazine[h.slot],Energy,shieldFrame,guardTime);
        }

        void Inertia(float dt)
        {
            // Only move the foreground, never the scene or its aim ray.
            var look=h.eye.transform.rotation;
            var delta=(Quaternion.Inverse(lastLook)*look).eulerAngles;
            lastLook=look;
            var turn=new Vector2(Mathf.DeltaAngle(0,delta.y),-Mathf.DeltaAngle(0,delta.x));
            turn=Vector2.ClampMagnitude(turn*(.15f/Mathf.Max(.001f,dt)),28);
            sway=Vector2.Lerp(sway,turn,1-Mathf.Exp(-dt*15));
            crouch=Mathf.MoveTowards(crouch,h.Sliding || Shielding?0:h.StudioCrouch,dt*6);
            var offset=new Vector3(-.00032f*sway.x,-.00021f*sway.y-.013f*crouch,0);
            var tilt=Quaternion.Euler(.044f*sway.y,-.029f*sway.x,.038f*sway.x);
            rig.transform.SetLocalPositionAndRotation(offset,tilt);
        }

        public void Tick(float dt)
        {
            var velocity=h.LocalMoveVelocity;
            pace=Mathf.Sqrt(velocity.x*velocity.x+velocity.z*velocity.z);
            grounded=!jump && h.Grounded && !h.Rising;
            bool landed=grounded && !wasGrounded;
            if(landed)landingWeight=Mathf.Clamp01(-lastY/h.JumpSpeed);
            lastY=h.VerticalSpeed;
            wasGrounded=grounded;
            shotAge=shot?0:shotAge+dt;
            jump=shot=false;
            age+=dt;
            time+=dt;
            exitTime+=dt;
            var speed=h.balance.持枪走跑蹲;
            float reference=h.IsSprinting?speed.y:speed.x;
            float rate=Mathf.Clamp(pace/Mathf.Max(.1f,reference),.54f,1.17f);
            rate*=gait.Advance(dt,State,Frame,h.StudioCrouch);
            if(State==Motion.Stride)
            {
                // The entry is timed at 60 Hz. Keep the last moving rate on key
                // release, even if the controller reports zero speed instantly.
                if(Carry && !h.IsSprinting)strideRate=rate*StrideRate;
                float lead=Mathf.Min(dt*60,Mathf.Max(0,StrideLoop-first-phase));
                phase+=lead+(dt*60-lead)*strideRate;
            }
            else phase+=dt*60*rate;
            Choose(landed);
            Act(dt);
        }
    }
}
