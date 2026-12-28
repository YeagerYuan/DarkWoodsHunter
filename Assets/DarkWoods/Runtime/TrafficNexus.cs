using System;
using System.Collections.Generic;
using UnityEngine;
using static DarkWoods.TrafficNexusSettings;

namespace DarkWoods
{
    // X 向东，Z 向北。角区编号从西北开始，按顺时针排列。
    [DefaultExecutionOrder(40)]
    public sealed partial class TrafficNexus : MonoBehaviour
    {
        public TrafficNexusSettings 配置;
        [Tooltip("支路中的交通中枢，走入路口就地开始，不重新摆放玩家")]
        public bool 街区战;
        internal bool ApproachOpen;
        Vector3 Origin => transform.position;
        public Transform 机体, 转子;
        public Material 暗灯, 红, 黄, 绿, 蓝, 黑, 白, 红漆, 蓝漆;
        [Serializable] public class Face
        {
            public MeshRenderer[] 灯;
            public Collider 核心;
        }
        public Face[] 灯面;
        public static TrafficNexus Instance {get;private set;}
        public bool Active {get;private set;}
        public bool Cleared {get;private set;}
        public bool Green {get;private set;}
        public int Safe {get;private set;}
        public int Target=>Disabled?recoveryZone:(Safe+1)%4;
        public int PhaseIndex {get;private set;}
        public float Health {get;private set;}
        public float Remaining=>Mathf.Max(0,until-Time.time);
        public int Round {get;private set;}
        public bool Illegal {get;private set;}
        public bool Reached=>Active && At(Hunter.Current.transform.position,Target);
        public const string Warning="行人！行人必须走斑马线！否则将受到制裁！";
        HarbourTask marker;
        Vector3 rest;
        float until, nextShot, started, outsideTimer, driveBossHintAt;
        int lastPhase=-1, cycle;
        bool armed=true, approachingStart, arrivalDue, warnedAboutStrike;
        const int StartCorner=3; // 西南 4 区，经西侧斑马线到西北 1 区。
        Quaternion StartHeading=>Quaternion.LookRotation(Corner((StartCorner+1)%4)-Corner(StartCorner));
        const float FlashSeconds=2f;
        internal bool FlashOff {get;private set;}
        internal int Destination=>approachingStart || arrivalDue ? Safe : Target;
        AvenueLayout layout;
        TrafficNexusSettings.Phase phase;
        Crossing crossing;
        readonly List<GameObject> parked=new();
        readonly List<MeshRenderer> zones=new();
        readonly List<MeshRenderer> arrows=new();
        static readonly Color Go=new(.14f,1,.54f), Wait=new(1,.62f,.04f);
        float X=>layout.northSouth.Half;
        float Z=>layout.eastWest.Half;
        public bool EastWest=>Safe%2==0;
        // Aim down the inside half of each 2.90 m crossing, clear of the corner bollards.
        public Vector3 Corner(int i)=>Origin+new Vector3((i==0||i==3?-1:1)*(X+2.32f),.19f,(i<2?1:-1)*(Z+2.32f));
        public bool At(Vector3 p,int i)
        {
            Vector3 d=p-Corner(i);
            return Mathf.Abs(d.x)<=2.32f && Mathf.Abs(d.z)<=2.32f && Mathf.Abs(d.y)<4;
        }
        public bool Legal(Vector3 p)
        {
            for(int i=0;i<4;i++)if(At(p,i))return true;
            p-=Origin;
            float x=Mathf.Abs(p.x),z=Mathf.Abs(p.z);
            return Mathf.Abs(p.y)<4 && ((x<=X && z>=Z-.15f && z<=Z+4.70f) ||
                                      (z<=Z && x>=X-.15f && x<=X+4.70f));
        }
        // Player-only boundaries leave the incoming traffic lanes open for vehicles.
        internal Vector3 LimitPlayer(Vector3 p,Vector3 step)
        {
            var next=p+step-Origin;
            next.x=Mathf.Clamp(next.x,-X-5.2f,X+5.2f);
            next.z=Mathf.Clamp(next.z,-Z-5.2f,Z+5.2f);
            return Origin+next-p;
        }
        public bool InJunction(Vector3 p)
        {
            p-=Origin;
            if(街区战)return ApproachOpen && p.y> -1 && p.y<3.8f && Mathf.Abs(p.x)<=X+4.65f && Mathf.Abs(p.z)<=Z+4.65f;
            float x=Mathf.Abs(p.x), z=Mathf.Abs(p.z);
            float tx = Mathf.Max(6f, X - 2.0f), tz = Mathf.Max(6f, Z - 2.0f);
            return p.y> -1 && p.y<3.8f && x<tx && z<tz;
        }
        void Awake()
        {
            if(!配置 || !机体 || 灯面==null || 灯面.Length!=4){enabled=false;return;}
            bool replaced=InstallSignalModel();
            foreach(var face in 灯面)
            {
                face.灯[0].enabled=true; face.核心.enabled=false;
                if(replaced)continue;
                foreach(Transform t in face.灯[0].transform.parent)
                    if(t.name=="遮光罩"){covers.Add(t);var v=t.localScale;v.z*=1.65f;t.localScale=v;t.localPosition+=Vector3.forward*.27f;}
            }
            Instance=this;
            layout=HarbourGrid.Layout;
            // 修普诺斯港的街区战只控制本地路口，不登记灰潮港地图任务。
            if(!街区战)
            {
                marker=GetComponent<HarbourTask>();
                if(!marker)marker=gameObject.AddComponent<HarbourTask>();
                marker.类型=HarbourTaskKind.首领;
                marker.标题="交通中枢怪";
                marker.任务ID="GreyTide.TrafficNexus";
                marker.半径=Mathf.Max(X,Z)+3;
                marker.描述=$"中心大道  ·  东西 {layout.eastWest.lanes} 车道，南北 {layout.northSouth.lanes} 车道。进入中央路口即开始挑战。\n\n从西南角 4 区出发，沿斑马线依次前往 1、2、3 区，再回到 4 区。绿灯通行时在斑马线上射击红灯。全程举同色盾弹车。中枢升空后，拦截从路口驶出的车。击破护罩后任意位置都能射击红灯。";
            }
            rest=机体.localPosition;lift=rest.y;
            SetLights();
        }
        void Update()
        {
            var h=Hunter.Current;
            if(!h || HarbourWorld.Loading || Cleared || Time.deltaTime<=0)return;
            if(!Active && (h.transform.position-transform.position).sqrMagnitude>160*160)return;
            LiftTick();
            if(!Disabled)转子.Rotate(0,Time.deltaTime*(Green?72:22),0);
            if(!Active)
            {
                bool inside=InJunction(h.transform.position);
                if(!inside)armed=true;
                else if(h.Driving)
                {
                    if(Time.unscaledTime>=driveBossHintAt)
                    {
                        driveBossHintAt=Time.unscaledTime+12f;
                        h.DriveNotice("中心路口：交通中枢怪（下车步行进入路口中央可挑战）",2.8f);
                    }
                }
                else if(armed && !h.Frozen && !h.wheel)Begin(h);
                return;
            }
            if(h.health<=0){End(false);return;}
            var offset=h.transform.position-Origin;
            if(Mathf.Abs(offset.x)>X+24f || Mathf.Abs(offset.z)>Z+24f)
            {
                outsideTimer+=Time.deltaTime;
                if(outsideTimer>=2.5f)
                {
                    End(false);
                    h.Notice("已撤离交通中枢战区，路口恢复通行");
                    return;
                }
                if(outsideTimer<.2f) h.Notice("继续远离将撤离首领战...");
            }
            else outsideTimer=0f;
            FlightTick(h);
            if(Disabled)
            {
                if(Time.time>=until){ResetShell(true);Yellow(false);}
                else UpdateWarning();
                return;
            }
            if(approachingStart && At(h.transform.position,Safe))
            {
                approachingStart=false;
                MarkCorners();
            }
            if(Time.time>=until)
            {
                if(Green)FinishLeg(); else StartLeg();
                if(!Active || h.health<=0)return;
            }
            UpdateWarning();
            Illegal=!Legal(h.transform.position);
            bool exposed=!Shielded && OnCrossing(h.transform.position);
            for(int i=0;i<4;i++)
            {
                bool open=exposed && LitRed(i);
                灯面[i].灯[0].enabled=true;
                灯面[i].核心.enabled=open;
            }
            if(Illegal && Green && Time.time>=nextShot)
            {
                nextShot=Time.time+配置.追踪弹间隔;
                LaunchWhite(h);
            }
            if(Green)ReleaseCars();
            MoveHazards(h);
        }
        void UpdateWarning()
        {
            // 四面当前的信号灯与即将换色的角区同步闪烁，亮灭不改变红灯核心命中窗口。
            bool off=(Green || Disabled) && Remaining<FlashSeconds && Mathf.FloorToInt(Remaining*5)%2==1;
            if(FlashOff==off)return;
            FlashOff=off;
            SetLights();
            for(int i=0;i<zones.Count;i++)
                zones[i].enabled=!off || (i!=Safe && i!=Target && i!=(Target+1)%4);
        }
        void ResetWarning()
        {
            FlashOff=false;
            foreach(var zone in zones)if(zone)zone.enabled=true;
        }
        void Begin(Hunter h)
        {
            float initial=配置.最大生命;
#if UNITY_EDITOR
            // 试战直接从指定阶段的首次黄灯开始，保留从南侧入口走到斑马线的准备时间。
            if(街区战 && h.arena.TryGetComponent<PortDistrict>(out var district) && district.路口==this &&
                district.testBoss==2 && 配置.阶段 is {Length:>0})
                initial=配置.Remaining(Mathf.Min(district.testStage,配置.阶段.Length-1));
#endif
            if(配置.SelectPhase(initial)<0){armed=false;return;}
            HarbourMapUI.ForceClose();
            Active=true;armed=false;Safe=StartCorner;Round=0;Health=initial;arrivalDue=false;
            nextShot=0;lastPhase=-1;outsideTimer=0;
            var start=Corner(Safe);
            approachingStart=街区战 && !At(h.transform.position,Safe);
            if(!街区战)h.DeployAtCrossing(start,StartHeading);
            // Temporarily park unrelated traffic. Never take over or destroy an exploration vehicle.
            if(TrafficCarDirector.Instance)Park(TrafficCarDirector.Instance.gameObject);
            foreach(var car in TideCar.Fleet.ToArray())
                if(car && (car.transform.position-Origin).sqrMagnitude<120*120)Park(car.gameObject);
            Yellow(true);
            // Leave time to walk from the south apron to the first crossing.
            if(街区战)until+=Vector3.Distance(h.transform.position,start)/Mathf.Max(2f,h.balance.持枪走跑蹲.x);
        }
        void Park(GameObject obj)
        {
            if(!obj.activeSelf)return;
            if(obj.TryGetComponent<TideCar>(out var tc) && tc.Body)
            {
                tc.Body.linearVelocity=Vector3.zero;
                tc.Body.angularVelocity=Vector3.zero;
            }
            parked.Add(obj);obj.SetActive(false);
        }
        void Yellow(bool first)
        {
            ResetWarning();
            Green=false;
            PhaseIndex=配置.SelectPhase(Health);
            phase=配置.阶段[PhaseIndex];
            if(lastPhase!=PhaseIndex){cycle=0;lastPhase=PhaseIndex;}
            crossing=phase.每轮车流 is {Length:>0}?phase.每轮车流[cycle%phase.每轮车流.Length]:null;
            crossing??=new Crossing();
            until=Time.time+Mathf.Max(.5f,first?配置.首次准备秒数:phase.黄灯秒数);
            SetLights();
            MarkCorners();
            GatherBikes();
        }
        void StartLeg()
        {
            approachingStart=false;
            Green=true;Round++;cycle++;
            started=Time.time;
            until=started+Mathf.Max(1,crossing.绿灯秒数);
            bool settle=arrivalDue;
            arrivalDue=false;
            SetLights();MarkCorners();
            var h=Hunter.Current;
            if(settle && h)
            {
                CheckArrival(h);
                if(!Active || h.health<=0)return;
            }
            carIndex=0;PrepareWaves();
            if(h && h.pack!=null)
            {
                int redTotal=h.magazine[0]+h.pack.Count(Item.红弹);
                if(redTotal<24)h.pack.Add(Item.红弹,24-redTotal,true,true);
                h.FieldSound("ScorpionDraw",.44f,1.35f);
            }
        }
        void FinishLeg()
        {
            ClearTraffic(false);
            Safe=Target;
            // 黄灯期间仍可赶到本轮终点。首次准备与破盾恢复没有待结算的过街。
            arrivalDue=true;
            Yellow(false);
        }
        void CheckArrival(Hunter h)
        {
            if(!At(h.transform.position,Safe))
            {
                float before=h.health;
                h.Hit(配置.轰炸扣血,0,Shot.近战,Vector3.down);
                if(h.health>=before)return;
                CombatVfx.Burst(h.transform.position+Vector3.up*.42f,Wait,26,.24f);
                h.FieldSound("Impact",1,.54f);
                if(!warnedAboutStrike)
                {
                    warnedAboutStrike=true;
                    CombatVfx.Burst(h.eye.transform.position+h.eye.transform.forward*.95f,Wait,24,.095f);
                    h.GetComponent<HunterHUD>()?.WarnNexusStrike();
                }
                h.Notice($"未到达 {Safe+1} 区　轰炸 −{配置.轰炸扣血:0.#}");
                if(h.health<=0){End(false);return;}
            }
            else
            {
                int n=h.pack.Add(Item.红弹,配置.过街奖励红弹,true,true);
                h.Notice(n>0?$"已抵达 {Safe+1} 区　红弹 +{n}":$"已抵达 {Safe+1} 区");
            }
        }
        public bool OnCrossing(Vector3 p)
        {
            if(!Green || !Legal(p))return false;
            for(int i=0;i<4;i++)if(At(p,i))return false;
            return EastWest?Mathf.Abs(p.z-Corner(Safe).z)<2.2f:Mathf.Abs(p.x-Corner(Safe).x)<2.2f;
        }
        public bool LitRed(int face)=>Disabled || (Green && (face%2==0)==EastWest);
        void SetLights()
        {
            for(int i=0;i<4;i++)
            {
                int lit=Disabled?0:!Green?1:LitRed(i)?0:2;
                if(FlashOff)lit=-1;
                if(signalBounce[i])signalBounce[i].enabled=false;
                var f=灯面[i];
                for(int k=0;k<3;k++)
                {
                    if(signalGlass)SetLens(f.灯[k],i,k,k==lit);
                    else f.灯[k].sharedMaterial=k!=lit?暗灯:k==0?红:k==1?黄:绿;
                }
            }
        }
        public bool Strike(RaycastHit hit,int color,bool blade,float damage,Hunter h)
        {
            if(!Active)return false;
            if(HitTraffic(hit,color,blade,damage,h))return true;
            if(!hit.collider.transform.IsChildOf(机体))return false;
            if(Shielded){h.Notice("护罩免疫射击　拦截从路口驶出的车");return true;}
            for(int i=0;i<4;i++)
            {
                if(hit.collider!=灯面[i].核心 || !LitRed(i) || (!Disabled && !OnCrossing(h.transform.position)))continue;
                if(!blade && color!=0)
                {
                    h.RecordDeflect(hit.point, "红灯核心仅受红枪伤害（按 1 切换）");
                    h.Notice("红灯核心仅受红枪伤害（按 1 切换）");
                    return true;
                }
                if(blade)continue;
                ApplyCoreDamage(damage * 3, hit.point, h);
                return true;
            }
            h.Notice(Disabled?"红灯常亮　用红枪攻击":Green?"进入当前斑马线，用红枪瞄准红灯":"黄灯准备中　核心尚未开放");
            return true;
        }
        void ApplyCoreDamage(float rawDamage, Vector3 hitPoint, Hunter h)
        {
            float dealt=Mathf.Min(rawDamage,Health-配置.Remaining(PhaseIndex+1));
            Health=Mathf.Max(配置.Remaining(PhaseIndex+1),Health-dealt);
            int previousPhase=PhaseIndex;
            PhaseIndex=配置.SelectPhase(Health);
            h.RecordNexusHit(dealt,true,hitPoint,机体,Health<=0);
            if(Health<=0){h.kills++;End(true);BossSpeech.Defeated(BossSpeaker.交通中枢);}
            else if(PhaseIndex!=previousPhase){ClearTraffic(true);ResetShell(true);Yellow(false);}
        }
        internal bool ApplyFusionExplosion(Vector3 center, float radius, float damage, Hunter h)
        {
            if(!Active)return false;
            bool hitAny = BlastHazards(center, radius, damage, h);
            if(!Shielded && (Disabled || OnCrossing(h.transform.position)) &&
               (机体.position - center).sqrMagnitude <= (radius + 6f) * (radius + 6f))
            {
                ApplyCoreDamage(damage, 机体.position, h);
                hitAny = true;
            }
            return hitAny;
        }
        void MarkCorners()
        {
            if(zones.Count==0)for(int i=0;i<4;i++)
            {
                zones.Add(DeckPaint.Stamp(transform,DeckPaint.Pattern.Corner,transform.InverseTransformPoint(Corner(i)+Vector3.up*.065f),2.3f,2.3f,Color.white));
            }
            for(int i=0;i<4;i++)
            {
                Color c=i==Destination?Go:i==Safe?Wait:new Color(.46f,.73f,.86f);
                DeckPaint.Set(zones[i],DeckPaint.Pattern.Corner,c);
            }
            var from=Corner(arrivalDue?(Safe+3)%4:Safe);
            // 港区首次黄灯先提示玩家抵达起点，路面箭头始终指向本轮对岸。
            Vector3 path=Corner(arrivalDue?Safe:Target)-from;
            Vector3 f=path.normalized;
            int count=Mathf.Max(1,(int)((path.magnitude-4.6f)/3.7f));
            while(arrows.Count<count)
            {
                arrows.Add(DeckPaint.Stamp(transform,DeckPaint.Pattern.Chevron,Vector3.zero,.89f,.57f,Go));
            }
            for(int i=0;i<arrows.Count;i++)
            {
                var l=arrows[i];l.gameObject.SetActive(i<count);l.enabled=i<count;
                if(i>=count)continue;
                var c=from+f*(2.32f+(path.magnitude-4.64f)*(i+.5f)/count);
                c.y=Origin.y+.08f;
                l.transform.SetPositionAndRotation(c,Quaternion.LookRotation(f));
                DeckPaint.Set(l,DeckPaint.Pattern.Chevron,Green?new Color(.04f,1,.31f):Wait,i*1.1f,1);
            }
        }
        public void End(bool won)
        {
            if(!Active)return;
            ResetShell(false);lift=rest.y;机体.localPosition=rest;
            ResetWarning();
            Active=Green=Illegal=approachingStart=arrivalDue=false;outsideTimer=0;
            Cleared=won;
            ClearTraffic(true);
            foreach(var l in zones)if(l)Destroy(l.gameObject);
            foreach(var l in arrows)if(l)Destroy(l.gameObject);
            zones.Clear();arrows.Clear();
            foreach(var obj in parked)if(obj)obj.SetActive(true);
            parked.Clear();
            if(won)
            {
                CombatVfx.Burst(机体.position,Wait,60,.4f);
                机体.gameObject.SetActive(false);
                // This encounter resets with the map, unlike one-time special zones.
                if(marker)
                {
                    marker.完成=true;
                    if(HarbourTask.Tracked==marker)HarbourTask.Track(null);
                }
                Hunter.Current.Notice("交通中枢已离线　路口恢复通行");
            }
            else SetLights();
        }
        void OnDisable()
        {
            if(Active)End(false);
            if(Instance==this)Instance=null;
        }
    }
}
