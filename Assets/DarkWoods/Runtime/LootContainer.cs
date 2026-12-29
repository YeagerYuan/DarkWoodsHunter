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
        [Tooltip("可选。闭合姿态下的箱盖，沿铰链局部 X 轴打开。弹药桌留空。")]
        public Transform 箱盖;
        [Range(60,115)] public float 开盖角度=94f;
        [Range(.2f,1.2f)] public float 开盖秒数=.52f;
        public bool Opened {get;private set;}
        public bool Opening {get;private set;}
        public FieldPack Inventory {get;private set;}
        public int Revealed {get;private set;}
        internal bool Searched => Inventory != null && Revealed >= Inventory.GearStart;

        // 搜索完毕后才开放批量拾取。弹药可拆分，枪械沿用单件转移以保留弹匣。
        internal int TakeAll(FieldPack pack)
        {
            if (!Searched || Opening || pack == null || pack == Inventory) return 0;
            int moved = 0;
            foreach (var stack in Inventory.items.ToArray())
            {
                if (stack.kind is Item.红弹 or Item.蓝弹)
                {
                    int taken = pack.Add(stack.kind, stack.count, true);
                    if (taken == 0) continue;
                    stack.count -= taken;
                    if (stack.count == 0) Inventory.items.Remove(stack);
                }
                else if (!Inventory.Transfer(stack, pack, -1)) continue;
                moved++;
            }
            return moved;
        }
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

        Quaternion openedPose;
        bool supplyLid;
        internal void BindSupplyLid(Transform hinge)
        {
            箱盖=hinge;
            supplyLid=true;
            openedPose=Quaternion.AngleAxis(开盖角度,Vector3.right);
            if(Opened && !Opening)hinge.localRotation=openedPose;
        }

        // 奖励生成会预填库存。只有玩家搜索或恢复已开快照时才改变外观。
        internal void OpenLid(bool animate)
        {
            if(Opened || !箱盖 || !supply || supply.类型!=Role.搜索容器)return;
            Opened=true;
            var closed=箱盖.localRotation;
            openedPose=closed*Quaternion.AngleAxis(开盖角度,Vector3.right);
            if(animate && isActiveAndEnabled)StartCoroutine(Lift(closed,openedPose));
            else 箱盖.localRotation=openedPose;
        }

        void OnDisable()
        {
            if(!Opening)return;
            StopAllCoroutines();
            if(箱盖)箱盖.localRotation=openedPose;
            Opening=false;
        }

        System.Collections.IEnumerator Lift(Quaternion closed,Quaternion open)
        {
            Opening=true;
            float seconds=Mathf.Max(.2f,开盖秒数);
            if(supplyLid)seconds*=1.55f;
            for(float t=0;t<1;t+=Time.deltaTime/seconds)
            {
                // 先脱扣，再加速翻盖，碰到限位后回落约两度。
                float u=Mathf.Clamp01(t/.82f);
                float progress=u*u*(3-2*u)*1.024f;
                if(t>.82f)progress=Mathf.SmoothStep(1.024f,1,(t-.82f)/.18f);
                if(supplyLid)
                {
                    // 机械扣释放，重盖抬起，阻尼器在行程末端缓冲。
                    if(t<.13f)progress=.036f*Mathf.SmoothStep(0,1,t/.13f);
                    else if(t<.84f)progress=Mathf.SmoothStep(.036f,1.035f,(t-.13f)/.71f);
                    else progress=Mathf.SmoothStep(1.035f,1,(t-.84f)/.16f);
                }
                箱盖.localRotation=Quaternion.SlerpUnclamped(closed,open,progress);
                yield return null;
            }
            箱盖.localRotation=open;
            Opening=false;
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
