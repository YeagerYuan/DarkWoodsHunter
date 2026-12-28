using UnityEngine;

namespace DarkWoods
{
    // The portal is a separate authored object at the formal port's P4 marker.
    [DefaultExecutionOrder(100)]
    public sealed class NyxPortal : MonoBehaviour
    {
        internal const string Battle="Nyx";
        const string Unsealed="Nyx/TowerOpen";
        public Transform 左闸,右闸,锁盘,回程;
        public Transform[] 信物;
        public Renderer[] 指示灯;
        public TokenAccess 信物门禁=new(){所需信物=BossTokens.工业核心|BossTokens.守卫核心|BossTokens.通讯核心,提交后扣除=true};
        public bool Playing {get;private set;}
        public bool Open {get;private set;}
        internal Vector3 Anchor=>Open ? transform.TransformPoint(0,1.72f,-.56f) : 锁盘.TransformPoint(0,-.65f,-.48f);
        const float LiftStart=.42f, Stagger=.48f, Approach=.64f, Press=.26f;
        const float Unlock=LiftStart+2*Stagger+Approach+Press+.36f;
        const float Finish=Unlock+1.88f;
        HypnosPort port;
        Vector3 left,right,rack;
        readonly Pose[] seats=new Pose[3];
        Hunter viewer;
        Pose start;
        float time,fov;
        int latched;
        AudioSource rail;
        static float Ease(float x)=>Mathf.SmoothStep(0,1,x);
        void Start()
        {
            port=FindFirstObjectByType<HypnosPort>();
            if(!port || port.gameObject.scene!=gameObject.scene){enabled=false;return;}
            port.GetComponent<Arena>().TowerGate=this;
            left=左闸.localPosition;right=右闸.localPosition;rack=锁盘.localPosition;
            rail=gameObject.AddComponent<AudioSource>();rail.playOnAwake=false;
            rail.clip=Resources.Load<AudioClip>("FieldAudio/Door");rail.volume=.6f;
            Open=port.Met(Unsealed);
            for(int i=0;i<3;i++)
            {
                seats[i]=new Pose(信物[i].localPosition,信物[i].localRotation);
                信物[i].gameObject.SetActive(Open);
                if(Open)LightSocket(i);
            }
            if(Open)Slide(1,1);
        }
        internal bool InReach(Hunter h)
        {
            if(!isActiveAndEnabled || !port || !port.Met("P4") || port.Met(Battle) || Playing || !h || h.cinematic || h.health<=0)return false;
            var p=transform.InverseTransformPoint(h.transform.position);
            return Mathf.Abs(p.x)<3.15f && Mathf.Abs(p.y)<1.8f && p.z>=-5.2f && p.z<2;
        }
        internal string Prompt(Hunter h)=>Open?"进入修普诺斯塔":信物门禁.Prompt(h)==TokenAccess.Missing?TokenAccess.Missing:"提交三枚核心　·　开启塔门";
        internal void Insert(Hunter player)
        {
            if(!InReach(player))return;
            if(Open){Enter(player);return;}
            if(!信物门禁.Submit(player,this))
            {
                player.Notice(TokenAccess.Missing);
                return;
            }
            viewer=player;
            var eye=player.eye;
            start=new Pose(eye.transform.position,eye.transform.rotation);fov=eye.fieldOfView;
            Playing=true;time=0;latched=0;
            player.FurnaceView(true);
            player.Sound("S_CoreChime",.72f);
        }
        void Enter(Hunter player)
        {
            var visit=new HypnosPort.Visit{编号=Battle,场景=NyxEncounter.ScenePath,回程=回程,标题="修普诺斯塔　·　最后的梦"};
            if(!HypnosTransit.Enter(port,visit,player))player.Notice("未能进入封存库，请再按 F 尝试");
        }
        void LightSocket(int i)
        {
            CombatVfx.Emission(指示灯[i],new Color(.12f,1,.68f),2.1f);
        }
        void Slide(float up,float apart)
        {
            // 中央锁栓先退出门板，再沿中缝导轨上升。另两枚锁芯始终随门扇运动。
            float retract=Ease(up/.28f);
            锁盘.localPosition=rack+Vector3.back*(.532f*retract)+Vector3.up*(3.45f*Ease((up-.22f)/.78f));
            左闸.localPosition=left+Vector3.left*(apart*3.25f);
            右闸.localPosition=right+Vector3.right*(apart*3.25f);
        }
        void Dock(int i)
        {
            float elapsed=time-LiftStart-i*Stagger;
            if(elapsed<0 || i<latched)return;
            var core=信物[i];
            if(!core.gameObject.activeSelf)core.gameObject.SetActive(true);

            // 从画面下方托起，在槽口正前方对齐，再沿门板法线压入。
            var seat=seats[i];
            float rise=Ease(elapsed/Approach);
            float press=Ease((elapsed-Approach)/Press);
            var offset=new Vector3((1-i)*.32f,-1.32f,-.82f)*(1-rise);
            offset.z-=.58f*(1-press);
            core.SetLocalPositionAndRotation(seat.position+offset,
                Quaternion.Euler(12*(1-rise),-26*(1-rise),0)*seat.rotation);
            if(press<1)return;
            latched++;
            LightSocket(i);
            viewer.Sound("S_CoreChime",.91f+.13f*i);
            CombatVfx.Burst(core.TransformPoint(0,.12f,.09f),new Color(.4f,.95f,1),8,.03f);
        }
        void LateUpdate()
        {
            if(!Playing || !viewer || Time.timeScale<=0)return;
            time+=Time.deltaTime;
            float pull=Ease(time/.46f),pan=Ease((time-Unlock)/.88f),entry=Ease((time-Unlock-1.18f)/.7f);
            var eye=viewer.eye;
            var at=transform.TransformPoint(0,rack.y,-3.18f-pan*1.97f+entry*6.1f);
            eye.transform.SetPositionAndRotation(Vector3.Lerp(start.position,at,pull),
                Quaternion.Slerp(start.rotation,transform.rotation*Quaternion.Euler(-pan*(1-entry)*6,0,0),pull));
            float closeFov=Mathf.Max(43f,2*Mathf.Rad2Deg*Mathf.Atan(.69f/eye.aspect));
            eye.fieldOfView=Mathf.Lerp(fov,Mathf.Lerp(closeFov,62,pan),pull);
            for(int i=0;i<3;i++)Dock(i);
            if(time<Unlock)return;
            if(!rail.isPlaying && !rail.loop){rail.loop=true;rail.Play();}
            Slide(Ease((time-Unlock)/.8f),Ease((time-Unlock-.52f)/1.04f));
            if(time<Finish)return;
            rail.Stop();Playing=false;Open=true;port.done.Add(Unsealed);
            viewer.FurnaceView(false);Enter(viewer);
        }
        void OnDisable(){if(Playing && viewer)viewer.FurnaceView(false);Playing=false;if(rail)rail.Stop();}
    }
}
