using System;
using System.Collections.Generic;
using UnityEngine;
namespace DarkWoods
{
    public enum Item { 红弹, 蓝弹, 急救包, 红枪, 蓝枪, 刀, 壹之反转, 零之顺转, 沙漠之蝎红, 沙漠之蝎蓝 }
    public static class LootItems
    {
        public static int Slot(this Item kind) => kind switch
        {
            Item.红枪 or Item.壹之反转 or Item.沙漠之蝎红 => 0,
            Item.蓝枪 or Item.零之顺转 or Item.沙漠之蝎蓝 => 1,
            Item.刀 => 2,
            _ => -1
        };
        public static string Label(this Item kind) => kind switch
        {
            Item.红枪 => "赤焰手枪", Item.蓝枪 => "蓝弧手枪", Item.刀 => "战斗刀",
            Item.沙漠之蝎红 => "沙漠之蝎（红）", Item.沙漠之蝎蓝 => "沙漠之蝎（蓝）",
            _ => kind.ToString()
        };
    }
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
        public Stack Equipped(int slot) => items.Find(item => item.cell >= GearStart && item.kind.Slot() == slot);
        bool Fits(Stack s,int c)
        {
            if(c<0||c>=GearStart+3)return false;
            int z=Zone(c);
            if(z==2)
            {
                int slot=s.kind.Slot();
                if (slot<0 || (c==GearStart+2)!=(slot==2)) return false;
                var equipped=Equipped(slot);
                if (equipped!=null && equipped!=s) return false;
            }
            var b=Bounds(c,s.Size);var limit=z==0?tactical:z==1?storage:new Vector2Int(3,1);
            return b.xMax<=limit.x && b.yMax<=limit.y && !items.Exists(i=>i!=s&&Zone(i.cell)==z&&Bounds(i.cell,i.Size).Overlaps(b));
        }
        public bool Move(Stack s,int c)
        {
            if(s==null)return false;
            var other=At(c);
            if(other!=null && c>=GearStart && s.cell<GearStart && s.kind.Slot()>=0 && s.kind.Slot()==other.kind.Slot())
            {
                other.cell=s.cell; s.cell=c; return true;
            }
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
        internal FieldPack(Vector2Int grid)
        {
            tactical = Vector2Int.zero;
            storage = grid;
        }

        internal bool Visible(Stack item, int revealed)
        {
            int width = storage.x;
            return item.cell + item.Size.x - 1 + (item.Size.y - 1) * width < revealed;
        }

        // Plan the whole transfer before changing either inventory.
        public bool StoreGroup(Item kind,int count,bool vertical=false,int revealed=int.MaxValue)
        {
            if (count <= 0) return false;
            int left = count;
            var merges = new List<(Stack stack,int amount)>();
            var placed = new List<Stack>();
            int end = Mathf.Min(GearStart,revealed);
            if ((int)kind < 2)
                foreach (var stack in items)
                {
                    if (stack.kind != kind || stack.cell < StorageStart || stack.cell >= end) continue;
                    int take = Mathf.Min(left,60-stack.count);
                    if (take > 0) { merges.Add((stack,take)); left -= take; }
                }
            for (int cell=StorageStart; left>0 && cell<end; cell++)
            {
                var item = new Stack { kind=kind,cell=cell,count=Mathf.Min(left,(int)kind<2?60:1),vertical=vertical };
                bool Available()
                {
                    if (!Fits(item,cell) || !Visible(item,end)) return false;
                    var bounds = Bounds(cell,item.Size);
                    return !placed.Exists(other => Bounds(other.cell,other.Size).Overlaps(bounds));
                }
                if (!Available())
                {
                    if (kind!=Item.急救包) continue;
                    item.vertical=!item.vertical;
                    if (!Available()) continue;
                }
                placed.Add(item); left -= item.count;
            }
            if (left != 0) return false;
            foreach (var merge in merges) merge.stack.count += merge.amount;
            items.AddRange(placed);
            return true;
        }

        public bool Transfer(Stack item, FieldPack destination,int target,int revealed=int.MaxValue)
        {
            if (item==null || !items.Contains(item)) return false;
            if (target < 0)
            {
                if (!destination.StoreGroup(item.kind,item.count,item.vertical,revealed)) return false;
            }
            else
            {
                var copy = new Stack {kind=item.kind,count=item.count,vertical=item.vertical,cell=target};
                if (revealed!=int.MaxValue && !destination.Visible(copy,revealed)) return false;
                var other=destination.At(target);
                if (other!=null)
                {
                    if ((int)item.kind>=2 || other.kind!=item.kind || other.count+item.count>60) return false;
                    other.count+=item.count;
                }
                else
                {
                    if (!destination.Fits(copy,target)) return false;
                    destination.items.Add(copy);
                }
            }
            items.Remove(item);
            return true;
        }
        public int Count(Item kind){int total=0;foreach(var s in items)if(Tactical(s)&&s.kind==kind)total+=s.count;return total;}
        public int Spend(Item kind,int amount)
        {
            int left=amount;for(int i=items.Count-1;i>=0&&left>0;i--){var s=items[i];if(!Tactical(s)||s.kind!=kind)continue;int n=Mathf.Min(left,s.count);s.count-=n;left-=n;if(s.count==0)items.RemoveAt(i);}return amount-left;
        }
    }
}
