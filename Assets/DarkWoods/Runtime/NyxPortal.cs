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
        internal Vector3 Anchor=>transform.TransformPoint(0,1.78f,-.56f);
        HypnosPort port;
        Vector3 left,right,rack;
        Vector3[] seats;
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
            seats=new Vector3[3];
            rail=gameObject.AddComponent<AudioSource>();rail.playOnAwake=false;
            rail.clip=Resources.Load<AudioClip>("FieldAudio/Door");rail.volume=.6f;
            Open=port.Met(Unsealed);
            for(int i=0;i<3;i++)
            {
                seats[i]=信物[i].localPosition;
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
        internal string Prompt(Hunter h)=>Open?"进入修普诺斯塔":信物门禁.Prompt(h)==TokenAccess.Missing?TokenAccess.Missing:"嵌入三枚核心　·　开启封存库";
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
            锁盘.localPosition=rack+Vector3.up*(up*3.4f);
            左闸.localPosition=left+Vector3.left*(apart*3.25f);
            右闸.localPosition=right+Vector3.right*(apart*3.25f);
        }
        void LateUpdate()
        {
            if(!Playing || !viewer || Time.timeScale<=0)return;
            time+=Time.deltaTime;
            float pull=Ease(time/.72f),pan=Ease((time-3.55f)/1.38f),entry=Ease((time-5.05f)/1.3f);
            var eye=viewer.eye;
            var at=transform.TransformPoint(0,1.86f,-3.4f-pan*2.7f+entry*7.2f);
            eye.transform.SetPositionAndRotation(Vector3.Lerp(start.position,at,pull),
                Quaternion.Slerp(start.rotation,transform.rotation*Quaternion.Euler(-pan*(1-entry)*5,0,0),pull));
            eye.fieldOfView=Mathf.Lerp(fov,43+pan*17,pull);
            for(int i=0;i<3;i++)
            {
                float p=Mathf.Clamp01((time-.65f-i*.82f)/1.24f);
                if(p==0)continue;
                var t=信物[i];
                if(!t.gameObject.activeSelf)t.gameObject.SetActive(true);
                var v=seats[i];
                float f=Ease(p);
                float arc=Mathf.Sin(p*Mathf.PI);
                t.localPosition=v+new Vector3(-v.x*.33f*(1-f),.65f*arc-.55f*(1-f),-1.62f*(1-f));
                t.localRotation=Quaternion.Euler(18*arc,180+115*(1-f),-12*arc);
                if(p>=1 && latched==i)
                {
                    latched++;LightSocket(i);viewer.Sound("S_CoreChime",.91f+.13f*i);
                    CombatVfx.Burst(t.position+Vector3.up*.25f, new Color(.4f,.95f,1),12,.04f);
                }
            }
            if(latched==3 && time>3.8f){latched++;rail.loop=true;rail.Play();}
            Slide(Ease((time-3.8f)/1f),Ease((time-4.55f)/1.38f));
            if(time<6.35f)return;
            rail.Stop();Playing=false;Open=true;port.done.Add(Unsealed);
            viewer.FurnaceView(false);Enter(viewer);
        }
        void OnDisable(){if(Playing && viewer)viewer.FurnaceView(false);Playing=false;if(rail)rail.Stop();}
    }
}
