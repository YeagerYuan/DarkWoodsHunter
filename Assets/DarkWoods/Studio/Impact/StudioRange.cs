using UnityEngine;

namespace DarkWoods
{
    // Created only by the studio camera. The arena owns spawning, damage and kill credit.
    [DisallowMultipleComponent, DefaultExecutionOrder(215)]
    internal sealed class StudioRange : MonoBehaviour
    {
        internal enum Drill { Fixed, Moving, Empty }
        internal enum Result { None, Body, Lens, Deflected, Immune, Destroyed, Shattered }
        internal Drill Mode { get; private set; }
        internal bool Enhanced { get; private set; } = true;
        internal bool Active => Mode != Drill.Empty && model;
        internal string ModeName => Mode == Drill.Fixed ? "固定靶" : Mode == Drill.Moving ? "移动靶" : "空棚";
        internal Result Last { get; private set; }
        internal float HitTime { get; private set; }
        internal int Revision { get; private set; }
        internal float Damage { get; private set; }
        internal Monster LastTarget { get; private set; }
        internal float Remaining { get; private set; }
        internal float Capacity { get; private set; }
        internal string Description => Last switch
        {
            Result.Body => "装甲命中", Result.Lens => "核心暴击", Result.Immune => "换色免疫",
            Result.Deflected => "异色弹开", Result.Destroyed => "击毁", Result.Shattered => "核心击毁", _ => ""
        };

        // Distance, elevation and colour stay consistent across A/B passes.
        static readonly Vector3[] Posts = { new(0, 1.52f, 5.1f), new(-2.85f, 1.20f, 7.5f), new(3.38f, 1.82f, 9f) };
        readonly Target[] targets = new Target[Posts.Length];
        Hunter shooter;
        MonsterData model;
        RangeImpacts fx;
        RangeAudio sound;
        float drillStart;

        internal void Open(Hunter player)
        {
            shooter = player;
            model = player.arena.library.Get("Grunt_Drone");
            if (!model || !model.外观 || !model.外观.GetComponentInChildren<PatrolOptics>(true))
            {
                Debug.LogWarning("零号摄影棚未找到巡逻机器人，保留空棚。", this);
                Mode = Drill.Empty;
                shooter.rangePreview = null;
                Destroy(this);
                return;
            }
            fx = new RangeImpacts(transform, player.eye);
            sound = new RangeAudio(player);
            ResetDrill();
        }

        internal void NextDrill()
        {
            Mode = (Drill)(((int)Mode + 1) % 3);
            ResetDrill();
        }

        internal void Compare()
        {
            Enhanced = !Enhanced;
            // Reset both health and movement phase so the comparison starts at the same shot.
            ResetDrill();
        }

        void ResetDrill()
        {
            Revision++;
            drillStart = Time.time;
            Damage = Remaining = Capacity = HitTime = 0;
            Last = Result.None;
            LastTarget = null;
            fx.Clear();
            for (int i = 0; i < targets.Length; ++i)
            {
                targets[i]?.Clear();
                targets[i] = null;
                if (Active) Spawn(i);
            }
        }

        Vector3 Post(int index)
        {
            var offset = Posts[index];
            if (Mode == Drill.Moving)
            {
                float t = Time.time - drillStart;
                offset.x += Mathf.Sin(t * (1.18f + index * .23f)) * (index == 0 ? 1.34f : .94f);
                offset.y += Mathf.Sin(t * 2.07f + index) * .16f;
            }
            var origin = shooter.arena.spawnPosition;
            var pos = origin + shooter.arena.EntryRotation * offset;
            // Lift out of the sprint and jump lane before the body capsule can block the player.
            var separation = pos - shooter.transform.position;
            separation.y = 0;
            float lift = Mathf.InverseLerp(3.25f, 1.22f, separation.magnitude);
            pos.y = Mathf.SmoothStep(pos.y, origin.y + 3.72f, lift);
            return pos;
        }

        void Spawn(int index)
        {
            var pos = Post(index);
            var bot = shooter.arena.Spawn(model, pos);
            bot.startingColor = index == 1 ? 0 : 1;
            // Retain Monster.Hit, its eye collider, and the native 180 ms polarity change.
            // The dummy flag disables autonomous attacks and clock-based colour changes.
            bot.dummy = bot.flyingWorker = true;
            bot.transform.rotation = Facing(pos);
            targets[index] = new Target(bot);
        }

        Quaternion Facing(Vector3 pos)
        {
            Vector3 v = shooter.transform.position - pos;
            v.y = 0;
            return v.sqrMagnitude < .001f ? shooter.arena.EntryRotation : Quaternion.LookRotation(v);
        }

        internal void Backstop(RaycastHit contact)
        {
            if (!Active || !Enhanced || contact.collider.isTrigger || contact.rigidbody) return;
            fx.Miss(contact.point, contact.normal);
            sound.Miss();
        }

        internal bool Strike(Monster bot, RaycastHit contact, float damage, bool critical, bool bounced)
        {
            if (!Active || !Enhanced) return false;
            foreach (var target in targets)
            {
                if (target == null || target.Unit != bot) continue;
                HitTime = Time.time;
                LastTarget = bot;
                Damage = damage;
                Remaining = bot.health;
                Capacity = bot.MaxLife;
                bool killed = damage > 0 && bot.health <= 0;
                Last = damage <= 0 ? (bounced ? Result.Deflected : Result.Immune) :
                    killed ? (critical ? Result.Shattered : Result.Destroyed) :
                    critical ? Result.Lens : Result.Body;
                var incoming = (contact.point - shooter.eye.transform.position).normalized;
                if (damage > 0) target.Hit(contact.point, incoming, critical, killed, transform);
                fx.Hit(contact.point, contact.normal, incoming, Last);
                sound.Play(Last);
                return true;
            }
            return false;
        }

        void LateUpdate()
        {
            if (!Active || !shooter) return;
            for (int i = 0; i < targets.Length; ++i)
            {
                Target target = targets[i];
                if (target.Unit && target.Unit.health > 0)
                {
                    Vector3 pos = Post(i);
                    target.Unit.transform.SetPositionAndRotation(pos, Facing(pos));
                    target.Recover(fx);
                    fx.Shadow(pos, .56f);
                }
                else if (target.TickWreck(fx, sound))
                {
                    target.Clear();
                    Spawn(i);
                }
            }
            fx.Draw();
        }

        void OnDestroy()
        {
            foreach (var t in targets) t?.Clear();
            fx?.Dispose();
        }

        sealed class Target
        {
            internal readonly Monster Unit;
            readonly PatrolOptics optics;
            readonly Transform pivot;
            Vector3 rotation, angular, push, velocity;
            float downAt = -1, ventUntil, nextVent;
            Vector3 vent;
            RangeWreck wreck;

            internal Target(Monster unit)
            {
                Unit = unit;
                optics = unit.GetComponentInChildren<PatrolOptics>();
                // The imported rig keeps its own idle animation. No impulse reaches the collider root.
                pivot = new GameObject("装甲受力").transform;
                pivot.SetParent(unit.transform, false);
                optics.transform.SetParent(pivot, false);
            }

            internal void Hit(Vector3 point, Vector3 incoming, bool critical, bool killed, Transform parent)
            {
                var t = Unit.transform;
                var dir = t.InverseTransformDirection(incoming);
                var arm = t.InverseTransformPoint(point) - Vector3.up * .18f;
                float power = critical ? 1.25f : 1;
                velocity += dir * (3.7f * power);
                // Horizontal torque comes from the side struck. A low shot kicks the skirt away.
                angular += new Vector3(Mathf.Clamp(-217 - arm.y * 395, -344, -145),
                    -dir.z * arm.x * 810, arm.x * 720) * power;
                if (!killed)
                {
                    if (Unit.health < .42f * Unit.MaxLife)
                    {
                        vent = pivot.InverseTransformPoint(point);
                        ventUntil = Time.time + 1.2f;
                    }
                    return;
                }

                downAt = Time.time;
                // Monster has retired the gameplay object. Only the visible shell continues to fall.
                optics.enabled = false;
                pivot.SetParent(parent, true);
                wreck = new RangeWreck(optics, pivot, incoming, angular, critical);
            }

            internal void Recover(RangeImpacts fx)
            {
                if (Time.time < ventUntil && Time.time >= nextVent)
                {
                    fx.Vent(pivot.TransformPoint(vent));
                    nextVent = Time.time + .071f;
                }
                // Closed-form, underdamped response, even when the next round arrives mid-recovery.
                Spring(ref rotation, ref angular);
                Spring(ref push, ref velocity);
                pivot.SetLocalPositionAndRotation(Vector3.ClampMagnitude(push, .085f),
                    Quaternion.Euler(Vector3.ClampMagnitude(rotation, 10)));
            }

            static void Spring(ref Vector3 x, ref Vector3 v)
            {
                float dt = Time.deltaTime;
                float e = Mathf.Exp(-17 * dt), c = Mathf.Cos(31 * dt), s = Mathf.Sin(31 * dt) / 31;
                Vector3 next = e * (x * c + (v + 17 * x) * s);
                v = e * (v * c - (17 * v + (31 * 31 + 17 * 17) * x) * s);
                x = next;
            }

            internal bool TickWreck(RangeImpacts fx, RangeAudio sound)
            {
                if (downAt < 0) downAt = Time.time;
                float age = Time.time - downAt;
                if (wreck != null && pivot) wreck.Tick(age, fx, sound);
                return age >= 2.15f;
            }

            internal void Clear()
            {
                if (Unit)
                {
                    Unit.gameObject.SetActive(false);
                    Destroy(Unit.gameObject);
                }
                if (wreck != null) wreck.Clear();
            }
        }
    }
}
