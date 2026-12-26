using System;
using System.Collections.Generic;
using UnityEngine;
namespace DarkWoods
{
    public enum Item { 红弹, 蓝弹, 急救包, 红枪, 蓝枪, 刀, 壹之反转, 零之顺转, 沙漠之蝎红, 沙漠之蝎蓝, 红狙, 蓝狙, 红色步枪, 蓝色步枪, 跳跃型装置, 无限弹药装置,
        巴贝奇的工业核心, 利维坦的守卫核心, 赫尔墨斯的通讯核心 }
    public static class LootItems
    {
        public static int Slot(this Item kind) => kind switch
        {
            Item.红枪 or Item.壹之反转 or Item.沙漠之蝎红 or Item.红狙 or Item.红色步枪 => 0,
            Item.蓝枪 or Item.零之顺转 or Item.沙漠之蝎蓝 or Item.蓝狙 or Item.蓝色步枪 => 1,
            Item.刀 => 2,
            _ => -1
        };
        public static string Label(this Item kind) => kind switch
        {
            Item.红枪 => "置壹算子（红）", Item.蓝枪 => "归零算子（蓝）", Item.刀 => "归零之刃",
            Item.壹之反转 => "壹之反转（红）", Item.零之顺转 => "零之顺转（蓝）",
            Item.红狙 => "远望（红）", Item.蓝狙 => "远望（蓝）",
            Item.沙漠之蝎红 => "沙漠之蝎（红）", Item.沙漠之蝎蓝 => "沙漠之蝎（蓝）",
            _ => kind.ToString()
        };
    }
    [Serializable] public class Stack
    {
        public Item kind;
        public int cell,count;
        public int rounds = -1;
        public bool vertical;
        public Vector2Int Size => FieldGear.Footprint(kind,vertical);
    }
    public class FieldPack
    {
        public readonly List<Stack> items=new List<Stack>();
        public readonly Vector2Int tactical,storage;
        public int StorageStart=>tactical.x*tactical.y;
        public int GearStart=>StorageStart+storage.x*storage.y;
        public FieldPack(PlayerBalance b, bool bladeOnly=false, int initialMedkits=0, bool useStartingGuns=true)
        {
            tactical=Vector2Int.Max(Vector2Int.one,b.战术区);storage=Vector2Int.Max(Vector2Int.one,b.仓储区);
            if(!bladeOnly)
            {
                var red=useStartingGuns ? (Item)b.默认红色枪械 : Item.红枪;
                var blue=useStartingGuns ? (Item)b.默认蓝色枪械 : Item.蓝枪;
                items.Add(new Stack{kind=red.Slot()==0?red:Item.红枪,cell=GearStart,count=1});
                items.Add(new Stack{kind=blue.Slot()==1?blue:Item.蓝枪,cell=GearStart+1,count=1});
            }
            items.Add(new Stack{kind=Item.刀,cell=GearStart+2,count=1});
            if(bladeOnly)return;
            Add(Item.红弹,b.每色初始备弹,true);Add(Item.蓝弹,b.每色初始备弹,true);
            if(initialMedkits>0)Add(Item.急救包,initialMedkits,true,true);
        }
        public bool Tactical(Stack s)=>s.cell<StorageStart;
        int Zone(int c)=>c<StorageStart?0:c<GearStart?1:2;
        RectInt Bounds(int cell,Vector2Int size)
        {
            int zone=Zone(cell), local=cell-(zone==0?0:zone==1?StorageStart:GearStart);
            int width=zone==0?tactical.x:zone==1?storage.x:7;
            return new RectInt(local%width,local/width,size.x,size.y);
        }
        public Stack At(int c)=>items.Find(s=>Zone(s.cell)==Zone(c)&&Bounds(s.cell,s.Size).Contains(Bounds(c,Vector2Int.one).position));
        readonly Stack[] selected = new Stack[3];
        public static int Channel(int offset) => offset == 2 ? 2 : offset < 2 ? offset : (offset - 3) % 2;
        public Stack Equipped(int slot)
        {
            if ((uint)slot > 2) return null;
            Stack entry = selected[slot];
            if (entry != null && entry.cell >= GearStart && items.Contains(entry) && entry.kind.Slot()==slot) return entry;
            selected[slot] = null;
            foreach(var s in items)
                if(s.cell>=GearStart && s.kind.Slot()==slot && (selected[slot]==null || s.cell<selected[slot].cell))
                    selected[slot]=s;
            return selected[slot];
        }
        public bool ChooseCell(int slot, int cell)
        {
            if ((uint)slot > 2 || cell < GearStart) return false;
            var item = At(cell);
            if (item == null || item.kind.Slot() != slot) return false;
            selected[slot] = item;
            return true;
        }
        public bool Cycle(int slot, int direction=1)
        {
            var current = Equipped(slot);
            if (current==null || slot==2) return false;
            for(int i=1;i<7;i++)
            {
                int next=(current.cell-GearStart+7+(direction<0?-i:i))%7;
                if(Channel(next)!=slot)continue;
                var item=At(GearStart+next);
                if(item!=null){selected[slot]=item;return true;}
            }
            return false;
        }
        public bool PickUp(Item kind,int count) => PickUp(kind, count, false, out _, out _);
        public bool PickUp(Item kind,int count,bool preferTactical,out bool equippedNow,out bool storedInBag)
        {
            equippedNow=false; storedInBag=false;
            int slot=kind.Slot();
            if(count==1 && slot>=0 && Equipped(slot)==null)
            {
                items.Add(new Stack{kind=kind,cell=GearStart+slot,count=1});
                equippedNow=true;
                return true;
            }
            if(preferTactical && slot<0 && StoreInZone(kind,count,0,StorageStart))
                return true;
            if(StoreGroup(kind,count))
            {
                storedInBag=true;
                return true;
            }
            return false;
        }
        bool StoreInZone(Item kind,int count,int start,int end,bool vertical=false,int rounds=-1)
        {
            if (count <= 0 || end <= start) return false;
            int left = count;
            var merges = new List<(Stack stack,int amount)>();
            var placed = new List<Stack>();
            if ((int)kind < 2)
                foreach (var stack in items)
                {
                    if (stack.kind != kind || stack.cell < start || stack.cell >= end) continue;
                    int take = Mathf.Min(left,60-stack.count);
                    if (take > 0) { merges.Add((stack,take)); left -= take; }
                }
            for (int cell=start; left>0 && cell<end; cell++)
            {
                var item = new Stack { kind=kind,cell=cell,count=Mathf.Min(left,(int)kind<2?60:1),vertical=vertical, rounds=rounds };
                bool Available()
                {
                    if (!Fits(item,cell)) return false;
                    var bounds = Bounds(cell,item.Size);
                    return !placed.Exists(other => Bounds(other.cell,other.Size).Overlaps(bounds));
                }
                if (!Available())
                {
                    if (item.Size.x==item.Size.y) continue;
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
        public bool QuickMoveZone(Stack s)
        {
            if(s==null || !items.Contains(s))return false;
            int z=Zone(s.cell);
            if(z==2)
            {
                if(!StoreInZone(s.kind,s.count,StorageStart,GearStart,s.vertical,s.rounds))return false;
                items.Remove(s);return true;
            }
            int weaponSlot=s.kind.Slot();
            if(weaponSlot>=0 && z!=2)
            {
                for(int i=0;i<7;i++)
                    if(Channel(i)==weaponSlot && At(GearStart+i)==null && Move(s,GearStart+i))return true;
                var eq=Equipped(weaponSlot);
                if(eq!=null && Move(s,eq.cell))return true;
            }
            int targetStart=z==0?StorageStart:0;
            int targetEnd=z==0?GearStart:StorageStart;
            if(!StoreInZone(s.kind,s.count,targetStart,targetEnd,s.vertical,s.rounds))return false;
            items.Remove(s);
            return true;
        }
        internal bool Fits(Stack s,int c)
        {
            if(c<0||c>=GearStart+7)return false;
            int z=Zone(c);
            if(z==2)
            {
                int slot=s.kind.Slot();
                if (slot<0 || Channel(c-GearStart)!=slot) return false;
            }
            var b=Bounds(c,s.Size);var limit=z==0?tactical:z==1?storage:new Vector2Int(7,1);
            return b.xMax<=limit.x && b.yMax<=limit.y && !items.Exists(i=>i!=s&&Zone(i.cell)==z&&Bounds(i.cell,i.Size).Overlaps(b));
        }
        public bool Move(Stack s,int c)
        {
            if(s==null || !items.Contains(s) || c<0 || c>=GearStart+7)return false;
            var other=At(c);
            if(other!=null && other!=s && (c>=GearStart || s.cell>=GearStart)
                && s.kind.Slot()>=0 && s.kind.Slot()==other.kind.Slot()
                && s.Size==Vector2Int.one && other.Size==Vector2Int.one)
            {
                int slot=s.kind.Slot();
                var active=Equipped(slot);
                int from=s.cell;
                other.cell=from; s.cell=c;
                if(c>=GearStart && active==other) selected[slot]=s;
                else if(from>=GearStart && c<GearStart && active==s) selected[slot]=other;
                return true;
            }
            if(other!=null&&other!=s&&other.kind==s.kind&&(int)s.kind<2)
            {int n=Mathf.Min(s.count,60-other.count);other.count+=n;s.count-=n;if(s.count==0)items.Remove(s);return n>0;}
            if(!Fits(s,c))return false;s.cell=c;return true;
        }
        public bool Rotate(Stack s){if(s==null||s.Size.x==s.Size.y)return false;s.vertical=!s.vertical;if(Fits(s,s.cell))return true;s.vertical=!s.vertical;return false;}
        public int Add(Item kind,int count,bool preferTactical=false, bool onlyPreferred=false)
        {
            int left=count;
            foreach(int zone in (preferTactical?new[]{0,1}:new[]{1,0}))
            {
                if(onlyPreferred && zone!=(preferTactical?0:1))break;
                int min=zone==0?0:StorageStart,max=zone==0?StorageStart:GearStart;
                if((int)kind<2)foreach(var stack in items){if(stack.kind!=kind||Zone(stack.cell)!=zone)continue;int n=Mathf.Min(left,60-stack.count);stack.count+=n;left-=n;}
                for(int cell=min;cell<max&&left>0;cell++){var entry=new Stack{kind=kind,cell=cell,count=Mathf.Min(left,(int)kind<2?60:1)};if(!Fits(entry,cell)){if(entry.Size.x==entry.Size.y)continue;entry.vertical=true;if(!Fits(entry,cell))continue;}items.Add(entry);left-=entry.count;}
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
        public bool StoreGroup(Item kind,int count,bool vertical=false,int revealed=int.MaxValue,int rounds=-1)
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
                var item = new Stack { kind=kind,cell=cell,count=Mathf.Min(left,(int)kind<2?60:1),vertical=vertical, rounds=rounds };
                bool Available()
                {
                    if (!Fits(item,cell) || !Visible(item,end)) return false;
                    var bounds = Bounds(cell,item.Size);
                    return !placed.Exists(other => Bounds(other.cell,other.Size).Overlaps(bounds));
                }
                if (!Available())
                {
                    if (item.Size.x==item.Size.y) continue;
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
            if (item==null || destination==null || !items.Contains(item)) return false;
            if (target < 0)
            {
                if (!destination.StoreGroup(item.kind,item.count,item.vertical,revealed,item.rounds)) return false;
            }
            else
            {
                var copy = new Stack {kind=item.kind,count=item.count,vertical=item.vertical,rounds=item.rounds,cell=target};
                if (revealed!=int.MaxValue && !destination.Visible(copy,revealed)) return false;
                var other=destination.At(target);
                if (other!=null)
                {
                    if ((int)item.kind>=2 || other.kind!=item.kind) return false;
                    int n = Mathf.Min(item.count, 60 - other.count);
                    if (n <= 0) return false;
                    other.count += n;
                    item.count -= n;
                    if (item.count == 0) items.Remove(item);
                    return true;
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
        public int CountStorage(Item kind){int total=0;foreach(var s in items)if(s.cell>=StorageStart&&s.cell<GearStart&&s.kind==kind)total+=s.count;return total;}
        public int Spend(Item kind,int amount)
        {
            int left=amount;for(int i=items.Count-1;i>=0&&left>0;i--){var s=items[i];if(!Tactical(s)||s.kind!=kind)continue;int n=Mathf.Min(left,s.count);s.count-=n;left-=n;if(s.count==0)items.RemoveAt(i);}return amount-left;
        }
    }
}
