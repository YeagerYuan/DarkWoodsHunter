using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    [Serializable]
    public class LootEntry
    {
        public Item 物品;
        [Min(1)] public int 数量=12;
    }

    [AddComponentMenu("DarkWoods/搜索容器")]
    public class LootContainer : MonoBehaviour
    {
        [Range(2,8)] public int 列=4,行=4;
        [Min(.05f)] public float 每格搜索秒数=.25f;
        public List<LootEntry> 初始物资=new List<LootEntry>{new LootEntry(),new LootEntry{物品=Item.蓝弹},new LootEntry{物品=Item.急救包,数量=1}};
        public FieldPack Inventory {get;private set;}
        public int Revealed {get;private set;}
        float elapsed;
        ArenaObject supply;
        public void BeginSearch()
        {
            if(Inventory==null)
            {
                Inventory=new FieldPack(new Vector2Int(Mathf.Clamp(列,2,8),Mathf.Clamp(行,2,8)));
                supply=GetComponent<ArenaObject>();
                if(supply && supply.类型==Role.弹药桌)
                {
                    if(!supply.无限供应){Seed(Item.红弹,supply.红弹定量);Seed(Item.蓝弹,supply.蓝弹定量);}
                }
                else foreach(var entry in 初始物资) if(entry!=null)Seed(entry.物品,entry.数量);
            }
            if(supply && supply.类型==Role.弹药桌 && supply.无限供应)
                foreach(var kind in new[]{Item.红弹,Item.蓝弹})
                    if(!Inventory.items.Exists(i=>i.kind==kind))Inventory.StoreGroup(kind,60);
        }

        void Seed(Item kind,int count)
        {
            if(count>0 && !Inventory.StoreGroup(kind,count))
                Debug.LogWarning(name+" 容器空间不足，装不下 "+kind+" ×"+count,this);
        }

        public bool SearchFor(float seconds)
        {
            if(Inventory==null || Revealed>=Inventory.GearStart)return false;
            elapsed+=seconds;
            float period=Mathf.Max(.05f,每格搜索秒数);
            int step=Mathf.Min(Mathf.FloorToInt(elapsed/period),Inventory.GearStart-Revealed);
            if(step==0)return false;
            elapsed-=step*period;
            Revealed+=step;
            return true;
        }
    }
}
