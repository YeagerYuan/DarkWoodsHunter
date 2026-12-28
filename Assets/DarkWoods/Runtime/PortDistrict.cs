using System.Collections;
using UnityEngine;
namespace DarkWoods
{
    [DisallowMultipleComponent, RequireComponent(typeof(HypnosPort))]
    [AddComponentMenu("黑暗森林/修普诺斯港/城市接驳与就地首领战")]
    public sealed partial class PortDistrict : MonoBehaviour
    {
        public PassageDoor 工厂大门;
        [Header("前置战斗与独立首领奖励")]
        public string 工厂前置, 中枢训练前置;
        public EncounterReward 铸造场奖励, 中枢奖励;
        [Min(.1f)] public float 内闸开启秒数=1.3f;
        public PortFoundry 铸造场副本;
        public Transform 炉心位置, 炉外存档点, 路口存档点;
        public TrafficNexus 路口;
        [Tooltip("标线随交通中枢整体移动。仅指定十车道承重路面。")]
        public Renderer[] 路口地面;
        public HelicopterRotor 接驳机;
        public Transform 着陆点;
        public static bool FromTutorial;
        internal PortFoundry room;
        HypnosPort port;
        bool fighting,finished,entered;
        GameObject entranceWall;
        internal bool LockedFight => fighting || (路口 && 路口.Active) || (port && port.ShipBattle);
        void LateUpdate()
        {
#if UNITY_EDITOR
            ApplyTestStage();
#endif
            if(fighting && !entranceWall)
                entranceWall=BossBoundary.Wall(炉心位置,room.内闸.transform.position,炉心位置.rotation,new Vector3(.4f,28,7));
            if(!fighting && entranceWall){entranceWall.SetActive(false);Destroy(entranceWall);}
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFlight()=>FromTutorial=false;
        void Awake()
        {
            port=GetComponent<HypnosPort>();
            if(接驳机)接驳机.启动();
            if(路口 && 路口地面!=null){
                var pos=路口.transform.position;
                var block=new MaterialPropertyBlock();
                foreach(var road in 路口地面)if(road){
                    road.GetPropertyBlock(block);
                    block.SetVector("_PortCross",new Vector4(pos.x,pos.z,0,0));
                    road.SetPropertyBlock(block);
                }
            }
        }
        IEnumerator Start()
        {
            bool fly=FromTutorial;
            FromTutorial=false;
            var h=Hunter.Current;
            P15Foundry.DressSupplies(transform.root,transform.root.GetComponentsInChildren<ArenaObject>());
            if(!接驳机||!h||!着陆点)yield break;
            var helicopter=接驳机.transform;
            var pad=helicopter.position;
            var heading=helicopter.rotation;
            foreach(var c in helicopter.GetComponentsInChildren<Collider>())c.enabled=false;
            var controller=h.GetComponent<CharacterController>();
            if(fly)
            {
                h.cinematic=true;controller.enabled=false;
                while (PortLoadingScreen.Active) yield return null;
                var seat=着陆点.position-pad;
                bool aboard=接驳机.左舱门 && 接驳机.右舱门;
                for(float t=0;t<1;t+=Time.deltaTime/5.2f)
                {
                    float approach=aboard?Mathf.Min(1,t/.82f):t;
                    float r=(1-approach)*(1-approach);
                    helicopter.position=pad+new Vector3(19,21,-32)*r;
                    helicopter.rotation=heading*Quaternion.Euler(8*r,8*r,-6*r);
                    if(aboard)
                    {
                        // Keep the FPS lens inside the doorway, clear the step before turning to the tower.
                        float step=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.82f,.92f,t));
                        float walk=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.92f,1,t));
                        Vector3 side=helicopter.TransformPoint(new Vector3(-.67f-1.31f*step,.12f*(1-step),-.216f));
                        h.transform.position=Vector3.Lerp(side,着陆点.position,walk);
                        h.transform.rotation=Quaternion.Slerp(helicopter.rotation*Quaternion.Euler(0,-90,0),着陆点.rotation,walk);
                    }
                    else h.transform.position=helicopter.position+seat;
                    h.eye.transform.localRotation=Quaternion.Euler(-9+13*r,0,0);
                    yield return null;
                }
                helicopter.SetPositionAndRotation(pad,heading);
                h.ReturnToStreet(着陆点,true);
                h.cinematic=false;
            }
            接驳机.乘员就位(true);
            yield return new WaitForSeconds(1.15f);
            for(float t=0;t<1;t+=Time.deltaTime/12)
            {
                var rise=Mathf.SmoothStep(0,1,Mathf.Min(1,2*t));
                float depart=Mathf.Max(0,(t-.19f)/.81f);depart*=depart;
                helicopter.SetPositionAndRotation(pad+new Vector3(107*depart,17*rise+116*depart,-40*depart),heading*Quaternion.Euler(8*rise,18*rise,-8*rise));
                yield return null;
            }
            helicopter.gameObject.SetActive(false);
        }
        internal void RestoreProgress(Hunter h)
        {
            if(工厂大门)工厂大门.WaitForAccess=!port.Met(工厂前置) && !port.Met("P1");
            if(port.Met("P3") && 中枢奖励)中枢奖励.Restore(port.RewardState("P3"));
            if(!port.Met("P1"))return;
            finished=true;
            if(工厂大门)工厂大门.RestoreOpen();
            if(!room && 铸造场副本 && 炉心位置)LoadPit(h);
            if(room)
            {
                room.待机外壳.SetActive(false);
                if(room.炉体)room.炉体.gameObject.SetActive(false);
                room.内闸.SetActive(true);
                HypnosPort.RaiseShutter(room.内闸,内闸开启秒数,true);
                BindPitReward();
            }
            if(铸造场奖励)铸造场奖励.Restore(port.RewardState("P1"));
        }
        void BindPitReward()
        {
            if(铸造场奖励 && !铸造场奖励.奖励点 && room)
                铸造场奖励.奖励点=room.transform.Find("P1_独立奖励点");
        }
        internal void OnCompleted(string id)
        {
            if(工厂大门 && id==工厂前置)工厂大门.WaitForAccess=false;
            if(id=="P1" && 铸造场奖励){BindPitReward();铸造场奖励.TryGrant();}
            if(id=="P3" && 中枢奖励)中枢奖励.TryGrant();
        }
        void LoadPit(Hunter h)
        {
            room=Instantiate(铸造场副本,炉心位置,false);
            room.name="铸造井 · 已接通";
            room.Dress();
            h.arena.RefreshObjects();
        }
        static void Checkpoint(Hunter h,Transform t)=>h.SetCheckpoint(t.position,t.rotation);
        void CancelPit(Hunter h)
        {
            if(!room)return;
            fighting=false;
            room.gameObject.SetActive(false);
            Destroy(room.gameObject);room=null;
            h.arena.RefreshObjects();
        }
#if UNITY_EDITOR
        // Only the route simulations may rewind a running fight.
        public bool Retreat(Hunter h)
        {
            if(!h || h.health<=0)return false;
            if(fighting && room && room.炉体 && room.炉体.health>0)
            {
                CancelPit(h); h.ReturnToStreet(炉外存档点);
            }
            else if(路口 && 路口.Active)
            {
                路口.End(false);h.ReturnToStreet(路口存档点);
            }
            else return false;
            foreach(var bolt in FindObjectsByType<EnemyBolt>(FindObjectsSortMode.None))
                if(bolt.gameObject.scene==gameObject.scene)Destroy(bolt.gameObject);
            return true;
        }
#endif
        void Update()
        {
            var h=Hunter.Current;
            if(!h || h.gameObject.scene!=gameObject.scene || !h.arena || h.cinematic || Time.timeScale<=0)return;
            if(路口)
            {
                路口.ApproachOpen=路口.Active || (port.Met("B2") && port.Met(中枢训练前置) && !port.Met("P3"));
                if(路口.Active && !entered){entered=true;h.portHUD?.Cue(HunterHUD.PortCue.Signal,"P3");Checkpoint(h,路口存档点);}
                if(路口.Cleared && !port.Met("P3")){port.Finish("P3");Checkpoint(h,路口存档点);}
            }
            if(finished)return;
            if(fighting && room && !room.炉体)
            {
                fighting=false;finished=true;
                HypnosPort.RaiseShutter(room.内闸,内闸开启秒数,false);
                port.Finish("P1");Checkpoint(h,炉外存档点);
                return;
            }
            if(h.health<=0){if(fighting)CancelPit(h);return;}
            if(!工厂大门 || !port.Met(工厂前置) || !工厂大门.Opening)return;
            if(!room)LoadPit(h);
            Vector3 p=炉心位置.InverseTransformPoint(h.transform.position);
            if(!fighting && 工厂大门.FullyOpen && p.x<12.6f && p.x> -14 && Mathf.Abs(p.z)<14 && p.y<5)
            {
                fighting=true;
                Checkpoint(h,炉外存档点);
                room.Wake(h.arena);
                h.portHUD?.Cue(HunterHUD.PortCue.Furnace,"P1");
            }
        }
    }
}
