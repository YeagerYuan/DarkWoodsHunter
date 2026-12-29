using System.Collections;
using UnityEngine;
namespace DarkWoods
{
    public partial class Hunter
    {
        internal DevDebugController dev;
        internal void DevPosition(Vector3 point,float yaw,bool align){
            RestoreFlight();vertical=0;flight=Vector3.zero;motor.enabled=false;
            falling=false;peak=point.y;nexusPush=carriedVelocity=Vector3.zero;
            transform.position=point;
            if(align){pitch=recoil=0;transform.rotation=Quaternion.Euler(0,yaw,0);eye.transform.localRotation=Quaternion.identity;}
            motor.enabled=true;Physics.SyncTransforms();
        }
        internal void DevFlight(bool active){RestoreFlight();vertical=0;motor.enabled=!active;}
    }
    public partial class Monster
    {
        int debugPulse=-1;
        internal IEnumerator DevWait(float duration){
            float until=AIClock+duration;while(AIClock<until)yield return null;
        }
        internal IEnumerator DevRun(IEnumerator routine){
            while(true){
                while(DevDebugController.FrozenAI || Time.timeScale<=0 || PauseGuardClock)yield return null;
                if(!routine.MoveNext())yield break;
                var value=routine.Current;
                if(value is IEnumerator nested)yield return DevRun(nested);else yield return value;
            }
        }
        int applied=-1,previousColor;
        void LateUpdate(){
            if(!liveData)return;
            int mode=DevDebugController.ColorLock;
            if(mode<0 && applied<0)return;
            if(applied<0)previousColor=polarity;
            if(applied==mode && polarity==mode && changing==(mode==2))return;
            polarity=mode<0?previousColor:mode;changing=mode==2;applied=mode;SetColor();
            var f=transform.Find("ImmuneField");if(f)f.gameObject.SetActive(false);
            if(Vulnerable && real>=0 && eyes[real]){
                Color tint=PolarLight;
                if(P15){P15.SetEye(real,true,tint);return;}
                if(mill){mill.SetEyes(real,tint);return;}
                CombatVfx.Emission(eyes[real].GetComponent<Renderer>(),tint,16);
                var lamp=eyes[real].GetComponentInChildren<Light>();if(lamp)lamp.color=tint;
            }
        }
        internal void DevPillar(int phase,int skill){
            if(!liveData || !Major || data.种类==Family.叹息之石)return;
            if(P15 && phase==data.阶段.Length)
            {
                PhaseIndex=Mathf.Max(0,phase-1);
                EnterFurnaceFinal();
                return;
            }
            if(P15Final && phase<0)
            {
                // 在炉顶预览大招时不重置跳台、播放进场对白或打开眼睛。
                if(!FurnacePlaying && health>0 && skill is 2 or 3)
                {
                    StopAllCoroutines();
                    RunAI(DevCorePulse(skill-2));
                }
                return;
            }
            if(skill==0 || skill==1){Shoot(skill==0?Shot.机械鼠:Shot.空中追踪,Mathf.Clamp(polarity,0,1),data.弹速,data.伤害);return;}
            CleanupSummons();
            StopAllCoroutines();
            foreach(var wave in GetComponentsInChildren<ResonanceWave>())Destroy(wave.gameObject);
            if(P15)ResetFurnace();
            else foreach(var eye in eyes)eye.SetActive(false);
            System.Array.Clear(opening,0,opening.Length);Vulnerable=Pulsing=threshold=false;debugPulse=-1;Glow(false,0);
            if(phase>=0 && HasStages){enteredPhase=-1;PhaseIndex=Mathf.Clamp(phase,0,data.阶段.Length-1);health=PhaseIndex==0?MaxLife:StageBase(PhaseIndex-1);threshold=false;}
            if(data.种类==Family.蜂王)RunAI(Queen());
            else RunAI(DevSequence(skill));
        }
        IEnumerator DevCorePulse(int color)
        {
            debugPulse=color;
            yield return FurnacePulse(data.炉顶大招预警,data.炉顶大招扩散速度);
            debugPulse=-1;
            cue=FinalObjective;
            yield return FinalPulses();
        }
        IEnumerator DevSequence(int skill){
            var p=data.阶段.Length==0?new Phase():data.阶段[Mathf.Min(PhaseIndex,data.阶段.Length-1)];
            if(skill==2 || skill==3){debugPulse=skill-2;yield return Pulse(false,0,p);debugPulse=-1;if(P15)yield return Open(p.暴露);}
            if(skill==4)yield return Open(p.暴露);
            yield return Pillar();
        }
    }
}
