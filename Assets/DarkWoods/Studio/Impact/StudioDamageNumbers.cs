using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace DarkWoods
{
    // The range predicts a moving drone's pose. The live HUD reads the actual
    // target transform. Both use the same local hit, timing and loss of health.
    internal sealed class DamageBurst
    {
        internal const float StackWindow = .55f, FadeTime = .25f;
        internal const float TrailTime = .65f;
        internal const int Capacity = 7;
        internal readonly (double At, float Amount, bool Critical)[] Shots = new (double, float, bool)[Capacity];
        internal int Count { get; private set; }
        internal Pose TargetPose;
        internal Vector3 Position => TargetPose.position;
        internal Transform Target { get; private set; }
        Vector3 localImpact;
        internal Vector3 Impact => TargetPose.position + TargetPose.rotation * localImpact;
        internal double LastHit { get; private set; }
        internal float Total { get; private set; }
        internal bool Critical { get; private set; }
        internal bool Killed { get; private set; }
        internal float Age => (float)(Time.timeAsDouble - LastHit);
        internal bool Visible => Total > 0 && Age < StackWindow + FadeTime;

        internal void Add(Transform target, Vector3 point, float amount, bool critical, bool killed)
        {
            if (Target != target || Killed || Age > StackWindow)
            {
                Count = 0;
                Total = 0;
            }
            Count = Mathf.Min(Count + 1, Capacity);
            for (int i = Count - 1; i > 0; --i) Shots[i] = Shots[i - 1];
            Shots[0] = (Time.timeAsDouble, amount, critical);
            Total += amount;
            Target = target;
            LastHit = Time.timeAsDouble;
            Critical = critical;
            Killed = killed;
            TargetPose = new Pose(target.position, target.rotation);
            localImpact = Quaternion.Inverse(TargetPose.rotation) * (point - TargetPose.position);
        }

        internal bool Follow()
        {
            // Retain the last world position when the killing blow removes the collider.
            if (Total <= 0) return false;
            if (Visible && Killed) return true;
            if (!Visible || !Target || !Target.gameObject.activeInHierarchy)
            {
                Target = null;
                Total = 0;
                return false;
            }
            TargetPose = new Pose(Target.position, Target.rotation);
            return true;
        }
    }

    public partial class Hunter
    {
        internal void ReportDamage(Transform target, Vector3 point, float amount, bool critical, bool killed)
        {
            if (!target || amount <= 0) return;
            if (InStudio)
            {
                if (rangePreview) rangePreview.RecordDamage(target, amount, critical, point, killed);
                return;
            }
            if (TryGetComponent<HunterHUD>(out var hud))
                hud.RecordDamage(target, point, amount, critical, killed);
        }

        // The first-person camera kicks both its pitch and field of view on fire.
        // Project the damage readout using the aim before those two effects.
        internal Vector2 DamageAnchor(Vector3 impact)
        {
            if (!arena.IsPolarity)
            {
                var v = eye.WorldToViewportPoint(impact);
                return new Vector2(v.x, 1 - v.y);
            }
            var aim = ThirdPersonPreview && Scope == 0
                ? eye.transform.rotation
                : transform.rotation * Quaternion.Euler(pitch, 0, 0);
            var local = Quaternion.Inverse(aim) * (impact - eye.transform.position);
            float depth = Mathf.Max(eye.nearClipPlane, local.z);
            float scale = Magnification / (2 * depth * Mathf.Tan(BaseFov * .5f * Mathf.Deg2Rad));
            return new Vector2(.5f + local.x * scale / eye.aspect, .5f - local.y * scale);
        }

    }

    public partial class HunterHUD
    {
        RangeNumber[] rangeNumbers;
        readonly List<(DamageBurst burst, RangeNumber number)> combatNumbers = new();

        internal void RecordDamage(Transform target, Vector3 point, float amount, bool critical, bool killed)
        {
            // Grow only to the peak number of simultaneous hits, including fusion blasts.
            // Keep slots stable while alive so unrelated targets never inherit an anchor.
            int free = -1;
            for (int i = 0; i < combatNumbers.Count; i++)
            {
                var entry = combatNumbers[i].burst;
                if (!entry.Visible) { free = i; continue; }
                if (entry.Target != target || entry.Killed) continue;
                entry.Add(target, point, amount, critical, killed);
                return;
            }
            if (free < 0)
            {
                free = combatNumbers.Count;
                var number = new RangeNumber();
                // Let the existing sight and scope mask draw over the figures.
                battle.Insert(battle.IndexOf(ink), number);
                combatNumbers.Add((new DamageBurst(), number));
            }
            combatNumbers[free].burst.Add(target, point, amount, critical, killed);
        }

        void DrawCombatNumbers(bool visible)
        {
            foreach (var (burst, number) in combatNumbers)
            {
                bool shown = burst.Follow() && visible && number.Draw(burst, this);
                Show(number, shown);
            }
        }

        // A single shot only needs the large number. Further hits bring up
        // the recent shots in a separate, upward-moving column, newest below.
        sealed class RangeNumber : VisualElement
        {
            static readonly Color Core = new Color32(255, 220, 62, 255);
            readonly Label total = new() { pickingMode = PickingMode.Ignore };
            readonly Label face = new() { pickingMode = PickingMode.Ignore };
            readonly Label[] trail = new Label[DamageBurst.Capacity];
            DamageBurst displayed;
            double displayedAt = -1;
            bool critical;
            float indent;

            internal RangeNumber()
            {
                pickingMode = PickingMode.Ignore;
                usageHints = UsageHints.DynamicTransform;
                AddToClassList("range-anchor");
                total.AddToClassList("range-damage");
                total.AddToClassList("range-combo");
                total.AddToClassList("stretch");
                face.AddToClassList("stretch");
                face.AddToClassList("damage-face");
                total.Add(face);
                Add(total);
                for (int i = 0; i < trail.Length; i++)
                {
                    var label = trail[i] = new Label { pickingMode = PickingMode.Ignore };
                    label.usageHints = UsageHints.DynamicTransform;
                    label.AddToClassList("stretch");
                    label.AddToClassList("damage-round");
                    Show(label, false);
                    Add(label);
                }
                generateVisualContent += PaintGlow;
            }

            void PaintGlow(MeshGenerationContext ctx)
            {
                Color tint = critical ? new Color(1, .38f, .035f) : new Color(1, .055f, .12f);
                var center = contentRect.center + Vector2.right * indent;
                float half = total.text.Length * 7.1f - (total.text.Contains('.') ? 3.5f : 0);
                var end = Vector2.right * Mathf.Max(1, half - 5);
                var p = ctx.painter2D;
                p.lineCap = LineCap.Round;
                for (int i = 0; i < 10; ++i)
                    Stroke(p, center - end, center + end, Alpha(tint, (critical ? .33f : 1) * (.006f + i * .0075f)), 39 - i * 3);
            }

            static string Format(float amount) => amount.ToString("0.#", CultureInfo.InvariantCulture);

            void Refresh(DamageBurst burst)
            {
                displayed = burst;
                displayedAt = burst.LastHit;
                critical = burst.Critical;
                total.text = face.text = Format(burst.Total);
                face.style.color = critical ? Core : Color.white;
                total.EnableInClassList("range-core", critical);
                indent = 8 + 6 * total.text.Length;
                total.style.translate = new Translate(indent, 0);
                for (int i = 0; i < burst.Count; i++)
                {
                    var shot = burst.Shots[i];
                    trail[i].text = Format(shot.Amount);
                    trail[i].style.color = shot.Critical ? Core : Color.white;
                }
                MarkDirtyRepaint();
            }

            internal bool Draw(DamageBurst burst, HunterHUD hud)
            {
                var player = hud.h;
                // The range drones have a uniform head height. A boss or vehicle
                // can fill the whole screen, so follow the actual contact there.
                bool studio = hud.studioHud != null;
                var anchor = studio ? burst.Position + Vector3.up * .22f : burst.Impact;
                var v = player.eye.WorldToViewportPoint(anchor);
                if (v.z <= 0 || v.x < 0 || v.x > 1 || v.y < 0 || v.y > 1) return false;

                if (displayed != burst || displayedAt != burst.LastHit) Refresh(burst);
                float age = burst.Age;
                var aim = player.DamageAnchor(anchor);
                var size = (studio ? hud.root : hud.battle).contentRect.size;
                float x = aim.x * size.x;
                float y = aim.y * size.y;
                float rise = player.Scope > 0 ? 60 : 32;
                if (studio)
                {
                    // A raised drone fills much more of the frame on a knife hit.
                    // Use its projected radius, including when looking straight up.
                    x = v.x * size.x;
                    float radius = .55f * size.y / (2 * v.z * Mathf.Tan(player.BaseFov * .5f * Mathf.Deg2Rad));
                    rise = radius + (hud.studioGuide ? 36 : 18);
                    if (hud.lensVisible) rise = Mathf.Max(rise, 108);
                }
                else
                {
                    // The enemy bar extends 44 px on either side of its centre.
                    // Keep the whole column beside it, including the killing shot.
                    float center = player.DamageAnchor(burst.Position).x * size.x;
                    float right = Mathf.Max(x + 12, center + 69);
                    x = right + indent + 42 <= size.x
                        ? right
                        : Mathf.Min(x - 12, center - 57) - indent - 33;
                }
                float lift = 12 * Mathf.SmoothStep(0, 1, age / .24f);
                x = Mathf.Clamp(x, 23, size.x - indent - 42);
                y = Mathf.Clamp(y - rise - lift, 22, size.y - 22);
                style.translate = new Translate(x, y);
                style.opacity = 1 - Mathf.SmoothStep(0, 1, (age - DamageBurst.StackWindow) / DamageBurst.FadeTime);
                float pop = 1 + .23f * (1 - Mathf.SmoothStep(0, 1, age / .15f));
                total.style.scale = new Scale(new Vector3(pop, pop, 1));

                float offset = 0;
                for (int i = 0; i < trail.Length; i++)
                {
                    var label = trail[i];
                    bool show = burst.Count > 1 && i < burst.Count;
                    if (show)
                    {
                        float elapsed = (float)(Time.timeAsDouble - burst.Shots[i].At);
                        offset = Mathf.Max(offset + 16, 33 + 61 * elapsed);
                        float opacity = 1 - Mathf.SmoothStep(0, 1, (elapsed - .34f) / (DamageBurst.TrailTime - .34f));
                        show = opacity > 0 && y - offset >= 8;
                        if (show)
                        {
                            label.style.translate = new Translate(0, -offset);
                            label.style.opacity = opacity;
                        }
                    }
                    Show(label, show);
                }
                return true;
            }
        }

        bool DrawRangeNumbers()
        {
            var range = h.rangePreview;
            if (!range) return false;
            bool visible = false;
            for (int i = 0; i < rangeNumbers.Length; ++i)
            {
                var number = rangeNumbers[i];
                bool shown = range.TryGetBurst(i, out var burst) && number.Draw(burst, this);
                Show(number, shown);
                visible |= shown;
            }
            return visible;
        }
    }
}
