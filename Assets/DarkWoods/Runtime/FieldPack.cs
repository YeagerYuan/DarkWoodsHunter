using System;
using System.Collections.Generic;
using UnityEngine;
namespace DarkWoods
{
    public enum Item { 红弹, 蓝弹, 急救包, 红枪, 蓝枪, 刀 }
    [Serializable] public class Stack
    {
        public Item kind;
        public int cell,count;
        public bool vertical;
        public Vector2Int Size => kind==Item.急救包 ? (vertical?new Vector2Int(1,2):new Vector2Int(2,1)) : Vector2Int.one;
    }
    public class FieldPack
    {
        public readonly List<Stack> items=new List<Stack>();
        public readonly Vector2Int tactical,storage;
        public int StorageStart=>tactical.x*tactical.y;
        public int GearStart=>StorageStart+storage.x*storage.y;
        public FieldPack(PlayerBalance b)
        {
            tactical=Vector2Int.Max(Vector2Int.one,b.战术区);storage=Vector2Int.Max(Vector2Int.one,b.仓储区);
            for(int i=0;i<3;i++)items.Add(new Stack{kind=(Item)(i+3),cell=GearStart+i,count=1});
            Add(Item.红弹,b.每色初始备弹,true);Add(Item.蓝弹,b.每色初始备弹,true);
        }
        public bool Tactical(Stack s)=>s.cell<StorageStart;
        int Zone(int c)=>c<StorageStart?0:c<GearStart?1:2;
        RectInt Bounds(int cell,Vector2Int size)
        {
            int zone=Zone(cell), local=cell-(zone==0?0:zone==1?StorageStart:GearStart);
            int width=zone==0?tactical.x:zone==1?storage.x:3;
            return new RectInt(local%width,local/width,size.x,size.y);
        }
        public Stack At(int c)=>items.Find(s=>Zone(s.cell)==Zone(c)&&Bounds(s.cell,s.Size).Contains(Bounds(c,Vector2Int.one).position));
        bool Fits(Stack s,int c)
        {
            if(c<0||c>=GearStart+3)return false;
            int z=Zone(c);
            if(z==2 && (c==GearStart+2?s.kind!=Item.刀:s.kind!=Item.红枪 && s.kind!=Item.蓝枪))return false;
            if(z<2 && s.kind==Item.刀)return false;
            var b=Bounds(c,s.Size);var limit=z==0?tactical:z==1?storage:new Vector2Int(3,1);
            return b.xMax<=limit.x && b.yMax<=limit.y && !items.Exists(i=>i!=s&&Zone(i.cell)==z&&Bounds(i.cell,i.Size).Overlaps(b));
        }
        public bool Move(Stack s,int c)
        {
            if(s==null)return false;
            var other=At(c);
            if(other!=null&&other!=s&&other.kind==s.kind&&(int)s.kind<2)
            {int n=Mathf.Min(s.count,60-other.count);other.count+=n;s.count-=n;if(s.count==0)items.Remove(s);return n>0;}
            if(!Fits(s,c))return false;s.cell=c;return true;
        }
        public bool Rotate(Stack s){if(s==null||s.kind!=Item.急救包)return false;s.vertical=!s.vertical;if(Fits(s,s.cell))return true;s.vertical=!s.vertical;return false;}
        public int Add(Item kind,int count,bool preferTactical=false, bool onlyPreferred=false)
        {
            int left=count;
            foreach(int zone in (preferTactical?new[]{0,1}:new[]{1,0}))
            {
                if(onlyPreferred && zone!=(preferTactical?0:1))break;
                int min=zone==0?0:StorageStart,max=zone==0?StorageStart:GearStart;
                if((int)kind<2)foreach(var stack in items){if(stack.kind!=kind||Zone(stack.cell)!=zone)continue;int n=Mathf.Min(left,60-stack.count);stack.count+=n;left-=n;}
                for(int cell=min;cell<max&&left>0;cell++){var entry=new Stack{kind=kind,cell=cell,count=Mathf.Min(left,(int)kind<2?60:1)};if(!Fits(entry,cell))continue;items.Add(entry);left-=entry.count;}
            }
            return count-left;
        }
        public int Count(Item kind){int total=0;foreach(var s in items)if(Tactical(s)&&s.kind==kind)total+=s.count;return total;}
        public int Spend(Item kind,int amount)
        {
            int left=amount;for(int i=items.Count-1;i>=0&&left>0;i--){var s=items[i];if(!Tactical(s)||s.kind!=kind)continue;int n=Mathf.Min(left,s.count);s.count-=n;left-=n;if(s.count==0)items.RemoveAt(i);}return amount-left;
        }
    }
}
