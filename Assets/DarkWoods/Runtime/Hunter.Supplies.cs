using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    public partial class Hunter
    {
        readonly List<Stack> supplySave = new();
        readonly List<Stack> pendingSupplies = new();
        readonly Dictionary<Stack,int> savedRounds = new();
        bool hasSupplySave;
        float nextSupplyRetry;

        static bool Consumable(Stack item) => item.kind is Item.红弹 or Item.蓝弹 or Item.急救包;
        static Stack CopySupply(Stack s) => new(){kind=s.kind,cell=s.cell,count=s.count,vertical=s.vertical};

        // Automatic transit markers may move the respawn pose without changing a terminal's inventory save.
        internal void SaveSupplies()
        {
            if(pack==null)return;
            hasSupplySave=true;
            supplySave.Clear();
            savedRounds.Clear();
            for(int i=0;i<2;i++)SaveRounds(i);
            foreach(var item in pack.items)
            {
                if(Consumable(item))supplySave.Add(CopySupply(item));
                else if(item.kind.Slot() is 0 or 1)savedRounds[item]=item.rounds;
            }
            foreach(var item in pendingSupplies)supplySave.Add(CopySupply(item));
        }

        internal void RestoreSupplies()
        {
            if(!hasSupplySave || pack==null)return;
            pack.items.RemoveAll(Consumable);
            foreach(var item in pack.items)
                if(savedRounds.TryGetValue(item,out int rounds))item.rounds=rounds;
            loaded[0]=loaded[1]=null;
            magazine[0]=magazine[1]=0;
            SyncGuns();
            pendingSupplies.Clear();
            foreach(var saved in supplySave)
            {
                var item=CopySupply(saved);
                if(pack.Fits(item,item.cell))pack.items.Add(item);
                else pendingSupplies.Add(item);
            }
            nextSupplyRetry=0;
            RetrySupplies();
        }

        // New permanent gear takes priority. Keep any excess until there is room again.
        void RetrySupplies()
        {
            if(pendingSupplies.Count==0 || Time.time<nextSupplyRetry)return;
            nextSupplyRetry=Time.time+.5f;
            for(int i=pendingSupplies.Count-1;i>=0;i--)
            {
                var item=pendingSupplies[i];
                item.count-=pack.Add(item.kind,item.count,pack.Tactical(item));
                if(item.count==0)pendingSupplies.RemoveAt(i);
            }
        }
    }
}
