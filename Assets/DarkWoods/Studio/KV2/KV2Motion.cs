using UnityEngine;
using Take = DarkWoods.Studio.KV2Rig.Take;
using Anchor = DarkWoods.Studio.KV2Rig.Anchor;

namespace DarkWoods.Studio
{
    // All transitions observe completed Hunter actions. Neither input, damage nor ammunition
    // is simulated here. Even a cancelled reload or a shot in flight uses the gameplay clock.
    internal sealed class KV2Motion
    {
        public enum Motion
        {
            Draw, Ready, Step, Run, StopRun, Sprint, Regrip, Slide, Stand, SlideToRun,
            Air, Land, Fire, Reload, Guard, Lower, Heal
        }
        internal Motion State { get; private set; }
        internal float Frame { get; private set; }
        internal float Energy { get; private set; }
        internal string Label => State switch
        {
            Motion.Draw => "拔枪", Motion.Step => hunter.StudioCrouch>.35f?"蹲行":"移动",
            Motion.Run => hunter.IsSprinting?"抱枪疾跑":"抱枪移动", Motion.StopRun=>"收步",
            Motion.Sprint => "竖枪疾跑", Motion.Regrip=>"回握", Motion.Slide=>"滑铲",
            Motion.Stand => hunter.StudioCrouch>.85f?"滑铲收势":"滑铲起身", Motion.SlideToRun => "滑铲接跑",
            Motion.Air=>hunter.VerticalSpeed>0?"起跳":"下落", Motion.Land => "落地",
            Motion.Fire => "开火", Motion.Reload => "换弹", Motion.Guard => Frame>=28?"持盾":"举盾",
            Motion.Lower => "收盾", Motion.Heal=>"急救", _ => hunter.StudioCrouch>.35f?"蹲下":"持枪"
        };

        readonly Hunter hunter;
        readonly KV2Rig rig;
        readonly KV2Pose[] anchors = new KV2Pose[9];
        readonly KV2Pose previous;
        readonly KV2AirMotion air;
        readonly KV2Contact contact;
        readonly KV2Feedback feedback;
        float age, elapsed, fade, first, step, shotAge, speed, landWeight, guardTime;
        float returnLength, phase, crouchAmount, previousY, releasedEnergy;
        bool grounded, wasGrounded, fromSprint, jump, shot, resumeRun, regripInAir;
        Vector2 sway;
        Quaternion lastLook;
        const float Settle = .22f;
        bool Moving => speed > .32f && grounded;
        bool Sprint => Moving && hunter.IsSprinting && hunter.StudioUpright;
        bool Running => Moving && hunter.StudioCrouch < .25f &&
            (hunter.StudioUpright ? !hunter.IsSprinting : hunter.IsSprinting);
        bool PartialSlide => State==Motion.Slide && fromSprint && Frame<229;
        bool Braced => State==Motion.Guard || State==Motion.Lower;
        bool Planted => State==Motion.Run || State==Motion.Land && resumeRun;

        public KV2Motion(Hunter h,KV2Rig model)
        {
            hunter=h;
            rig=model;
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
            age=elapsed=fade=step=Energy=guardTime=phase=landWeight=crouchAmount=0;
            shotAge=10;
            previousY=hunter.VerticalSpeed;
            grounded=wasGrounded=hunter.Grounded;
            fromSprint=jump=shot=resumeRun=regripInAir=false;
            sway=Vector2.zero;
            lastLook=hunter.eye.transform.rotation;
            rig.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            if(draw)rig.Sample(Take.Draw,1);
            air.Reset();
            feedback.Reset(hunter.slot);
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

        void Choose(bool landed)
        {
            if(hunter.Healing){ Change(Motion.Heal,.17f); return; }
            if(hunter.ReloadFraction>=0){ Change(Motion.Reload,.138f); return; }
            if(hunter.guard)
            {
                if(State!=Motion.Guard)
                {
                    bool raised=State==Motion.Sprint || PartialSlide;
                    float blend=State==Motion.Reload?.203f:raised?.165f:.107f;
                    Change(Motion.Guard,blend,raised?11:1);
                }
                return;
            }
            if(shotAge<.216f)
            {
                Change(Motion.Fire,State==Motion.Reload?.173f:Braced || State==Motion.Sprint?.135f:.088f);
                return;
            }
            if(State==Motion.Guard)
            {
                // Early releases retrace the lift. Once deployed, let the authored return
                // close the fist, power down the cells and place the hand back on the rail.
                releasedEnergy=Energy;
                if(Frame<20) Change(Motion.Lower,.048f,Frame);
                else Change(Motion.Lower,Frame>=27?.098f:.122f,103);
                return;
            }
            if(State==Motion.Lower && elapsed<(first<20?(first+1)/60f:32f/60f) && !hunter.Sliding && grounded)return;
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

        void Animate(float dt)
        {
            float f=elapsed*60;
            Energy=0;
            switch(State)
            {
                case Motion.Guard:
                case Motion.Lower:
                    float frame=State==Motion.Guard ? Loop(first+f,31,72) :
                        first<20?Mathf.Max(1,first-f+2-2*Mathf.Exp(-f/2)):Mathf.Min(135,103+f);
                    Sample(Take.Guard,frame);
                    Energy=rig.Energy(frame);
                    if(State==Motion.Lower)Energy=Mathf.Min(releasedEnergy,Energy);
                    break;
                case Motion.Draw:
                    Sample(Take.Draw,hunter.Equipping ? 1+35*hunter.StudioDraw : Mathf.Min(36,1+f));
                    break;
                case Motion.Reload:
                    Sample(Take.Reload,1+113*hunter.ReloadFraction);
                    break;
                case Motion.Sprint:
                    Sample(Take.Tactical,Loop(1+phase,24,30));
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
                    Apply(Anchor.StepL);
                    Apply(Anchor.StepR,.5f-.5f*Mathf.Cos(step));
                    Apply(Anchor.Ready,.41f*hunter.StudioCrouch);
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
            crouchAmount=Mathf.MoveTowards(crouchAmount,hunter.Sliding||Braced?0:hunter.StudioCrouch,dt*6);
            offset.y-=.013f*crouchAmount;
            if(hunter.Healing)
            {
                float u=Ease(Mathf.Min(hunter.HealFraction,1-hunter.HealFraction)*9);
                offset.y-=.49f*u;
                angles+=new Vector3(15,5,-8)*u;
            }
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
            step+=speed*dt*3.55f;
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
            guardTime=Braced?guardTime+dt:0;
            Animate(dt);
            Inertia(dt);
            bool detached=State==Motion.Reload && Frame>=29 && Frame<74;
            feedback.Tick(shotAge,detached?-1:hunter.magazine[hunter.slot],Energy,Frame,guardTime);
        }
    }
}
