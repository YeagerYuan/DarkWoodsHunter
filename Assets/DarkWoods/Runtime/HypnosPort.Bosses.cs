using UnityEngine;

namespace DarkWoods
{
    public sealed partial class HypnosPort
    {
        public bool ReadyForTest=>live && bossTerminals[0] && bossTerminals[1] && bossTerminals[2];
        internal bool UsesWhale => gameObject.scene.name=="修普诺斯港";
        internal readonly MemoryTerminal[] bossTerminals=new MemoryTerminal[3];
        Leviathan whale;
        Vector3 deck;
        GameObject bridgeWall;
        bool whaleIntroduced;
        Coroutine whaleWarmup;

        void SetUpBossRoute()
        {
            if(!UsesWhale || !TryGetComponent<PortDistrict>(out var district))return;
            var ship=System.Array.Find(遭遇,r=>r.编号=="P2W");
            ship.标题="利维坦";
            deck=ship.触发区.中心.position+new Vector3(0,-1.2f,2);
            LeviathanDeck.Install(transform,deck);
            whaleWarmup=StartCoroutine(MarineRig.Prepare("LV01"));
            SetGuns(0);
            InstallTestStations();
        }

        internal void InstallTestStations()
        {
            if(!DebugPlay.Enabled || !UsesWhale || bossTerminals[0] || !TryGetComponent<PortDistrict>(out var district))return;
            var template=System.Array.Find(记忆体,t=>t && t.复活位置 && t.屏幕);
            if(!template){Debug.LogError("缺少记忆体电脑原型",this);return;}
            void Station(int id,string title,Vector3 point,Quaternion rotation)
            {
                var terminal=Instantiate(template,point+rotation*Vector3.right*1.55f,
                    rotation*Quaternion.Euler(0,-90,0),transform);
                terminal.name="战前记忆体 · "+title;
                terminal.复活位置.SetPositionAndRotation(point+Vector3.up*.045f,rotation);
                bossTerminals[id]=terminal;
            }
            Station(0,"巴贝奇",district.炉外存档点.position-Vector3.up*.09f,district.炉外存档点.rotation);
            Station(1,"利维坦",deck-Vector3.right*22,Quaternion.Euler(0,90,0));
            Station(2,"交通中枢",district.路口存档点.position-Vector3.up*.12f,district.路口存档点.rotation);
        }

        void StartWhale(Room room)
        {
            if(whale)return;
            active=room;
            var obj=new GameObject("利维坦 · 外海");
            obj.transform.SetParent(transform,false);
            obj.transform.position=deck;
            whale=obj.AddComponent<Leviathan>();
            whale.BindPort(hero.arena.library.港区利维坦);
            whale.showArrival=!whaleIntroduced;
            whale.rigWarmup=whaleWarmup;
            whaleIntroduced=true;
#if UNITY_EDITOR
            if(TryGetComponent<PortDistrict>(out var district) && district.testBoss==1)
            {
                whale.startPhase=district.testStage;
                district.testStage=0;
            }
#endif
            whale.白模材质=hero.arena.library.利维坦白模;
            hero.arena.Whale=whale;
            bridgeWall=BossBoundary.Wall(transform,deck-Vector3.right*16.65f,Quaternion.identity,new Vector3(.45f,16,76));
            whale.BridgeWall=bridgeWall.GetComponent<Collider>();
            // 同一处战败回程点不依赖试战用的实体电脑。
            hero.SetCheckpoint(deck-Vector3.right*22+Vector3.up*.045f,Quaternion.Euler(0,90,0));
            hero.portHUD?.Cue(HunterHUD.PortCue.Deck,"P2");
        }

        void EndWhale(bool won)
        {
            if(!whale)return;
            hero.arena.Whale=null;
            whale.gameObject.SetActive(false);
            Destroy(whale.gameObject);
            whale=null;
            bridgeWall.SetActive(false);
            Destroy(bridgeWall);
            active=null;
            if(won){Finish("P2W");Finish("P2");}
        }
    }

    internal static class BossBoundary
    {
        internal static GameObject Wall(Transform parent,Vector3 ground,Quaternion rotation,Vector3 size)
        {
            var wall=new GameObject("首领战 · 封锁来路");
            wall.transform.SetParent(parent,false);
            wall.transform.SetPositionAndRotation(ground+Vector3.up*(size.y*.5f-1),rotation);
            wall.AddComponent<BoxCollider>().size=size;
            return wall;
        }
    }
}
