using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    // Combat only observes hits. Only the studio camera owns a drill and spawns targets.
    [DisallowMultipleComponent, DefaultExecutionOrder(215)]
    internal sealed class StudioRange : MonoBehaviour
    {
        internal enum Drill { Fixed, Moving, Empty }
        internal enum Result { None, Body, Lens, Deflected, Immune, Destroyed, Shattered }
        internal Drill Mode { get; private set; }
        internal bool Enhanced { get; private set; } = true;
        internal bool Active => combat != null || (Mode != Drill.Empty && model);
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
        internal static int PostCount => Posts.Length;
        readonly Target[] targets = new Target[Posts.Length];
        Hunter shooter;
        MonsterData model;
        RangeImpacts fx;
        RangeAudio sound;
        float drillStart;

        List<Target> combat;
        Transform world;

        internal void OpenCombat(Hunter player)
        {
            if (combat != null)
            {
                if (shooter == player) return;
                CloseCombat();
            }
            shooter = player;
            combat = new List<Target>();
            world = new GameObject("战斗弹着与巡逻机残骸").transform;
            world.SetParent(transform, true);
            fx = new RangeImpacts(world, player.eye, true);
            sound = player.CombatImpactAudio;
        }

        // The actual weak point and movement colliders must stay on the monster.
        static PatrolOptics Shell(Monster bot)
        {
            if (!bot || !bot.data || bot.data.种类 != Family.工蜂 || bot.data.飞行蝠鲼 || bot.dummy) return null;
            var shell = bot.GetComponentInChildren<PatrolOptics>(true);
            if (!shell || shell.transform == bot.transform || !shell.gameObject.activeSelf ||
                !shell.镜组 || !shell.左滑盖 || !shell.右滑盖 || !shell.推进台 ||
                !shell.左滑盖.GetComponentInChildren<Renderer>(true) ||
                !shell.右滑盖.GetComponentInChildren<Renderer>(true) ||
                shell.GetComponentInChildren<Collider>(true) || shell.GetComponentInChildren<Rigidbody>(true)) return null;
            return shell;
        }

        internal static bool CanWreck(Monster bot) => Shell(bot);

        // 独立关没有战役的第一人称装备，但共享同一套弹着池与音源。
        internal static StudioRange Mechanical(Hunter player)
        {
            if (!player || !player.arena || !player.eye) return null;
            if (player.combatImpact) return player.combatImpact;
            var arena = player.arena.gameObject;
            if (!arena.TryGetComponent<StudioRange>(out var range))
                range = arena.AddComponent<StudioRange>();
            if (player.rangePreview == range) return null;
            range.OpenCombat(player);
            return range;
        }

        internal void StrikePart(Vector3 point, Vector3 normal, Result result)
        {
            var incoming = (point - shooter.eye.transform.position).normalized;
            fx.Hit(point, normal.sqrMagnitude > .01f ? normal : -incoming, incoming, result);
            sound.Play(result);
        }

        internal void LandPart(Vector3 point)
        {
            fx.Landing(point);
            sound.Land();
        }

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
            if (combat != null) return;
            Mode = (Drill)(((int)Mode + 1) % 3);
            ResetDrill();
        }

        internal void Compare()
        {
            if (combat != null) return;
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

        internal void StrikeVehicle(RaycastHit contact, bool hurt, bool killed)
        {
            if (combat == null || !Enhanced) return;
            HitTime = Time.time;
            LastTarget = null;
            Damage = Remaining = Capacity = 0;
            Last = !hurt ? Result.Deflected : killed ? Result.Destroyed : Result.Body;
            var incoming = (contact.point - shooter.eye.transform.position).normalized;
            var impact = hurt ? Result.Body : Result.Deflected;
            fx.Hit(contact.point, contact.normal, incoming, impact);
            sound.Play(impact);
        }

        // All weapons supply the actual loss of health, including multi-target
        // fusion hits. Only the three preview guns use the separate Strike effects.
        internal void RecordDamage(Transform subject, float amount, bool critical, Vector3 impact, bool killed)
        {
            if (!Enhanced || !Active || amount <= 0) return;
            foreach (var target in targets)
            {
                if (target == null || !target.Unit || target.Unit.transform != subject) continue;
                target.Burst.Add(subject, impact, amount, critical, killed);
                return;
            }
        }

        internal bool TryGetBurst(int index, out DamageBurst burst)
        {
            burst = targets[index]?.Burst;
            if (burst == null || !burst.Visible) return false;
            // The HUD runs before LateUpdate. Follow the hit on the rendered pose,
            // and keep the lethal hit in world space while the wreck falls.
            if (!burst.Killed)
            {
                var post = Post(index);
                burst.TargetPose = new Pose(post, Facing(post));
            }
            return true;
        }

        internal bool Strike(Monster bot, RaycastHit contact, float damage, bool critical, bool bounced)
        {
            if (!Active || !Enhanced || !bot) return false;
            Target target = null;
            if (combat != null)
            {
                if (damage > 0)
                {
                    foreach (var live in combat)
                        if (live.Unit == bot) { target = live; break; }
                    if (target == null && Shell(bot) is PatrolOptics shell)
                    {
                        target = new Target(bot, shell);
                        combat.Add(target);
                    }
                }
            }
            else
            {
                foreach (var dummy in targets)
                    if (dummy != null && dummy.Unit == bot) { target = dummy; break; }
                if (target == null) return false;
            }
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
            if (damage > 0) target?.Hit(contact.point, incoming, critical, killed, world ? world : transform);
            Result effect = killed && target == null && !bot.MechanicalWreck
                ? (critical ? Result.Lens : Result.Body) : Last;
            fx.Hit(contact.point, contact.normal, incoming, effect);
            sound.Play(effect);
            return true;
        }

        void Update()
        {
            // Restore the nozzle pose before the monster's attack coroutine uses it.
            if (combat == null) return;
            foreach (var t in combat) t.ResetPose();
        }

        void LateUpdate()
        {
            if (!shooter && combat != null) CloseCombat();
            if (!Active || !shooter) return;
            if (combat != null)
            {
                for (int i = combat.Count - 1; i >= 0; i--)
                {
                    var t = combat[i];
                    if (t.IsWreck)
                    {
                        if (!t.TickWreck(fx, sound)) continue;
                    }
                    else if (t.Unit && t.Unit.health > 0 && t.Unit.gameObject.activeInHierarchy)
                    {
                        t.Recover(fx);
                        continue;
                    }
                    t.Release();
                    combat.RemoveAt(i);
                }
                fx.Draw();
                return;
            }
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

        void CloseCombat()
        {
            foreach (var t in combat) t.Release();
            combat = null;
            if (world) Destroy(world.gameObject);
            world = null;
            fx?.Dispose();
            fx = null;
            // The audio sources belong to the Hunter and retire with its GameObject.
            sound = null;
            shooter = null;
            Last = Result.None;
            LastTarget = null;
            HitTime = Damage = Capacity = Remaining = 0;
        }

        void OnDestroy()
        {
            if (combat != null) CloseCombat();
            foreach (var t in targets) t?.Clear();
            fx?.Dispose();
        }

        sealed class Target
        {
            internal readonly Monster Unit;
            internal readonly DamageBurst Burst = new();
            readonly PatrolOptics optics;
            readonly Transform pivot;
            Vector3 rotation, angular, push, velocity;
            float downAt = -1, ventUntil, nextVent;
            Vector3 vent;
            RangeWreck wreck;

            internal bool IsWreck => wreck != null;
            readonly bool inCombat;

            internal void ResetPose()
            {
                if (pivot && !IsWreck) pivot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }

            // A live monster belongs to its arena, never to the effects component.
            internal void Release()
            {
                if (IsWreck) wreck.Clear();
                else if (pivot)
                {
                    if (optics && optics.transform.parent == pivot)
                        optics.transform.SetParent(pivot.parent, false);
                    Destroy(pivot.gameObject);
                }
            }

            internal Target(Monster unit, PatrolOptics shell = null)
            {
                Unit = unit;
                inCombat = shell;
                optics = shell ? shell : unit.GetComponentInChildren<PatrolOptics>();
                // The imported rig keeps its own idle animation. No impulse reaches the collider root.
                pivot = new GameObject("装甲受力").transform;
                pivot.SetParent(inCombat ? optics.transform.parent : unit.transform, false);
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
                wreck = new RangeWreck(optics, pivot, incoming, angular, critical, inCombat);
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
