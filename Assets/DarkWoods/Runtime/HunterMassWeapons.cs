using UnityEngine;

namespace DarkWoods
{
    public partial class Hunter
    {
        public Item? EquippedKind(int color)
        {
            if (!arena.IsPolarity || color < 0 || color > 2) return null;
            return pack?.Equipped(color)?.kind;
        }
        public bool UsesOrb(int color)
        {
            var kind = EquippedKind(color);
            return kind == Item.壹之反转 || kind == Item.零之顺转;
        }
        public bool UsesScorpion(int color)
        {
            var kind = EquippedKind(color);
            return kind == Item.沙漠之蝎红 || kind == Item.沙漠之蝎蓝;
        }
        public string SlotName(int color) => (pack?.Equipped(color)?.kind ?? (color == 0 ? Item.红枪 : Item.蓝枪)).Label();

        public void SetSlotWeapon(int color, Item targetKind)
        {
            if (color < 0 || color > 1 || targetKind.Slot() != color) return;
            var gun = pack.Equipped(color);
            if(gun==null){pack.PickUp(targetKind,1);SyncGuns();return;}
            if (gun.kind == targetKind) return;
            gun.kind = targetKind;
            weaponNextShot.Remove(gun);
            int cap = CapacityFor(color);
            magazine[color] = Mathf.Min(magazine[color] <= 0 ? cap : cap, cap);
            SaveRounds(color);
            if (slot == color) { reloadEnd = 0; SetView(); }
        }

        public void SetOrbWeapon(int color, bool enabled)
        {
            SetSlotWeapon(color, color == 0 ? (enabled ? Item.壹之反转 : Item.红枪) : (enabled ? Item.零之顺转 : Item.蓝枪));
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

        // Procedural cel-shaded Vz.61 Skorpion style SMG geometry (compact receiver, forward curved magazine, slim barrel, folding wire stock)
        public static GameObject BuildScorpionGeometry(Transform parent, int color, bool firstPerson)
        {
            var root = new GameObject(color == 0 ? "沙漠之蝎（红）" : "沙漠之蝎（蓝）");
            if (parent) root.transform.SetParent(parent, false);
            if (firstPerson)
            {
                root.transform.localPosition = new Vector3(0.01f, 0.03f, 0.08f);
                root.transform.localRotation = Quaternion.identity;
            }

            Color polar = Effects.Polar(color);
            Color metalDark = new Color(0.14f, 0.16f, 0.20f);
            Color metalMid = new Color(0.26f, 0.29f, 0.34f);
            Color gripCol = new Color(0.32f, 0.21f, 0.14f);
            Color bodyAccent = Color.Lerp(metalDark, polar, 0.42f);

            GameObject Part(string name, PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Color c, bool glow = false)
            {
                var go = Effects.Shape(name, type, root.transform, pos, scale, c, false);
                go.transform.localEulerAngles = euler;
                if (glow) CombatVfx.Emission(go.GetComponent<Renderer>(), c, 3.2f);
                return go;
            }

            // Upper & lower receiver (compact Vz.61 box silhouette)
            Part("上机匣", PrimitiveType.Cube, new Vector3(0, 0.025f, 0.02f), new Vector3(0.044f, 0.046f, 0.21f), Vector3.zero, bodyAccent);
            Part("下机匣", PrimitiveType.Cube, new Vector3(0, -0.012f, 0.005f), new Vector3(0.038f, 0.034f, 0.18f), Vector3.zero, metalDark);
            Part("抛壳口盖", PrimitiveType.Cube, new Vector3(0, 0.049f, 0.01f), new Vector3(0.032f, 0.008f, 0.085f), Vector3.zero, metalMid);

            // Slim barrel + muzzle shroud
            Part("枪管", PrimitiveType.Cylinder, new Vector3(0, 0.028f, 0.185f), new Vector3(0.018f, 0.085f, 0.018f), new Vector3(90, 0, 0), metalMid);
            Part("枪口制退器", PrimitiveType.Cylinder, new Vector3(0, 0.028f, 0.275f), new Vector3(0.024f, 0.022f, 0.024f), new Vector3(90, 0, 0), metalDark);

            // Signature Vz.61 forward-mounted curved magazine (two angled segments)
            Part("弹匣井", PrimitiveType.Cube, new Vector3(0, -0.028f, 0.078f), new Vector3(0.032f, 0.036f, 0.042f), Vector3.zero, metalDark);
            Part("前弹匣上段", PrimitiveType.Cube, new Vector3(0, -0.076f, 0.084f), new Vector3(0.024f, 0.075f, 0.034f), new Vector3(-8f, 0, 0), metalMid);
            Part("前弹匣下段", PrimitiveType.Cube, new Vector3(0, -0.145f, 0.104f), new Vector3(0.023f, 0.078f, 0.032f), new Vector3(-22f, 0, 0), bodyAccent);

            // Rear grip & trigger guard
            Part("后握把", PrimitiveType.Cube, new Vector3(0, -0.068f, -0.066f), new Vector3(0.032f, 0.105f, 0.042f), new Vector3(17f, 0, 0), gripCol);
            Part("扳机护圈", PrimitiveType.Cube, new Vector3(0, -0.044f, -0.004f), new Vector3(0.014f, 0.010f, 0.068f), Vector3.zero, metalDark);

            // Signature top-folding wire stock (folded along upper receiver sides)
            Part("折叠托左杆", PrimitiveType.Cylinder, new Vector3(-0.027f, 0.044f, 0.015f), new Vector3(0.007f, 0.115f, 0.007f), new Vector3(90, 0, 0), metalMid);
            Part("折叠托右杆", PrimitiveType.Cylinder, new Vector3(0.027f, 0.044f, 0.015f), new Vector3(0.007f, 0.115f, 0.007f), new Vector3(90, 0, 0), metalMid);
            Part("折叠托前端", PrimitiveType.Cube, new Vector3(0, 0.044f, 0.132f), new Vector3(0.060f, 0.012f, 0.014f), Vector3.zero, metalMid);

            // Iron sights + Polarity glowing accent strips
            Part("前准星", PrimitiveType.Cube, new Vector3(0, 0.056f, 0.145f), new Vector3(0.014f, 0.022f, 0.014f), Vector3.zero, metalDark);
            Part("后照门", PrimitiveType.Cube, new Vector3(0, 0.055f, -0.072f), new Vector3(0.024f, 0.016f, 0.014f), Vector3.zero, metalDark);
            Part("极性光条左", PrimitiveType.Cube, new Vector3(-0.023f, 0.024f, 0.035f), new Vector3(0.004f, 0.010f, 0.155f), Vector3.zero, polar, true);
            Part("极性光条右", PrimitiveType.Cube, new Vector3(0.023f, 0.024f, 0.035f), new Vector3(0.004f, 0.010f, 0.155f), Vector3.zero, polar, true);
            Part("拉机柄左", PrimitiveType.Cylinder, new Vector3(-0.029f, 0.026f, -0.015f), new Vector3(0.014f, 0.012f, 0.014f), new Vector3(0, 0, 90), polar, true);
            Part("拉机柄右", PrimitiveType.Cylinder, new Vector3(0.029f, 0.026f, -0.015f), new Vector3(0.014f, 0.012f, 0.014f), new Vector3(0, 0, 90), polar, true);

            return root;
        }

        internal void OrbImpact(RaycastHit hit, int color, OrbSettings settings, float traveled)
        {
            ResolveWeaponHit(hit, color, false, settings, settings.damage, traveled);
        }
        internal void RecordFusionDamage(Monster enemy, float oldHealth, Color tint, Vector3 contact)
        {
            float dealt = oldHealth - enemy.health;
            if (dealt <= 0) return;
            ReportDamage(enemy.transform, contact, dealt, false, enemy.health <= 0);
            attackTime = Time.time; critical = false; confirmed = true;
            contactPoint = enemy.transform.position; damageDealt += dealt;
            recent.Enqueue((Time.time, dealt));
            if (enemy.firstDamage < 0) enemy.firstDamage = Time.time;
            if (enemy.health <= 0) { kills++; lastTTK = Time.time - enemy.firstDamage; }
            Feedback("融合爆炸", tint);
        }
    }
}
