using UnityEngine;

namespace DarkWoods
{
    [System.Serializable]
    public class OrbSettings : WeaponSettings
    {
        [Min(.1f)] public float 球速 = 26, 射程 = 42, 场半径 = 4, 存续时间 = 5, 牵引速度 = 8;
    }
    [System.Serializable]
    public class AttractionSettings : OrbSettings
    {
        [Min(.1f)] public float 融合爆炸半径 = 5;
        [Min(0)] public float 融合爆炸伤害 = 95;
    }

    public class MassOrb : MonoBehaviour
    {
        const float CoreRadius = .28f;
        Hunter owner;
        Arena arena;
        public int ColorSlot { get; private set; }
        public bool Deployed { get; private set; }
        OrbSettings settings;
        Vector3 direction;
        float traveled, expires, burstTime;
        bool spent, bursting;
        LineRenderer halo, orbit;
        Renderer core;
        Light glow;

        public static void Fire(Hunter player)
        {
            var ball = new GameObject(player.slot == 1 ? "零之顺转 · 蓝色质量球" : "壹之反转 · 红色质量球").AddComponent<MassOrb>();
            ball.transform.SetParent(player.arena.transform, true);
            ball.owner = player; ball.arena = player.arena; ball.ColorSlot = player.slot;
            ball.settings = ball.ColorSlot == 1 ? player.balance.零之顺转 : player.balance.壹之反转;
            int colorIdx = Mathf.Clamp(ball.ColorSlot, 0, 1);
            if (ball.arena.FlyingMassOrbs[colorIdx]) ball.arena.FlyingMassOrbs[colorIdx].Retire();
            ball.arena.FlyingMassOrbs[colorIdx] = ball;
            if (player.ThirdPersonPreview)
            {
                player.ResolveOrbOriginAndDirection(Mathf.Max(.1f, ball.settings.射程), ball.ColorSlot, out var spawnPos, out var spawnDir);
                ball.transform.position = spawnPos;
                ball.direction = spawnDir;
            }
            else
            {
                ball.transform.position = player.eye.transform.position;
                ball.direction = player.eye.transform.forward;
            }
            var color = Effects.Polar(ball.ColorSlot);
            ball.core = Effects.Shape("质量球核", PrimitiveType.Sphere, ball.transform, Vector3.zero, Vector3.one * CoreRadius * 2, color).GetComponent<Renderer>();
            CombatVfx.Bolt(ball.transform, ball.core, color, false);
            ball.glow = CombatVfx.Lamp(ball.transform, color, 3, 3);
            ball.orbit = Effects.Ring(ball.transform, color, .032f);
            Effects.Radius(ball.orbit, CoreRadius * 1.4f);
        }

        void Update()
        {
            if(Time.timeScale<=0)return;
            if (!owner || !arena) { Destroy(gameObject); return; }
            if (bursting)
            {
                float t = Mathf.Clamp01((Time.time - burstTime) / .32f);
                core.transform.localScale = Vector3.one * Mathf.Lerp(.55f, .1f, t);
                Effects.Radius(halo, Mathf.Lerp(.2f, owner.balance.零之顺转.融合爆炸半径, t));
                glow.intensity = Mathf.Lerp(7, 0, t);
                if (t >= 1) Destroy(gameObject);
                return;
            }
            if (spent) return;
            orbit.transform.Rotate(57 * Time.deltaTime, 0, 105 * Time.deltaTime);
            if (Deployed)
            {
                if (Time.time >= expires) Retire();
                return;
            }
            float range = Mathf.Max(.1f, settings.射程);
            float distance = Mathf.Min(Mathf.Max(.1f, settings.球速) * Time.deltaTime, range - traveled);
            var origin = transform.position;
            RaycastHit nearest = default;
            bool hit = false;
            foreach (var candidate in Physics.RaycastAll(origin, direction, distance, owner.ShotMask, QueryTriggerInteraction.Collide))
            {
                if (candidate.transform.IsChildOf(owner.transform) || arena.IsDeckBoundary(candidate.collider)) continue;
                if (candidate.collider.isTrigger)
                {
                    var bolt = candidate.collider.GetComponentInParent<EnemyBolt>();
                    if (bolt)
                    {
                        if (bolt.kind != Shot.机械鼠 || bolt.polarity != ColorSlot) continue;
                    }
                    else if (!candidate.collider.TryGetComponent<NyxTarget>(out _) &&
                        !candidate.collider.GetComponentInParent<ColorSwitch>() && !candidate.collider.GetComponentInParent<Monster>() &&
                        !candidate.collider.GetComponentInParent<BreakableBarrier>() && !candidate.collider.GetComponentInParent<TrafficCarMonster>() &&
                        !(TrafficNexus.Instance && candidate.transform.IsChildOf(TrafficNexus.Instance.transform))) continue;
                }
                if (!hit || candidate.distance < nearest.distance) { nearest = candidate; hit = true; }
            }
            var partner = arena.ActiveMassOrb;
            bool fuse = CanFuse(partner, hit, nearest, distance);
            if (!fuse)
            {
                var flyingPartner = arena.FlyingMassOrbs[1 - Mathf.Clamp(ColorSlot, 0, 1)];
                if (flyingPartner && !flyingPartner.spent && CanFuse(flyingPartner, hit, nearest, distance))
                {
                    partner = flyingPartner;
                    fuse = true;
                }
            }
            if (fuse)
            {
                transform.position = partner.transform.position;
                partner.Retire();
                Explode();
                return;
            }
            traveled += hit ? nearest.distance : distance;
            transform.position = hit ? nearest.point + nearest.normal * (CoreRadius + .01f) : origin + direction * distance;
            if (hit) owner.OrbImpact(nearest, ColorSlot, settings, traveled);
            if (hit || traveled >= range - .001f) Deploy();
        }
        bool CanFuse(MassOrb previous, bool hit, RaycastHit nearest, float stepDistance)
        {
            if (!previous || previous.ColorSlot == ColorSlot) return false;
            Vector3 center = previous.transform.position;
            if (Touches(center, hit ? nearest.distance : stepDistance, CoreRadius * 2.1f)) return true;
            if (!hit) return false;
            bool hitUnit = nearest.collider.GetComponentInParent<Monster>() || nearest.collider.GetComponentInParent<TrafficCarMonster>();
            if (!hitUnit) return false;
            float sqDist = (center - nearest.point).sqrMagnitude;
            if (sqDist <= 1.45f * 1.45f) return true;
            return sqDist <= 2.6f * 2.6f && Touches(center, nearest.distance + 2.6f, CoreRadius * 2.5f);
        }
        bool Touches(Vector3 center, float distance, float radius)
        {
            var nearest = transform.position + direction * Mathf.Clamp(Vector3.Dot(center - transform.position, direction), 0, distance);
            return (center - nearest).sqrMagnitude <= radius * radius;
        }
        void Deploy()
        {
            int colorIdx = Mathf.Clamp(ColorSlot, 0, 1);
            if (arena.FlyingMassOrbs[colorIdx] == this) arena.FlyingMassOrbs[colorIdx] = null;
            if (arena.ActiveMassOrb) arena.ActiveMassOrb.Retire();
            arena.ActiveMassOrb = this;
            Deployed = true;
            expires = Time.time + Mathf.Max(.1f, settings.存续时间);
            halo = Effects.Ring(transform, Effects.Polar(ColorSlot), .035f);
            Effects.Radius(halo, settings.场半径);
        }
        void Retire()
        {
            int colorIdx = Mathf.Clamp(ColorSlot, 0, 1);
            if (arena && arena.FlyingMassOrbs[colorIdx] == this) arena.FlyingMassOrbs[colorIdx] = null;
            if (arena && arena.ActiveMassOrb == this) arena.ActiveMassOrb = null;
            spent = true; gameObject.SetActive(false); Destroy(gameObject);
        }
        static float DistanceSqToTarget(Transform root, Vector3 point, out Vector3 contact)
        {
            contact = root.position;
            float best = (contact - point).sqrMagnitude;
            foreach (var col in root.GetComponentsInChildren<Collider>())
            {
                if (!col || !col.enabled) continue;
                Vector3 closest = (col is MeshCollider mc && !mc.convex)
                    ? col.bounds.ClosestPoint(point)
                    : col.ClosestPoint(point);
                float sq = (closest - point).sqrMagnitude;
                if (sq < best) { best = sq; contact = closest; }
            }
            return best;
        }
        void Explode()
        {
            int colorIdx = Mathf.Clamp(ColorSlot, 0, 1);
            if (arena.FlyingMassOrbs[colorIdx] == this) arena.FlyingMassOrbs[colorIdx] = null;
            var config = owner.balance.零之顺转;
            bursting = spent = true; burstTime = Time.time;
            var purple = Effects.Polar(2);
            CombatVfx.Emission(core, purple, 7);
            orbit.startColor = orbit.endColor = glow.color = purple;
            halo = Effects.Ring(transform, purple, .095f);
            CombatVfx.Burst(transform.position, purple, 44, .2f);
            owner.FieldSound("Impact", .9f);
            bool any = false;
            float sqRadius = config.融合爆炸半径 * config.融合爆炸半径;
            foreach (var enemy in arena.Monsters)
            {
                if (!enemy || enemy.health <= 0 || DistanceSqToTarget(enemy.transform, transform.position, out var contact) > sqRadius) continue;
                float old = enemy.health;
                enemy.FusionDamage(config.融合爆炸伤害);
                if (enemy.health < old) { any = true; owner.RecordFusionDamage(enemy, old, purple, contact); }
            }
            foreach (var car in TrafficCarMonster.All.ToArray())
            {
                if (!car || car.Dead || DistanceSqToTarget(car.transform, transform.position, out var contact) > sqRadius) continue;
                float oldLife = car.生命;
                if (car.Hit(car.极性, config.融合爆炸伤害, car.transform.position))
                {
                    any = true;
                    owner.RecordCarExplosionHit(car, Mathf.Max(0, oldLife - car.生命), purple, contact);
                }
            }
            bool hitNexus = TrafficNexus.Instance && TrafficNexus.Instance.Active
                && TrafficNexus.Instance.ApplyFusionExplosion(transform.position, config.融合爆炸半径, config.融合爆炸伤害, owner);
            if (any) owner.hits++;
            else if (hitNexus) { }
            owner.Notice("质量球融合爆炸");
        }

        internal bool Displace(Monster unit)
        {
            var delta = transform.position - unit.transform.position;
            float radius = Mathf.Max(.1f, settings.场半径);
            if (delta.sqrMagnitude > radius * radius) return false;
            if (!unit.flyingWorker) delta.y = 0;
            Vector3 move;
            if (ColorSlot == 1) move = Vector3.ClampMagnitude(delta, Mathf.Max(.1f, settings.牵引速度) * Time.deltaTime);
            else
            {
                Vector3 away = delta.sqrMagnitude > .0001f ? -delta.normalized : unit.transform.forward;
                float height = unit.flyingWorker ? 0 : transform.position.y - unit.transform.position.y;
                float boundary = Mathf.Sqrt(Mathf.Max(0, radius * radius - height * height));
                move = away * Mathf.Max(0, boundary + .02f - delta.magnitude);
            }
            unit.MoveByField(move);
            return true;
        }
        internal bool BlocksStep(Vector3 from, Vector3 to) => ColorSlot == 0 &&
            (to - transform.position).sqrMagnitude < settings.场半径 * settings.场半径 &&
            (to - transform.position).sqrMagnitude < (from - transform.position).sqrMagnitude;
    }
}
