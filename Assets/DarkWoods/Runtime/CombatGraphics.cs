using UnityEngine;
using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class HunterHUD
    {
        static Vector2 WheelPoint(float angle, float radius) => new(Mathf.Sin(angle) * radius, -Mathf.Cos(angle) * radius);
        static void Stroke(Painter2D p, Vector2 a, Vector2 b, Color color, float width)
        {
            p.strokeColor = color; p.lineWidth = width; p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
        }
        static Color Alpha(Color c, float a) { c.a = a; return c; }
        static void Polygon(Painter2D p, Vector2 center, float radius, int sides, Color color, float width, bool fill = false)
        {
            p.fillColor = p.strokeColor = color; p.lineWidth = width; p.BeginPath(); p.MoveTo(center + WheelPoint(0, radius));
            for (int i = 1; i < sides; i++) p.LineTo(center + WheelPoint(i * Mathf.PI * 2 / sides, radius));
            p.ClosePath(); if (fill) p.Fill(); else p.Stroke();
        }
        static void Sector(Painter2D p, Vector2 center, float start, float stop, Color color)
        {
            p.fillColor = color; p.BeginPath(); p.MoveTo(center + WheelPoint(start, 86));
            for (int i = 0; i <= 14; i++) p.LineTo(center + WheelPoint(Mathf.Lerp(start, stop, i / 14f), 206));
            for (int i = 14; i >= 0; i--) p.LineTo(center + WheelPoint(Mathf.Lerp(start, stop, i / 14f), 86));
            p.ClosePath(); p.Fill();
        }

        // Endflower Obsidian & Bone-Ivory Tab Medkit Wheel
        void PaintWheel(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; var center = dial.contentRect.center; float step = 2 * Mathf.PI / Sectors;
            Polygon(p, center, 86, 80, new Color(0.085f, 0.085f, 0.078f, 0.96f), 1, true);
            for (int i = 0; i < Sectors; i++)
            {
                bool loaded = i < quick.Count;
                bool active = i == sector;
                Color fill = active
                    ? (loaded ? new Color(0.937f, 0.922f, 0.875f, 0.94f) : new Color(0.24f, 0.24f, 0.21f, 0.92f))
                    : (loaded ? new Color(0.145f, 0.145f, 0.132f, 0.94f) : new Color(0.095f, 0.095f, 0.088f, 0.88f));
                Sector(p, center, (i - .5f) * step + .012f, (i + .5f) * step - .012f, fill);

                Vector2 icon = center + WheelPoint(i * step, 145);
                if (!loaded)
                {
                    EndflowerUI.Diamond(p, icon, 3.6f, Alpha(EndflowerUI.Stone, 0.55f), false, 1.15f);
                    continue;
                }
                Color boxCol = active ? EndflowerUI.Ink : EndflowerUI.Ivory;
                Color crossCol = active ? EndflowerUI.Ivory : EndflowerUI.Obsidian;
                Stroke(p, icon + new Vector2(-16, -4), icon + new Vector2(16, -4), boxCol, 22);
                Stroke(p, icon + new Vector2(-6, -4), icon + new Vector2(6, -4), crossCol, 3);
                Stroke(p, icon + new Vector2(0, -10), icon + new Vector2(0, 2), crossCol, 3);
            }
            Polygon(p, center, 206, 96, Alpha(EndflowerUI.Ivory, 0.72f), 1.4f);
            Polygon(p, center, 211, 96, Alpha(EndflowerUI.Ivory, 0.22f), 1f);
            Polygon(p, center, 86, 72, Alpha(EndflowerUI.Ivory, 0.55f), 1.2f);
            // Cardinal outer hollow diamonds
            for (int i = 0; i < 4; i++)
                EndflowerUI.Diamond(p, center + WheelPoint(i * Mathf.PI * 0.5f, 212), 4f, EndflowerUI.Ivory, false, 1.1f);
            if (sector >= 0)
                EndflowerUI.Diamond(p, center + direction.normalized * 74, 4.5f, EndflowerUI.Ivory, true);
        }

        void BoundsLines(Painter2D p, Bounds bounds, Vector2 size)
        {
            var min = bounds.min; var max = bounds.max;
            for (int i = 0; i < 8; i++) for (int bit = 1; bit <= 4; bit *= 2)
            {
                if ((i & bit) != 0) continue; var a = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                var b = a; if (bit == 1) b.x = max.x; else if (bit == 2) b.y = max.y; else b.z = max.z;
                var va = h.eye.WorldToViewportPoint(a); var vb = h.eye.WorldToViewportPoint(b); if (va.z <= 0 || vb.z <= 0) continue;
                Stroke(p, new Vector2(va.x * size.x, (1 - va.y) * size.y), new Vector2(vb.x * size.x, (1 - vb.y) * size.y), Alpha(EndflowerUI.Ivory, .55f), 1);
            }
        }

        void PaintCombat(MeshGenerationContext ctx)
        {
            if (!h || !h.eye) return; var p = ctx.painter2D; var rect = ink.contentRect; var c = rect.center;
            if (h.arena.mode == Arena.Mode.基础 || h.arena.mode == Arena.Mode.恐怖) return;

            // Signature 4 outer corner bone-ivory registration squares matching the Start Screen
            if (h.Scope <= 0) EndflowerUI.DrawCornerSquares(p, rect, 22f, 6f, 0.88f);

            if (h.arena.mode == Arena.Mode.射击 && Time.time - h.defenseTime < .8f)
            {
                Color edge = Alpha(EndflowerUI.PolarRed, (1 - (Time.time - h.defenseTime) / .8f) * .55f);
                Stroke(p, new Vector2(5, 0), new Vector2(5, rect.height), edge, 10); Stroke(p, new Vector2(rect.width - 5, 0), new Vector2(rect.width - 5, rect.height), edge, 10);
            }
            if (h.arena.mode == Arena.Mode.经典靶场)
            {
                float gap = Time.time - h.attackTime < .15f ? 7.5f : 4.5f;
                for (int i = 0; i < 4; i++) { var dir = WheelPoint(i * Mathf.PI / 2, 1); Stroke(p, c + dir * gap, c + dir * (gap + 5), Color.black, 3); Stroke(p, c + dir * gap, c + dir * (gap + 5), Color.white, 1.3f); }
                if (h.confirmed && Time.time - h.attackTime < .15f) for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2) Stroke(p, c + new Vector2(x, y) * 7, c + new Vector2(x, y) * 13, EndflowerUI.Ivory, 2);
                return;
            }
            bool studioAim = h.CampaignFirstPerson && !h.ThirdPersonPreview && h.HasStudioWeapon;
            if (studioAim)
            {
                // 实时目镜已绘制分划与瞄准点。保留后续的受伤、首领和命中提示。
                if (!CampaignLens) PaintStudioDot(p, c);
            }
            else if (h.Scope > 0)
            {
                float r = Mathf.Min(rect.width, rect.height) * .445f;
                float outer = rect.size.magnitude;
                p.strokeColor = Color.black; p.lineWidth = outer - r;
                p.BeginPath(); p.Arc(c, (outer + r) * .5f, Angle.Degrees(0), Angle.Degrees(360)); p.Stroke();
                Polygon(p, c, r, 96, new Color(.14f, .14f, .13f), 5);
                for (int i = 0; i < 4; i++)
                {
                    var d = WheelPoint(i * Mathf.PI * .5f, 1); var cross = new Vector2(d.y, -d.x);
                    Stroke(p, c + d * 3, c + d * r, Color.black, 1.5f);
                    Stroke(p, c + d * r * .57f, c + d * r, Color.black, 5);
                    for (int j = 1; j <= 6; j++) Stroke(p, c + d * r * .078f * j - cross * 4, c + d * r * .078f * j + cross * 4, Color.black, 1.6f);
                }
                Polygon(p, c, 2, 6, EndflowerUI.PolarityAccent(h.slot), 1, true);
            }
            else
            {
                float gap = 7f + h.RecoilSpread;
                for (int i = 0; i < 4; i++)
                {
                    Vector2 d = WheelPoint(i * Mathf.PI * .5f, 1);
                    Stroke(p, c + d * gap, c + d * (gap + 8f), new Color(0, 0, 0, 0.45f), 2.8f);
                    Stroke(p, c + d * gap, c + d * (gap + 8f), EndflowerUI.Ivory, 1.4f);
                }
            }
            if (!studioAim) Polygon(p, c, 1.4f, 4, EndflowerUI.Ivory, 1, true);
            if (!h.arena.IsPolarity) return;
            if (h.showHitboxes) foreach (var m in h.arena.Monsters) if (m && m.isActiveAndEnabled)
                foreach (var shape in m.GetComponentsInChildren<Collider>()) if (shape.enabled) BoundsLines(p, shape.bounds, rect.size);
            if (h.ThirdPersonPreview && guardAmount > .01f)
            {
                Color field = Effects.Polar(h.slot);
                float pulse = h.absorbed ? Mathf.Clamp01(1 - (Time.time - h.defenseTime) * 2.7f) : 0;
                float radius = rect.height * (.45f - .095f * guardAmount + .03f * pulse);
                for (int k = 0; k < 3; k++)
                {
                    float r = radius * (1 + k * .09f);
                    float phase = Time.time * (k == 1 ? -.23f : .16f);
                    Polygon(p, c, r, 96, Alpha(field, guardAmount * (.27f + .4f * pulse)), k == 1 ? 2 : 1);
                    for (int i = 0; i < 12; i++)
                    {
                        float a = phase + i * Mathf.PI / 6;
                        var u = WheelPoint(a, r); var v = WheelPoint(a + .524f, r);
                        Stroke(p, c + u, c + Vector2.Lerp(u, v, .74f), Alpha(field, .51f * guardAmount), 1.3f);
                        if (k == 0) Polygon(p, c + u, 6 + 5 * pulse, 4, Alpha(Color.Lerp(field, Color.white, .65f), guardAmount), 1.6f);
                        if (k == 2) for (int j = 0; j < 8; j++)
                        {
                            float tick = a + j * .06545f;
                            Stroke(p, c + WheelPoint(tick, r - 4), c + WheelPoint(tick, r + (j == 0 ? 17 : 3)), Alpha(field, .82f * guardAmount), j == 0 ? 3 : 1);
                        }
                    }
                }
                if (pulse > 0) Polygon(p, c, radius * (1.45f - pulse), 64, Alpha(Color.Lerp(field, Color.white, .5f), pulse), 5 * pulse);
            }
            bool marked = studioAim && PaintCampaignImpact(p, c);
            float age = Time.time - h.attackTime;
            if (!marked && age < (h.critical ? .19f : .105f) && h.confirmed) for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2)
            {
                var d = new Vector2(x, y); Stroke(p, c + d * 11, c + d * 23, h.critical ? EndflowerUI.Ivory : EndflowerUI.PolarityAccent(h.slot), 2.4f);
            }
            if (!marked && age < .24f && !h.confirmed && h.attackTime > -1)
            {
                var hit = CombatProjection(h.contactPoint);
                if (hit.z > 0) Polygon(p, new Vector2(hit.x * rect.width, (1 - hit.y) * rect.height), 6 + age * 54, 18, Alpha(EndflowerUI.Stone, 1 - age / .24f), 1.8f);
            }
            float damageAge = Time.time - h.defenseTime;
            if (damageAge < .42f)
            {
                float t = 1 - damageAge / .42f;
                if (h.absorbed) return;
                var v = h.transform.InverseTransformDirection(-h.incomingDir);
                Vector2 flat = new Vector2(v.x, -v.z);
                bool hasDir = flat.sqrMagnitude > 1e-4f;
                Vector2 dir = hasDir ? flat.normalized : Vector2.zero;
                if (hasDir) Stroke(p, c + dir * 104, c + dir * 123, Alpha(h.defenseColor, t), 3);
                if (damageAge < .13f)
                {
                    Color edge = Alpha(new Color(1, .045f, .025f), (hasDir ? .3f : .24f) * (1 - damageAge / .13f));
                    if (!hasDir)
                    {
                        Stroke(p, new Vector2(7, 0), new Vector2(7, rect.height), edge, 14);
                        Stroke(p, new Vector2(rect.width - 7, 0), new Vector2(rect.width - 7, rect.height), edge, 14);
                        Stroke(p, new Vector2(0, 7), new Vector2(rect.width, 7), edge, 14);
                        Stroke(p, new Vector2(0, rect.height - 7), new Vector2(rect.width, rect.height - 7), edge, 14);
                    }
                    else if (Mathf.Abs(dir.x) > Mathf.Abs(dir.y)) { float x = dir.x > 0 ? rect.width - 7 : 7; Stroke(p, new Vector2(x, 0), new Vector2(x, rect.height), edge, 14); }
                    else { float y = dir.y > 0 ? rect.height - 7 : 7; Stroke(p, new Vector2(0, y), new Vector2(rect.width, y), edge, 14); }
                }
            }
        }
    }
}
