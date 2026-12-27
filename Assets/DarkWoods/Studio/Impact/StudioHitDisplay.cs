using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Result = DarkWoods.StudioRange.Result;

namespace DarkWoods
{
    public partial class HunterHUD
    {
        Label rangePrompt;
        float promptTime;
        int revision = -1;
        bool paintedMarker;

        void RangeControls()
        {
            var range = h.rangePreview;
            if (!range) return;
            var row = new VisualElement();
            row.AddToClassList("studio-row");
            var drill = new Button(() => { range.NextDrill(); OpenStudioTools(); })
                { name = "studio-targets", text = "G　" + range.ModeName };
            var compare = new Button(() => { range.Compare(); OpenStudioTools(); })
                { name = "studio-compare", text = range.Enhanced ? "J　打击感样板" : "J　原版反馈" };
            drill.EnableInClassList("current", range.Active);
            compare.EnableInClassList("current", range.Enhanced);
            compare.SetEnabled(range.Active);
            row.Add(drill);
            row.Add(compare);
            studioTools.Add(row);
        }

        bool UpdateRange(bool available)
        {
            var range = h.rangePreview;
            if (!range || !available) return false;
            if (Keyboard.current != null)
            {
                if (Keyboard.current.gKey.wasPressedThisFrame) range.NextDrill();
                if (range.Active && Keyboard.current.jKey.wasPressedThisFrame) range.Compare();
            }
            bool aiming = range.Active && h.HasStudioWeapon;
            if (revision != range.Revision)
            {
                revision = range.Revision;
                promptTime = Time.time;
                rangePrompt.text = range.Active
                    ? $"{range.ModeName}  /  {(range.Enhanced ? "打击感样板" : "原版反馈")}　　G 换靶　 J 对比　 H 数据"
                    : "";
            }
            float opacity = Mathf.Clamp01((promptTime + 5 - Time.time) * 2);
            Show(rangePrompt, aiming && opacity > 0);
            if (opacity > 0) rangePrompt.style.opacity = opacity;
            // Repaint once more after fade-out to clear the last retained frame.
            bool marker = aiming && range.Last != Result.None && Time.time - range.HitTime < (studioGuide ? 1.5f : .35f);
            if (paintedMarker || marker) studioHud.MarkDirtyRepaint();
            paintedMarker = marker;
            return aiming;
        }

        string RangeSummary()
        {
            var r = h.rangePreview;
            if (!r || !r.Active || !h.HasStudioWeapon) return "";
            if (!r.Enhanced) return "　原版反馈";
            if (r.Last == Result.None) return "　瞄准发光镜组";
            if (r.Remaining <= 0) return $"　{r.Description}　用时 {h.lastTTK:0.00} 秒";
            return $"　{r.Description}　伤害 {r.Damage:0.#}　剩余 {r.Remaining:0.#}/{r.Capacity:0}";
        }

        void PaintRange(Painter2D p, Vector2 center)
        {
            var range = h.rangePreview;
            if (!range || !range.Active || !range.Enhanced || !h.HasStudioWeapon || range.Last == Result.None) return;
            float age = Time.time - range.HitTime;
            if (studioGuide && !lensVisible && age < 1.5f && range.LastTarget && range.Remaining > 0)
            {
                var v = h.eye.WorldToViewportPoint(range.LastTarget.transform.position + Vector3.up * .99f);
                if (v.z > 0)
                {
                    var a = Vector2.Scale(studioHud.contentRect.size, new Vector2(v.x, 1 - v.y)) - Vector2.right * 34;
                    var end = Vector2.right * 68;
                    float alpha = Mathf.Clamp01((1.5f - age) * 5);
                    Stroke(p, a, a + end, new Color(.025f,.043f,.052f,.78f * alpha), 5);
                    float fraction = (range.Remaining + range.Damage * Mathf.Exp(-age * 10)) / range.Capacity;
                    Stroke(p, a, a + end * fraction, Alpha(gold, alpha), 3);
                    Stroke(p, a, a + end * (range.Remaining / range.Capacity), Alpha(Color.white, alpha), 3);
                }
            }
            PaintImpactMarker(p, center, range.Last, age);
        }

        static void PaintStudioDot(Painter2D p, Vector2 center)
        {
            Polygon(p, center, 2.3f, 16, new Color(0, 0, 0, .56f), 1, true);
            Polygon(p, center, 1.45f, 16, Color.white, 1, true);
        }

        // 只接管本次已交给摄影棚反馈的命中。其他武器及机关继续走原有提示。
        bool PaintCampaignImpact(Painter2D p, Vector2 center)
        {
            var range = h.combatImpact;
            if (!range || !range.Active || !range.Enhanced || range.Last == Result.None ||
                range.HitTime < h.attackTime) return false;
            PaintImpactMarker(p, center, range.Last, Time.time - range.HitTime);
            return true;
        }

        static void PaintImpactMarker(Painter2D p, Vector2 center, Result type, float age)
        {
            bool dead = type == Result.Destroyed || type == Result.Shattered;
            bool core = type == Result.Lens || type == Result.Shattered;
            bool missed = type == Result.Deflected || type == Result.Immune;
            float t = age / (dead ? .30f : core ? .155f : missed ? .18f : .11f);
            if (t >= 1) return;
            float opacity = 1 - t * t;
            if (missed)
            {
                var tint = type == Result.Deflected ? new Color(.55f,.88f,1) : new Color(.88f,.57f,1);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var tip = center + Vector2.right * (sign * (10 + 13 * t));
                    for (int j = -1; j <= 1; j += 2)
                        Stroke(p, tip, tip + new Vector2(-sign*4, j*5), Alpha(tint, opacity), 1.7f);
                }
                return;
            }
            float gap = 5 + 6 * Mathf.Exp(-age * 55) + (dead ? 7*t : 0);
            Color color = core ? new Color(1,.78f,.31f) : dead ? new Color(1,.42f,.2f) : Color.white;
            for (int i = 0; i < 4; ++i)
            {
                var dir = WheelPoint((i+.5f)*Mathf.PI*.5f, 1);
                Vector2 a = center + dir*gap, b = a + dir*(dead ? 11 : core ? 8 : 6);
                Stroke(p,a,b,new Color(.04f,.04f,.05f,.73f * opacity),dead ? 5 : 3.7f);
                Stroke(p,a,b,Alpha(color,opacity),dead ? 3 : 1.9f);
                if (dead) Stroke(p,b+dir*3,b+dir*6,Alpha(Color.white,opacity),2);
            }
        }
    }
}
