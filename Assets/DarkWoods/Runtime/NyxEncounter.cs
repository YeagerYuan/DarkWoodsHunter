using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DarkWoods
{
    [DisallowMultipleComponent, AddComponentMenu("黑暗森林/修普诺斯塔/尼克斯")]
    public sealed partial class NyxEncounter : MonoBehaviour
    {
        public const string ScenePath = "Assets/DarkWoods/Game/Scenes/修普诺斯塔.unity";
        const float DormantSeconds=3f;
        [Header("每阶段独立血量 · 红蓝锁环用同色武器击破")]
        [Min(1)] public float 每阶段核心生命 = 520, 单环耐久 = 95, 蓄能眼耐久 = 80;
        [Min(2)] public float 核心暴露秒数 = 7.5f;
        [Range(.15f,.9f)] public float 反射体力比例 = .6f;
        [Range(.5f,2)] public float 预警时间倍率 = 1f;
        [Range(.1f,3)] public float 伤害倍率 = 1f;
        [Tooltip("Sonny 接管后的巡游和招式速度，保留完整核心暴露时间。")]
        [Range(1,1.5f)] public float 第四阶段节奏倍率 = 1.2f;
        [Header("颈甲、躯干、锁环与尾尖按从头到尾的顺序排列")]
        public Transform 头, 下颚;
        public Transform[] 脊节;
        public enum Move { 苏醒, 巡游, 霰射, 扑咬, 抽尾, 回声, 潮汐, 露核, 蜕甲, 沉眠 }
        public Move Action { get; private set; }
        public int Phase { get; private set; }
        public float Life { get; private set; }
        int CombatPhase => Phase == 4 ? 3 : Phase;
        public bool Cleared => Action == Move.沉眠 && resolved;
        public float Progress => Mathf.Clamp01(elapsed / Mathf.Max(.01f,duration));
        public float Shield => (locks[0]/单环耐久 + locks[1]/单环耐久 + (echo ? 1 : 0)) / (Phase==1 ? 2 : 3);
        public string Title => Phase==4 ? "Sonny" : "尼克斯";
        public string Epithet => Phase==4 ? "为了你的全部幸福" : "名为人类之梦的守护者";
        static string Hue(int i) => i==0 ? "红" : "蓝";
        static string Key(int i) => i==0 ? "红枪 1" : "蓝枪 2";
        public string Hint
        {
            get
            {
                switch(Action)
                {
                    case Move.苏醒: return "同色击破蛇身锁环　△ 红枪 1　◇ 蓝枪 2";
                    case Move.霰射: return "白弹齐射　·　面向蛇首举盾，或横移避让";
                    case Move.扑咬: return "扑咬穿盾　·　横移离开橙色走廊";
                    case Move.抽尾: return "尾击震波　·　跃过地面的金环";
                    case Move.回声: return !echo ? "回声已碎　·　继续击破锁环" : resolved ? "回声未破　·　留足体力再试" :
                        Hue(signal)+"盾反射（体力≥"+Mathf.RoundToInt(反射体力比例*100)+"%）或"+Key(signal)+"打断亮眼";
                    case Move.潮汐: return "双重过载　·　进白色通道，准备换边";
                    case Move.露核: return "射击张开的咽喉　·　"+Key(signal)+"  "+Mathf.CeilToInt(Mathf.Max(0,duration-elapsed))+" 秒";
                    case Move.蜕甲: return Phase==1 ? "用同色盾反射回声或击破亮眼" : "注意连击与换色";
                    case Move.沉眠: return Phase==4 ? "Sonny 已离线" : "封存解除　·　尼克斯已离线";
                }
                if(locks[0]+locks[1]<=0) return "准备回声反射　·　松开护盾恢复体力";
                return locks[0]>0 && locks[1]>0 ? "击破两枚锁环　△ 红枪 1　◇ 蓝枪 2" :
                    "剩余锁环　·　"+Key(locks[0]>0?0:1);
            }
        }
        Hunter hero;
        float elapsed,duration,clock,impact,eyeLife,counterAt;
        int signal, patternIndex, volley, cycle;
        bool echo, resolved, dead, saved, waveHit, firstBite, pending;
        int coreColor;
        readonly float[] locks = new float[2];
        Vector3 aim,source,laneOrigin,laneDirection;
        readonly List<EnemyBolt> shots = new();
        static readonly Move[][] Patterns =
        {
            new[]{Move.霰射,Move.扑咬,Move.抽尾},
            new[]{Move.抽尾,Move.回声,Move.扑咬,Move.霰射},
            new[]{Move.潮汐,Move.回声,Move.抽尾,Move.扑咬,Move.霰射}
        };
        void Start()
        {
            hero=Hunter.Current;
            if(!hero || !头 || 脊节==null || 脊节.Length!=24){enabled=false;Debug.LogError("尼克斯的头或脊节绑定不完整",this);return;}
            hero.eye.backgroundColor=new Color(.45f,.55f,.61f);
            var lens=hero.eye.GetUniversalAdditionalCameraData();
            lens.renderPostProcessing=true;
            lens.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            lens.antialiasingQuality=AntialiasingQuality.High;
            BuildRig();
            ResetBattle();
        }
        void ResetBattle()
        {
            ClearShots();clock=0;
            ResetPose();
            Wake(Phase==4 ? 4 : 1);
        }
        public void TakeOver()
        {
            if(!Cleared || Phase!=3 || !hero || hero.health<=0)return;
            // Capture once at the handoff. A failed attempt must never overwrite this snapshot.
            hero.SaveSupplies();
            saved=true;
            Wake(4);
        }
        void Wake(int phase)
        {
            cycle=0;counterAt=0;
            PhaseStart(phase);
            Enter(Move.苏醒,phase==4?2.5f:4.5f);
        }
        void PhaseStart(int next)
        {
            Phase=next;Life=每阶段核心生命;
            locks[0]=locks[1]=单环耐久;
            echo=Phase>1;patternIndex=0;pending=false;firstBite=Phase==1;
            Enter(Move.巡游,Phase==1?3.3f:2.1f);
        }
        void Enter(Move move,float seconds)
        {
            Action=move;elapsed=0;duration=seconds;volley=0;resolved=false;waveHit=false;
            HideMarks();
            if(move==Move.露核 || move==Move.蜕甲 || move==Move.沉眠)
            {
                ClearShots();
                hero.Sound(move==Move.露核?"S_ShieldResonance":"S_FieldOverload",move==Move.沉眠?.64f:1f);
                CombatVfx.Burst(Throat,move==Move.露核?Effects.Polar(signal):Gold,38,.25f);
            }
            Paint();
        }
        void ChooseAttack()
        {
            var sequence=Patterns[CombatPhase-1];
            Move next;
            do next=sequence[patternIndex++%sequence.Length];while(next==Move.回声&&!echo);
            if(echo && patternIndex>1 && locks[0]+locks[1]<=0)next=Move.回声;
            if(firstBite && pending)next=Move.扑咬;
            BeginAttack(next);
        }
        void BeginAttack(Move next)
        {
            float warn=预警时间倍率*(CombatPhase==3?.91f:1);
            signal=(cycle++ + CombatPhase)%2;
            aim=hero.transform.position;aim.y=.06f;
            switch(next)
            {
                case Move.扑咬:
                    firstBite=false;
                    laneOrigin=头.position;laneOrigin.y=aim.y;
                    laneDirection=(aim-laneOrigin).normalized;
                    if(laneDirection.sqrMagnitude<.1f)laneDirection=Vector3.back;
                    impact=1.75f*warn;
                    Enter(next,impact+1.55f);
                    break;
                case Move.回声:
                    eyeLife=蓄能眼耐久;impact=2.9f*warn;Enter(next,impact+.95f);break;
                case Move.潮汐:
                    laneDirection=frame*Vector3.right;
                    impact=2.05f*warn;Enter(next,impact*2+.7f);break;
                case Move.抽尾:
                    impact=1.62f*warn;Enter(next,impact+3.5f);break;
                default: impact=1.25f*warn;Enter(next,impact+1.7f);break;
            }
            hero.Sound("S_PillarAlarm",.8f+CombatPhase*.09f);
        }
        void CheckOpen(int color)
        {
            if(!echo && locks[0]+locks[1]<=0)
            {
                coreColor=color;pending=true;
                // Keep an announced lunge intact even if the last ring breaks mid-windup.
                if(Action==Move.扑咬 || (firstBite && Action==Move.霰射)){Paint();return;}
                if(firstBite){BeginAttack(Move.扑咬);return;}
                Expose();
            }
            else Paint();
        }
        internal void DevFinish()
        {
            if(Action==Move.沉眠)return;
            Phase=Mathf.Max(3,Phase);
            Life=0;locks[0]=locks[1]=0;echo=false;
            Enter(Move.沉眠,DormantSeconds);
            elapsed=DormantSeconds;
        }
        void Expose()
        {
            pending=false;signal=coreColor;
            Enter(Move.露核,核心暴露秒数);
        }
        void BreakEcho(int color)
        {
            resolved=true;echo=false;
            HideMarks();
            duration=elapsed+.6f;
            CheckOpen(color);
        }
        void Update()
        {
            if(!hero || Time.timeScale<=0 || Cleared)return;
            if(hero.health<=0 || hero.Reconstructing)
            {
                if(!dead){ClearShots();HideMarks();dead=true;}
                return;
            }
            if(hero.cinematic || hero.StoryLocked || hero.tuning || HarbourWorld.Loading)return;
            if(DevDebugController.FrozenAI)return;
            if(dead){dead=false;ResetBattle();}
            if(!saved){hero.SaveSupplies();saved=true;}
            float dt=Time.deltaTime;
            if(Phase==4 && Action!=Move.苏醒 && Action!=Move.露核 && Action!=Move.沉眠)
                dt*=Mathf.Clamp(第四阶段节奏倍率,1f,1.5f);
            elapsed+=dt;clock+=dt;
            PoseRig(dt);
            if(Action==Move.沉眠)
            {
                if(elapsed<2.7f && elapsed>=volley*.11f && volley<脊节.Length)
                    CombatVfx.Burst(脊节[volley++].position,Gold,24,.19f);
                if(elapsed>=duration){resolved=true;NyxFinale.Begin(this,Phase==4);}
                return;
            }
            Attack(dt);
            if(elapsed<duration)return;
            if(pending)
            {
                if(firstBite)BeginAttack(Move.扑咬);
                else Expose();
                return;
            }
            switch(Action)
            {
                case Move.巡游:ChooseAttack();break;
                case Move.蜕甲: PhaseStart(Phase+1);break;
                case Move.露核:
                    locks[1-signal]=单环耐久;
                    Enter(Move.巡游,2.1f);break;
                default: Enter(Move.巡游,Phase==1?2.6f:Phase==2?2:1.4f);break;
            }
        }
        void Attack(float dt)
        {
            switch(Action)
            {
                case Move.霰射:
                    if(elapsed>=impact+volley*.39f && volley<2+CombatPhase)
                    {
                        Vector3 to=hero.transform.position+Vector3.up*hero.BodyCenterHeight;
                        var origin=Throat;
                        for(int i=-1;i<=1;i++)
                            Fire(origin,origin+Quaternion.AngleAxis(i*10,Vector3.up)*(to-origin));
                        volley++;
                    }
                    break;
                case Move.扑咬:
                    Lane(dt);
                    break;
                case Move.抽尾:
                    TailWave(dt);
                    break;
                case Move.潮汐:
                    Cross();
                    break;
                case Move.回声:
                    Echo();
                    break;
            }
        }
        void Fire(Vector3 from,Vector3 to)
        {
            shots.RemoveAll(b=>!b);
            shots.Add(EnemyBolt.FireFrom(transform,Shot.直线,-1,from,to,14+CombatPhase,9*伤害倍率,0));
        }
        void ClearShots()
        {
            foreach(var b in shots)if(b){b.gameObject.SetActive(false);Destroy(b.gameObject);}
            shots.Clear();
        }
        void Hurt(float damage,Vector3 direction)
        {
            hero.Hit(damage*伤害倍率,-1,Shot.近战,direction);
        }
        internal bool Strike(NyxTarget target,int color,float damage,Hunter player)
        {
            if(!enabled || dead || Action==Move.沉眠 || Action==Move.蜕甲 || Action==Move.苏醒 || color>1 || damage<=0)return false;
            int id=target.id;
            if(Action==Move.露核 && id==2)
            {
                if(color!=signal)return Wrong(signal);
                float dealt=Mathf.Min(Life,damage);Life-=dealt;
                player.NyxHit(dealt,true);
                CombatVfx.Burst(Throat,Effects.Polar(color),5);
                if(Life<=0)
                {
                    if(Phase>=3)Enter(Move.沉眠,DormantSeconds);
                    else Enter(Move.蜕甲,3.4f);
                }
                return true;
            }
            if(Action==Move.回声 && id==3+signal && !resolved && elapsed<impact)
            {
                if(color!=signal)return Wrong(signal);
                eyeLife-=damage;player.NyxHit(0,false);
                if(eyeLife<=0){CombatVfx.Burst(target.transform.position,Gold,35);BreakEcho(color);}
                return true;
            }
            if(id<2 && id>=0 && locks[id]>0)
            {
                if(id!=color)return Wrong(id);
                locks[id]=Mathf.Max(0,locks[id]-damage);player.NyxHit(0,false);
                if(locks[id]==0)
                {
                    CombatVfx.Burst(target.transform.position,Effects.Polar(id),34,.22f);
                    hero.Sound("S_CoreChime");CheckOpen(id);
                }
                return true;
            }
            return false;
        }
        bool Wrong(int needed)
        {
            if(clock>counterAt){hero.Notice("极性不匹配　·　切换"+Key(needed));counterAt=clock+1;}
            return false;
        }
    }
    public partial class Hunter
    {
        internal void NyxHit(float damage,bool core)
        {
            confirmed=true;critical=core;hits++;damageDealt+=damage;attackTime=Time.time;
            if(core)recent.Enqueue((Time.time,damage));
            FieldSound(core?"Head":"Body",.72f);
        }
        internal bool ReflectNyx(int color,Vector3 incomingDirection,float ratio)
        {
            if(!guard || slot!=color || Broken || stamina<balance.体力上限*ratio ||
               Vector3.Angle(eye.transform.forward,-incomingDirection)>balance.正面防护角度*.5f)return false;
            stamina=Mathf.Max(0,stamina-balance.体力上限*Mathf.Min(.35f,ratio));
            incoming++;blocks++;absorbed=true;defenseTime=Time.time;defenseColor=Effects.Polar(color);
            GuardRipple(incomingDirection);ShieldParryAudio();Feedback("回声反射",defenseColor);return true;
        }
    }
}
