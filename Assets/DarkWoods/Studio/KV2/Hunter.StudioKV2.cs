using UnityEngine;
using DarkWoods.Studio;

namespace DarkWoods
{
    public partial class Hunter
    {
        // Both channels share one first-person rig. Only the studio grants a preview rifle.
        StudioKV2 kv2;
        int studioRenderer=-1;
        internal bool StudioUpright { get; set; }=true;
        internal float StudioCrouch=>crouch;
        internal float StudioDraw=>Mathf.Clamp01((Time.time-equipStart)/Mathf.Max(.01f,equipEnd-equipStart));
        internal bool HasKV2=>kv2 && held==kv2.gameObject;
        internal string StudioAction=>HasKV2 && !ThirdPersonPreview ? kv2.ActionName : "";

        // Select a spare blue equipment cell. The original blue sidearm, rounds and Q cycle survive.
        bool ChooseStudioRifle()
        {
            var gun=pack.items.Find(s=>s.cell>=pack.GearStart && s.kind==Item.蓝色步枪);
            if(gun==null)
            {
                for(int i=1;i<7;i++)
                {
                    if(FieldPack.Channel(i)!=1 || pack.At(pack.GearStart+i)!=null)continue;
                    gun=new Stack{kind=Item.蓝色步枪,count=1,cell=pack.GearStart+i};
                    pack.items.Add(gun);
                    break;
                }
            }
            return gun!=null && pack.ChooseCell(1,gun.cell);
        }

        void PrepareStudioPlayer()
        {
            // A freshly opened scene may update at t=0, before any key was pressed.
            jumpBufferUntil=slideBufferUntil=float.NegativeInfinity;
            if(ChooseStudioRifle())slot=1;
        }

        internal void SelectStudioRifle()
        {
            if(!InStudio || (HasKV2 && slot==1) || Healing || !ChooseStudioRifle())return;
            if(slot==1)Draw();
            else Select(1);
        }

        internal void CycleStudioSidearm()
        {
            if(!InStudio || Healing)return;
            if(!pack.Cycle(1)){ SetSlotWeapon(1,Item.蓝枪);return; }
            if(slot==1)Draw();
            else Select(1);
        }

        internal void ApplyStudioRenderer(int index)
        {
            studioRenderer=index;
            if(kv2)kv2.SetRenderer(index);
        }

        bool TryEquipKV2()
        {
            if(!kv2)
            {
                kv2=StudioKV2.Create(this,weaponMount);
                if(kv2 && studioRenderer>=0)kv2.SetRenderer(studioRenderer);
            }
            if(!kv2)return false;
            held=kv2.gameObject;
            kv2.Equip();
            return true;
        }

        void ReleaseHeldView()
        {
            if(HasKV2)held.SetActive(false);
            else if(held)Destroy(held);
            held=null;
        }
    }
}
