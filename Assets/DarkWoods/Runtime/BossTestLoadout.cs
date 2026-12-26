#if UNITY_EDITOR
using UnityEngine;
namespace DarkWoods
{
    [System.Serializable]
    public sealed class BossTestLoadout
    {
        public const int MaxInitialHealth=5000;
        public int health=100, red=120, blue=120, kits=2, phase=1;
        public bool unlimited,jump;
        public Item[] guns={Item.红枪,Item.蓝枪,(Item)(-1),(Item)(-1),(Item)(-1),(Item)(-1)};
        public Item[] cargo=System.Array.Empty<Item>();

        public FieldPack Build(PlayerBalance balance)
        {
            var pack=new FieldPack(balance,true);
            for(int i=0;i<6;i++)
            {
                if(guns[i].Slot()!=i%2)continue;
                pack.items.Add(new Stack{kind=guns[i],count=1,cell=pack.GearStart+i+(i>=2?1:0)});
            }
            bool Equip(Item item,int n)=>n<=0 || pack.Add(item,n,true,true)==n;
            if(!Equip(Item.无限弹药装置,unlimited?1:0) || !Equip(Item.跳跃型装置,jump?1:0)
                || !Equip(Item.急救包,kits) || !Equip(Item.红弹,red) || !Equip(Item.蓝弹,blue))return null;
            foreach(var item in cargo)if(pack.Add(item,1,false,true)!=1)return null;
            return pack;
        }
    }

    public partial class DevDebugController
    {
        public bool TestAtTerminal(int id,BossTestLoadout profile)
        {
            if(!CanTravel || !Port || !District || !Port.UsesWhale || (uint)id>=3)return false;
            if(id==2 && (!District.路口 || !District.路口.isActiveAndEnabled || !District.路口.街区战))
            {
                Debug.LogError("交通中枢试战无法开始，请检查港区的「路口」引用及「街区战」设置。",District);
                return false;
            }
            var terminal=Port.bossTerminals[id];
            if(!terminal)return false;
            var pack=profile.Build(h.balance);
            if(pack==null)return false;
            PrepareTravel();
            if(id==0)Port.Finish(District.工厂前置);
            if(id==1)Port.Finish(Port.DevShip.前提);
            if(id==2){Port.Finish("B2");Port.Finish(District.中枢训练前置);}
            var mark=terminal.复活位置;
            h.DevPosition(mark.position,mark.eulerAngles.y,true);
            h.SetCheckpoint(mark.position,mark.rotation);
            h.pack=pack;
            h.slot=pack.Equipped(0)!=null?0:pack.Equipped(1)!=null?1:2;
            h.SyncGuns();
            District.BeginTerminalTest(h,id,profile);
            h.SaveSupplies();
            return true;
        }
    }

    public sealed partial class PortDistrict
    {
        internal int testBoss=-1,testStage;
        int stageAppliedTo;
        float normalMaxHealth;

        internal void BeginTerminalTest(Hunter player,int id,BossTestLoadout profile)
        {
            testBoss=id;
            testStage=Mathf.Max(0,profile.phase-1);
            // Hunter.Awake 已复制玩家配置。仅调整这份运行时副本，血条、治疗与重生沿用同一上限。
            normalMaxHealth=player.balance.生命上限;
            player.health=Mathf.Clamp(profile.health,1,BossTestLoadout.MaxInitialHealth);
            player.balance.生命上限=Mathf.Max(normalMaxHealth,player.health);
        }

        internal void EndTerminalTest(Hunter player)
        {
            if(testBoss<0)return;
            player.balance.生命上限=normalMaxHealth;
            player.health=Mathf.Min(player.health,normalMaxHealth);
            testBoss=-1;
            testStage=stageAppliedTo=0;
        }

        void ApplyTestStage()
        {
            if(testStage<=0)return;
            if(testBoss==0 && fighting && room && room.炉体 && room.炉体.MaxLife>1 && !room.炉体.FurnacePlaying && stageAppliedTo!=room.炉体.GetInstanceID())
            {
                stageAppliedTo=room.炉体.GetInstanceID();
                room.炉体.DevPillar(Mathf.Min(testStage,room.炉体.data.阶段.Length),-1);
            }
        }
    }
}
#endif
