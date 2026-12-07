using UnityEngine;

namespace DarkWoods
{
    public partial class Hunter
    {
        public bool UsesOrb(int color)
        {
            if (!arena.IsPolarity || color < 0 || color > 1) return false;
            var kind=pack?.Equipped(color)?.kind;
            return kind==Item.壹之反转 || kind==Item.零之顺转;
        }
        public string SlotName(int color) => (pack?.Equipped(color)?.kind ?? (color==0 ? Item.红枪 : Item.蓝枪)).Label();
        public void SetOrbWeapon(int color, bool enabled)
        {
            if (color<0 || color>1) return;
            var gun=pack.Equipped(color);
            if (gun==null || UsesOrb(color)==enabled) return;
            gun.kind=color==0 ? (enabled?Item.壹之反转:Item.红枪) : (enabled?Item.零之顺转:Item.蓝枪);
            if (slot==color) { reloadEnd=0; SetView(); }
        }
        void DressOrbWeapon()
        {
            if (!held || !UsesOrb(slot)) return;
            var tint = Effects.Polar(slot);
            var emitter = Effects.Shape("质量场发射器", PrimitiveType.Cylinder, weaponMount, new Vector3(0,.03f,.24f),
                new Vector3(.115f,.10f,.115f), new Color(.13f,.16f,.2f));
            emitter.transform.localRotation = Quaternion.Euler(90,0,0);
            for (int i = 0; i < 3; i++)
            {
                var ring = Effects.Ring(emitter.transform, tint, .08f);
                ring.transform.localPosition = Vector3.up * (.78f - .65f*i);
                Effects.Radius(ring,.56f);
            }
            emitter.transform.SetParent(held.transform,true);
        }
        internal void OrbImpact(RaycastHit hit, int color, OrbSettings settings, float traveled)
        {
            ResolveWeaponHit(hit, color, false, settings, settings.damage, traveled);
        }
        internal void RecordFusionDamage(Monster enemy, float oldHealth, Color tint)
        {
            float dealt = oldHealth - enemy.health;
            if (dealt <= 0) return;
            attackTime = Time.time; critical = false; confirmed = true;
            contactPoint = enemy.transform.position; damageDealt += dealt;
            recent.Enqueue((Time.time, dealt));
            if (enemy.firstDamage < 0) enemy.firstDamage = Time.time;
            if (enemy.health <= 0) { kills++; lastTTK = Time.time - enemy.firstDamage; }
            Feedback("融合爆炸", tint);
        }
    }
}
