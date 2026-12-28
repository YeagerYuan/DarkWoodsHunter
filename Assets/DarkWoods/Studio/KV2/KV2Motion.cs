using UnityEngine;
using Take = DarkWoods.Studio.KV2Rig.Take;
using Anchor = DarkWoods.Studio.KV2Rig.Anchor;

namespace DarkWoods.Studio
{
    // All transitions observe completed Hunter actions. Neither input, damage nor ammunition
    // is simulated here. Even a cancelled reload or a shot in flight uses the gameplay clock.
    internal sealed class KV2Motion : IStudioMotion
    {
        public enum Motion
        {
            Draw, Ready, Step, Run, StopRun, Sprint, Regrip, Slide, Stand, SlideToRun,
            Air, Land, Fire, Reload, Guard, Lower, Heal
        }
        internal Motion State { get; private set; }
        internal float Frame { get; private set; }
        internal float Energy { get; private set; }
        public string Label => State switch
        {
            Motion.Draw => "拔枪", Motion.Step => hunter.StudioCrouch>.35f?"蹲行":"持枪慢走",
            Motion.Run => hunter.IsSprinting?"抱枪疾跑":"抱枪移动", Motion.StopRun=>"收步",
            Motion.Sprint => "竖枪疾跑", Motion.Regrip=>"回握", Motion.Slide=>"滑铲",
            Motion.Stand => hunter.StudioCrouch>.85f?"滑铲收势":"滑铲起身", Motion.SlideToRun => "滑铲接跑",
            Motion.Air=>hunter.VerticalSpeed>0?"起跳":"下落", Motion.Land => "落地",
            Motion.Fire => "开火", Motion.Reload => "换弹", Motion.Guard => Frame>=28?"持盾":"举盾",
            Motion.Lower => "收盾", Motion.Heal=>"急救", _ => hunter.StudioCrouch>.35f?"蹲下":"持枪"
        };

        readonly Hunter hunter;
        readonly KV2Rig rig;
        readonly AnimationClip reloadClip;
        public float ReloadTime(bool empty) => reloadClip.length;
        readonly KV2Pose[] anchors = new KV2Pose[9];
        readonly KV2Pose previous;
        readonly KV2AirMotion air;
        readonly KV2Contact contact;
        readonly KV2Feedback feedback;
        float age, elapsed, fade, first, shotAge, speed, landWeight, guardTime;
        float returnLength, phase, crouchAmount, previousY, releasedEnergy, sprintRelease, handStart;
        bool grounded, wasGrounded, fromSprint, jump, shot, resumeRun, regripInAir, shieldBlend;
        Vector2 sway;
        Vector3 stride, strideVelocity;
        Quaternion lastLook;
        const float Settle = .22f;
        // Blender 07. The first 13 frames can still retrace an incomplete lift.
        const float GuardRaised=14, Release=103, Gripped=122, Rest=135;
        bool Moving => speed > .32f && grounded;
        bool Sprint => Moving && hunter.IsSprinting && hunter.StudioUpright;
        bool Running => Moving && hunter.StudioCrouch < .25f && hunter.StudioUseCarry;
        bool PartialSlide => State==Motion.Slide && fromSprint && Frame<229;
        bool Braced => State==Motion.Guard || State==Motion.Lower;
        bool Planted => State==Motion.Run || State==Motion.Land && resumeRun;

        public KV2Motion(Hunter h,KV2Rig model)
        {
            hunter=h;
            rig=model;
            reloadClip=rig.clips[(int)Take.Reload];
            for(int i=1;i<anchors.Length;++i)
            {
                rig.Sample(Take.Poses,i);
                anchors[i]=new KV2Pose(rig);
            }
            contact=new KV2Contact(rig);
            air=new KV2AirMotion(rig,anchors);
            Apply(Anchor.Ready);
            previous=new KV2Pose(rig);
            feedback=new KV2Feedback(rig);
        }

        public void Reset(bool draw)
        {
            Apply(Anchor.Ready);
            State=draw ? Motion.Draw : Motion.Ready;
            Frame=first=1;
            age=elapsed=fade=Energy=guardTime=phase=landWeight=crouchAmount=0;
            handStart=0;
            shotAge=10;
            previousY=hunter.VerticalSpeed;
            grounded=wasGrounded=hunter.Grounded;
            fromSprint=jump=shot=resumeRun=regripInAir=shieldBlend=false;
            sway=Vector2.zero;
            lastLook=hunter.eye.transform.rotation;
            rig.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            if(draw)rig.Sample(Take.Draw,1);
            air.Reset();
            feedback.Reset();
            contact.Reset();
        }

        public void Jump() { jump=true; air.Jump(); }
        public void Shot() { shot=true; feedback.Shot(hunter.fired); }
        public void Dispose()=>feedback.Dispose();

        static float Ease(float t) => Mathf.SmoothStep(0,1,Mathf.Clamp01(t));
        static float Loop(float f,float start,float period) =>
            f<start ? f : start+Mathf.Repeat(f-start,period);

        void Apply(Anchor key,float weight=1)
        {
            anchors[(int)key].Apply(rig,weight);
        }

        void Sample(Take take,float f)
        {
            Frame=f;
            rig.Sample(take,f);
        }

        Pose Gun()
        {
            rig.nodes[KV2Rig.Gun].GetLocalPositionAndRotation(out var position,out var rotation);
            return new Pose(position,rotation);
        }

        // A new action inherits the actual previous pose, including incomplete blends.
        // Only the weapon root gets a velocity correction. Both grips stay in gun space.
        void Change(Motion next,float blend,float start=1)
        {
            if(State==next)return;
            if(next==Motion.Step)stride=strideVelocity=Vector3.zero;
            if(next==Motion.Air)
            {
                bool carried=Planted || State==Motion.Sprint || State==Motion.Slide ||
                    State==Motion.SlideToRun || State==Motion.Stand || State==Motion.StopRun ||
                    State==Motion.Regrip && first>=210;
                air.BeginFlight(carried);
                blend=carried?.272f:.181f;
            }
            if(next==Motion.Land)resumeRun=Running;
            if(next==Motion.Slide)fromSprint=contact.SupportReleased && (State==Motion.Sprint || State==Motion.Regrip);
            handStart=0;
            if(Braced && (next==Motion.Fire || next==Motion.Reload) && contact.SupportReleased)
            {
                if(Frame<GuardRaised)handStart=Frame;
                else if(State==Motion.Guard)handStart=107;
                else if(Frame<Gripped)handStart=Mathf.Max(107,Frame);
            }
            shieldBlend=Braced || next==Motion.Guard;
            previous.Save(rig);
            air.BeginArc(blend);
            State=next;
            elapsed=0;
            first=start;
            fade=blend;
        }

        void Regrip()
        {
            regripInAir=!grounded;
            if(PartialSlide)
            {
                // Keep travelling down the same hand path if jump interrupts the vertical slide.
                returnLength=(229-Frame)/(regripInAir?60:90);
                Change(Motion.Regrip,Mathf.Min(returnLength,.10f),Frame);
            }
            else if(Frame<24)
            {
                returnLength=Mathf.Max(.04f,(Frame-1)/(regripInAir?60:90));
                Change(Motion.Regrip,.065f,Frame);
            }
            else
            {
                returnLength=regripInAir?.25f:.39f;
                Change(Motion.Regrip,.15f,84);
            }
        }

        void RaiseShield()
        {
            if(State==Motion.Guard)return;
            if(State==Motion.Lower)
            {
                // Reversing a release while the gun is high must not route through ready.
                float start=first<Release?Mathf.Max(1,Frame-2):Mathf.Lerp(19,1,Mathf.InverseLerp(105,119,Frame));
                Change(Motion.Guard,start>6 ? .143f : .107f,start);
                return;
            }
            bool raised=State==Motion.Sprint || PartialSlide;
            float blend=State==Motion.Reload?.203f:raised?.165f:.107f;
            Change(Motion.Guard,blend,raised?11:1);
        }

        bool LowerShield()
        {
            if(State==Motion.Guard)
            {
                releasedEnergy=Energy;
                if(Frame<GuardRaised)Change(Motion.Lower,.064f,Frame);
                else
                {
                    // A cancelled lift joins the point where the elbow is already drawn in.
                    float start=Release+3*(1-Ease((Frame-GuardRaised)/6));
                    Change(Motion.Lower,Frame>=28 ? .067f : .142f,start);
                }
                return true;
            }
            if(State!=Motion.Lower || hunter.Sliding)return false;
            if(first<Release)return Frame>1;
            if(!grounded)return Frame<Gripped;
            if(Sprint && Frame>=108 && Frame<116)
            {
                // Both poses are one-handed. Bring the free hand down into its swing
                // and finish the remaining shield fade without dipping the muzzle.
                sprintRelease=first+elapsed*60;
                Change(Motion.Sprint,.25f,28);
                return true;
            }
            if(Running && Frame>=Gripped)
            {
                // As soon as the palm locks, carry the gun into the stride.
                Change(Motion.Run,.278f,6);
                return true;
            }
            // Avoid holding the last pose an extra tick when 120 Hz sums to 134.99998.
            float frame=first+elapsed*60;
            return frame<Rest && !Mathf.Approximately(frame,Rest);
        }

        void Choose(bool landed)
        {
            if(hunter.Healing){ Change(Motion.Heal,.17f); return; }
            if(hunter.ReloadFraction>=0){ Change(Motion.Reload,Braced ? .22f : .138f); return; }
            if(hunter.guard){ RaiseShield();return; }
            if(shotAge<.216f)
            {
                float blend=(State==Motion.Reload || Braced) ? .173f : State==Motion.Sprint ? .135f : .088f;
                Change(Motion.Fire,blend);
                return;
            }
            if(LowerShield())return;
            if(State==Motion.Draw && (hunter.Equipping || elapsed<.59f && grounded && !Moving))return;
            if(hunter.Sliding && grounded)
            {
                Change(Motion.Slide,State==Motion.Sprint?.162f:.121f);
                return;
            }
            if(PartialSlide || State==Motion.Sprint && !Sprint)
            {
                Regrip();
                return;
            }
            if(State==Motion.Regrip && elapsed<returnLength && !landed)return;
            if(!grounded){ Change(Motion.Air,0);return; }
            if(landed && age>.08f){ Change(Motion.Land,Settle);return; }
            if(State==Motion.Land && elapsed<Settle)return;
            if(State==Motion.Slide)
            {
                Change(Running ? Motion.SlideToRun : Motion.Stand,.083f);
                return;
            }
            if(State==Motion.Stand && !Running && !Sprint && elapsed<32f/60f)return;
            if(State==Motion.SlideToRun && Running && elapsed<.25f)return;
            if(Sprint){ Change(Motion.Sprint,.142f);return; }
            if(Running)
            {
                bool join=State==Motion.SlideToRun || State==Motion.Land && resumeRun;
                Change(Motion.Run,join?.055f:.137f,join?43:1);
                return;
            }
            if(State==Motion.Run && (Frame>=24 || elapsed>.17f)){Change(Motion.StopRun,.159f,97);return;}
            if(State==Motion.StopRun && elapsed<23f/60f)return;
            Change(Moving?Motion.Step:Motion.Ready,.147f);
        }

        float PrepareReturn()
        {
            // Use the same palm arc as F107–124 on an interruption. The right hand
            // stays on the gameplay clock. Reload branches off with the palm open.
            if(handStart==0)return 0;
            bool reload=State==Motion.Reload;
            float t=elapsed/(reload ? .226f : .211f);
            if(t>=1)return 0;
            bool early=handStart<GuardRaised;
            float end=early ? (reload ? 7 : 1) : (reload ? Mathf.Max(handStart,115) : 124);
            contact.SampleReturn(rig,Mathf.Lerp(handStart,end,reload?Ease(t):t));
            return Ease(t/.29f)*Ease((1-t)/(reload ? .5f : .13f));
        }

        void Walk(float dt)
        {
            // A small weight shift per side, with one dip and recovery per footfall.
            float side = hunter.GroundStepCycle * Mathf.PI;
            float beat = 2f * side;
            float dip = .8f * Mathf.Cos(beat) + .2f * Mathf.Cos(2f * beat);
            var step = new Vector3(Mathf.Cos(side - .42f), dip, Mathf.Sin(beat - .28f));
            float crouch = hunter.StudioCrouch;
            // Smooth the change in step length when crouching without delaying the player.
            if(dt > 0)
                stride = Vector3.SmoothDamp(stride, step * Mathf.Lerp(1f, .53f, crouch),
                    ref strideVelocity, .07f, Mathf.Infinity, dt);

            // Keep the stock near the ready pose on short taps and direction changes.
            Apply(Anchor.StepL);
            Apply(Anchor.StepR, .5f - .1f * stride.x);
            Apply(Anchor.Ready, Mathf.Lerp(.6f, .76f, crouch));

            // Move the gun and both grips together, before the normal action blend.
            var gun = rig.nodes[KV2Rig.Gun];
            gun.GetLocalPositionAndRotation(out var position, out var rotation);
            position.y -= .0038f * stride.y;
            position.z += .0022f * stride.z;
            float pitch = .23f * stride.y + .09f * stride.z;
            gun.SetLocalPositionAndRotation(position, Quaternion.AngleAxis(pitch, Vector3.right) * rotation);
        }

        void Animate(float dt)
        {
            float f=elapsed*60;
            float returning=PrepareReturn();
            Energy=0;
            switch(State)
            {
                case Motion.Guard:
                case Motion.Lower:
                    float frame=Loop(first+f,31,72);
                    if(State==Motion.Lower)
                    {
                        float reverse=f*Mathf.Lerp(1,.78f,Ease((first-5)/6));
                        frame=first<Release ? Mathf.Max(1,first-reverse+2-2*Mathf.Exp(-reverse/2)) :
                            Mathf.Min(Rest,first+f);
                    }
                    Sample(Take.Guard,frame);
                    Energy=rig.Energy(frame);
                    if(State==Motion.Lower)Energy=Mathf.Min(releasedEnergy,Energy);
                    break;
                case Motion.Draw:
                    Sample(Take.Draw,hunter.Equipping ? 1+35*hunter.StudioDraw : Mathf.Min(36,1+f));
                    break;
                case Motion.Reload:
                    Sample(Take.Reload,1+reloadClip.length*reloadClip.frameRate*hunter.ReloadFraction);
                    break;
                case Motion.Sprint:
                    Sample(Take.Tactical,Loop(first+phase,24,30));
                    break;
                case Motion.Regrip:
                    if(first>=210)Sample(Take.Slide,Mathf.Min(229,first+f*(regripInAir?1:1.5f)));
                    else if(first<24)
                    {
                        float reverse=Mathf.Max(0,f-1+Mathf.Exp(-f))*(regripInAir?1:1.5f);
                        Sample(Take.Tactical,Mathf.Max(1,first-reverse));
                    }
                    else Sample(Take.Tactical,Mathf.Min(114,84+f*(regripInAir?1.2f:1.08f)));
                    break;
                case Motion.Run: Sample(Take.Run,Loop(first+phase,25,36)); break;
                case Motion.StopRun: Sample(Take.Run,Mathf.Min(120,97+f)); break;
                case Motion.Slide:
                    Sample(Take.Slide,Loop((fromSprint?210:61)+f,fromSprint?234:78,12));
                    break;
                case Motion.SlideToRun: Sample(Take.Slide,Mathf.Min(115,100+f)); break;
                case Motion.Stand: Sample(Take.Slide,Mathf.Min(288,256+f)); break;
                case Motion.Air:
                    air.Flight();
                    Frame=22;
                    break;
                case Motion.Land:
                    if(resumeRun)Sample(Take.Run,43+(elapsed-Settle)*60);
                    else
                    {
                        Apply(Anchor.Ready);
                        Apply(Anchor.Land,.45f*landWeight*(1-Ease(elapsed/Settle)));
                        Frame=23;
                    }
                    break;
                case Motion.Step:
                    Walk(dt);
                    Frame=3;
                    break;
                default:
                    Apply(Anchor.Ready);
                    if(State==Motion.Fire)Apply(Anchor.Fire,Ease((.216f-shotAge)/.08f));
                    else Apply(Anchor.Breathe,.5f-.5f*Mathf.Cos(age*1.88f));
                    Frame=1;
                    break;
            }
            float kick=Ease(shotAge/.021f)*(1-Ease((shotAge-.019f)/.107f));
            if(State==Motion.Fire)Apply(Anchor.Kick,kick);
            var target=Gun();
            if(elapsed<fade)previous.Apply(rig,1-Ease(elapsed/fade));
            if(returning>0)contact.BlendReturn(returning);
            if(shieldBlend && (elapsed<fade || returning>0))contact.AlignSupport();
            air.FinishArc(dt,target);
            contact.Trigger(dt,State==Motion.Fire && shotAge<.148f?1:0,kick);
            contact.ClearStock();
        }

        void Inertia(float dt)
        {
            // Read the eye after input and recoil. Never feed the view model back into aim.
            Quaternion look=hunter.eye.transform.rotation;
            Vector3 turn=(Quaternion.Inverse(lastLook)*look).eulerAngles;
            lastLook=look;
            Vector2 delta=new Vector2(Mathf.DeltaAngle(0,turn.y),-Mathf.DeltaAngle(0,turn.x));
            Vector2 target=Vector2.ClampMagnitude(delta*(.185f/Mathf.Max(.001f,dt)),30);
            sway=Vector2.Lerp(sway,target,1-Mathf.Exp(-dt*14));
            var offset=new Vector3(-sway.x*.00035f,-sway.y*.00028f,0);
            var angles=new Vector3(.05f*sway.y,-.034f*sway.x,.045f*sway.x);
            air.Inertia(dt,ref offset,ref angles);
            bool high=State==Motion.Guard || State==Motion.Lower && Frame>=Release && Frame<Gripped;
            crouchAmount=Mathf.MoveTowards(crouchAmount,hunter.Sliding||high?0:hunter.StudioCrouch,dt*6);
            offset.y-=.013f*crouchAmount;
            rig.transform.SetLocalPositionAndRotation(offset,Quaternion.Euler(angles));
        }

        public void Tick(float dt)
        {
            var local=hunter.LocalMoveVelocity;
            speed=Mathf.Sqrt(local.x*local.x+local.z*local.z);
            grounded=!jump && hunter.Grounded && !hunter.Rising;
            bool landed=grounded && !wasGrounded;
            if(landed)
            {
                landWeight=Mathf.Clamp01(-previousY/10);
                air.Land(landWeight);
            }
            previousY=hunter.VerticalSpeed;
            wasGrounded=grounded;
            shotAge=shot?0:shotAge+dt;
            jump=shot=false;
            age+=dt;
            elapsed+=dt;
            air.Advance(grounded?0:hunter.VerticalSpeed,hunter.JumpSpeed,dt);
            var prior=State;
            Choose(landed);
            if(prior!=State)phase=0;
            else
            {
                float speedRef=hunter.IsSprinting?hunter.balance.持枪走跑蹲.y:hunter.balance.持枪走跑蹲.x;
                float rate=Mathf.Clamp(speed/Mathf.Max(.1f,speedRef),.62f,1.15f);
                phase+=dt*60*rate*(hunter.IsSprinting?1f:.84f);
            }
            Animate(dt);
            float shieldFrame=Frame;
            if(State==Motion.Sprint && first>=24 && elapsed<.16f)
            {
                shieldFrame=sprintRelease+elapsed*60;
                Energy=Mathf.Min(releasedEnergy,rig.Energy(shieldFrame));
            }
            guardTime=Braced || Energy>0 ? guardTime+dt:0;
            Inertia(dt);
            bool detached=State==Motion.Reload && Frame>=29 && Frame<74;
            feedback.Tick(shotAge,detached?-1:hunter.magazine[hunter.slot],Energy,shieldFrame,guardTime);
        }
    }
}
