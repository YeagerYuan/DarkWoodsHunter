using UnityEngine;
using DarkWoods.Studio;

namespace DarkWoods
{
    public partial class Hunter
    {
        // 这两关额外复用摄影棚的手枪、狙击枪和命中反馈。刀具与步枪按装备类型选择。
        internal bool CampaignFirstPerson { get; private set; }
        internal StudioRange combatImpact { get; private set; }

        void SetupCampaignView()
        {
            CampaignFirstPerson = Prologue || arena.gameObject.scene.path == "Assets/DarkWoods/Game/Scenes/修普诺斯港.unity";
            if (!CampaignFirstPerson) return;
            combatImpact = arena.GetComponent<StudioRange>();
            if (!combatImpact) combatImpact = arena.gameObject.AddComponent<StudioRange>();
            combatImpact.OpenCombat(this);
        }

        StudioKV2 studioRifle,studioPistol,studioSniper,studioKnife;
        int studioRenderer=-1;
        internal bool StudioCarryOnMove { get; set; }
        internal bool StudioUpright { get; set; }=true;
        internal bool StudioUseCarry=>IsSprinting ? !StudioUpright : StudioCarryOnMove;
        internal float StudioCrouch=>crouch;
        internal float StudioDraw=>Mathf.Clamp01((Time.time-equipStart)/Mathf.Max(.01f,equipEnd-equipStart));
        internal bool HasStudioRifle=>studioRifle && held==studioRifle.gameObject;
        internal bool HasStudioPistol=>studioPistol && held==studioPistol.gameObject;
        internal bool HasStudioSniper=>studioSniper && held==studioSniper.gameObject;
        internal bool HasStudioWeapon=>HasStudioRifle || HasStudioPistol || HasStudioSniper;
        // Firearm HUD, tracers and aim logic must stay off while the knife is equipped.
        internal StudioKnifeMotion StudioKnife=>studioKnife && held==studioKnife.gameObject ? studioKnife.Knife : null;
        internal bool HasStudioOverlay=>HasStudioWeapon || StudioKnife!=null;
        StudioKV2 ActiveStudioWeapon=>HasStudioSniper?studioSniper:HasStudioPistol?studioPistol:studioRifle;
        internal KV5RMotion StudioSniper=>HasStudioSniper && !ThirdPersonPreview ? studioSniper.Sniper : null;
        internal bool WantsStudioAim=>StudioSniper!=null && !Frozen && !wheel && !Equipping &&
            !Sliding && !Healing && reloadEnd<=0 && A("Guard").IsPressed();
        internal bool HasReloadAnimation=>HasStudioWeapon && !ThirdPersonPreview;
        internal float ReloadDuration(bool empty)=>HasReloadAnimation
            ? ActiveStudioWeapon.ReloadTime(empty)
            : empty ? Weapon.emptyReload : Weapon.reload;
        internal string StudioAction=>ThirdPersonPreview || !held || !held.activeInHierarchy ? "" :
            HasStudioWeapon ? ActiveStudioWeapon.ActionName : StudioKnife?.Label ?? "";

        // Keep the original red Orchid / U framing preview as an explicit choice.
        bool previewOrchid;

        bool ChooseStudioCell(Item kind)
        {
            int channel=kind.Slot();
            var gun=pack.items.Find(s=>s.cell>=pack.GearStart && s.kind==kind);
            if(gun!=null)return pack.ChooseCell(channel,gun.cell);

            // A sidearm may have been replaced by a mass weapon or an SMG.
            // Restore just that cell, never the current rifle or its magazine.
            if(kind is Item.红枪 or Item.蓝枪)
            {
                var spare=pack.items.Find(s=>s.cell>=pack.GearStart && s.kind.Slot()==channel
                    && s.kind is Item.壹之反转 or Item.零之顺转 or Item.沙漠之蝎红 or Item.沙漠之蝎蓝);
                if(spare!=null)
                {
                    if(!pack.ChooseCell(channel,spare.cell))return false;
                    SyncGuns();
                    SetSlotWeapon(channel,kind);
                    return true;
                }
            }
            for(int i=0;i<7;i++)
            {
                if(FieldPack.Channel(i)!=channel || pack.At(pack.GearStart+i)!=null)continue;
                var entry=new Stack{kind=kind,count=1,cell=pack.GearStart+i};
                pack.items.Add(entry);
                return pack.ChooseCell(channel,entry.cell);
            }
            return false;
        }

        void PrepareStudioPlayer()
        {
            jumpBufferUntil=slideBufferUntil=float.NegativeInfinity;
            // Both channels cycle rifle -> pistol -> sniper. Start on blue as before.
            ChooseStudioCell(Item.红狙);
            ChooseStudioCell(Item.红色步枪);
            ChooseStudioCell(Item.蓝狙);
            if(ChooseStudioCell(Item.蓝色步枪))slot=1;
        }

        internal void SelectStudioWeapon(Item kind,bool original=false)
        {
            int channel=kind.Slot();
            if(!InStudio || Healing || StoryLocked || Time.time<stagger || (uint)channel>1)return;
            if(slot==channel && EquippedKind(channel)==kind && (original ? orchid!=null : HasStudioWeapon))return;
            if(!ChooseStudioCell(kind))return;
            previewOrchid=original && kind==Item.红枪;
            if(slot==channel)Draw();
            else Select(channel);
        }

        internal void CycleStudioSidearm(int channel)
        {
            if(!InStudio || Healing)return;
            if(!pack.Cycle(channel))return;
            if(slot==channel)Draw();
            else Select(channel);
        }

        internal void ApplyStudioRenderer(int index)
        {
            studioRenderer=index;
            if(studioRifle)studioRifle.SetRenderer(index);
            if(studioPistol)studioPistol.SetRenderer(index);
            if(studioSniper)studioSniper.SetRenderer(index);
            if(studioKnife)studioKnife.SetRenderer(index);
        }

        bool TryEquipStudioWeapon(Item? item)
        {
            if(item!=Item.红枪)previewOrchid=false;
            bool useStudioGuns = InStudio || CampaignFirstPerson;
            return item switch
            {
                Item.刀=>EquipStudio(ref studioKnife,item.Value),
                Item.红色步枪 or Item.蓝色步枪=>EquipStudio(ref studioRifle,item.Value),
                Item.红枪 or Item.蓝枪 when useStudioGuns && !previewOrchid=>EquipStudio(ref studioPistol,item.Value),
                Item.红狙 or Item.蓝狙 when useStudioGuns=>EquipStudio(ref studioSniper,item.Value),
                _=>false
            };
        }

        bool EquipStudio(ref StudioKV2 view,Item item)
        {
            if(!view)
            {
                view=StudioKV2.Create(this,weaponMount,item);
                if(view && studioRenderer>=0)view.SetRenderer(studioRenderer);
            }
            if(!view)return false;
            held=view.gameObject;
            view.Equip();
            if(view.Knife!=null)bayonet.Bind(view.Knife);
            return true;
        }

        void ReleaseHeldView()
        {
            if(HasStudioOverlay)held.SetActive(false);
            else if(held)Destroy(held);
            held=null;
        }
    }
}
