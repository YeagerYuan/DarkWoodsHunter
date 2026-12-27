using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DarkWoods
{
    // Shared Endflower (终焉之兰) design tokens, cached art assets, and Painter2D architectural primitives.
    internal static class EndflowerUI
    {
        public static readonly Color Obsidian = new Color32(23, 23, 21, 255);
        public static readonly Color ObsidianPanel = new Color32(23, 23, 21, 240);
        public static readonly Color ObsidianSoft = new Color32(23, 23, 21, 214);
        public static readonly Color ObsidianCell = new Color32(31, 31, 28, 255);
        public static readonly Color Ivory = new Color32(239, 235, 223, 255);
        public static readonly Color IvorySoft = new Color32(239, 235, 223, 185);
        public static readonly Color IvoryMuted = new Color32(188, 185, 176, 255);
        public static readonly Color Stone = new Color32(156, 155, 148, 255);
        public static readonly Color Hairline = new Color32(239, 235, 223, 86);
        public static readonly Color HairlineStrong = new Color32(239, 235, 223, 178);
        public static readonly Color Ink = new Color32(28, 28, 25, 255);
        public static readonly Color PolarRed = new Color32(217, 68, 58, 255);
        public static readonly Color PolarBlue = new Color32(66, 136, 212, 255);
        public static readonly Color DamageTrail = new Color32(204, 72, 62, 245);
        public static readonly Color WarnAmber = new Color32(218, 156, 86, 255);

        static readonly Dictionary<string, Texture2D> ArtCache = new();
        static Font cachedSerif;
        static bool serifChecked;

        public static Font SerifFont
        {
            get
            {
                if (!serifChecked)
                {
                    serifChecked = true;
                    try
                    {
                        cachedSerif = Font.CreateDynamicFontFromOSFont(
                            new[] { "STZhongsong", "Songti SC", "SimSun", "Noto Serif CJK SC", "NSimSun" }, 32);
                    }
                    catch { cachedSerif = null; }
                }
                return cachedSerif ? cachedSerif : HunterHUD.UiFont;
            }
        }

        public static void ApplySerif(VisualElement el)
        {
            if (el == null) return;
            var f = SerifFont;
            if (f) el.style.unityFontDefinition = FontDefinition.FromFont(f);
        }

        public static Texture2D Art(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (ArtCache.TryGetValue(name, out var tex)) return tex;
            tex = Resources.Load<Texture2D>("DarkWoodsUI/Art/" + name);
            ArtCache[name] = tex;
            return tex;
        }

        public static Texture2D OrchidCrest => Art("OrchidCrest");
        public static Texture2D GradientRule => Art("GradientRule");

        public static string WeaponArtKey(Item kind) => kind switch
        {
            Item.红枪 or Item.蓝枪 => "wpn_pistol",
            Item.红色步枪 or Item.蓝色步枪 => "wpn_rifle",
            Item.红狙 or Item.蓝狙 => "wpn_sniper",
            Item.沙漠之蝎红 or Item.沙漠之蝎蓝 => "wpn_smg",
            Item.壹之反转 or Item.零之顺转 => "wpn_orb",
            Item.刀 => "wpn_blade",
            _ => null
        };

        public static Texture2D WeaponIcon(Item kind) => Art(WeaponArtKey(kind));
        public static Texture2D WeaponAccentIcon(Item kind)
        {
            var key = WeaponArtKey(kind);
            return key != null ? Art(key + "_accent") : null;
        }

        public static Texture2D ItemIcon(Item kind)
        {
            var wpn = WeaponArtKey(kind);
            if (wpn != null) return Art(wpn);
            return kind switch
            {
                Item.红弹 or Item.蓝弹 => Art("item_ammo"),
                Item.急救包 => Art("item_medkit"),
                Item.跳跃型装置 => Art("item_jump"),
                Item.无限弹药装置 => Art("item_infammo"),
                Item.巴贝奇的工业核心 => Art("item_token_babbage"),
                Item.利维坦的守卫核心 => Art("item_token_leviathan"),
                Item.赫尔墨斯的通讯核心 => Art("item_token_hermes"),
                _ => null
            };
        }

        public static Color PolarityAccent(int slot) => slot == 0 ? PolarRed : slot == 1 ? PolarBlue : Ivory;

        public static Color ItemPolarityColor(Item kind)
        {
            if (kind == Item.红弹 || kind.Slot() == 0) return PolarRed;
            if (kind == Item.蓝弹 || kind.Slot() == 1) return PolarBlue;
            return Ivory;
        }

        public static void Line(Painter2D p, Vector2 a, Vector2 b, Color c, float width = 1f)
        {
            p.strokeColor = c;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        public static void RectFill(Painter2D p, float x, float y, float w, float h, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(new Vector2(x, y));
            p.LineTo(new Vector2(x + w, y));
            p.LineTo(new Vector2(x + w, y + h));
            p.LineTo(new Vector2(x, y + h));
            p.ClosePath();
            p.Fill();
        }

        public static void Diamond(Painter2D p, Vector2 center, float radius, Color c, bool fill = false, float width = 1.15f)
        {
            p.fillColor = p.strokeColor = c;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(center + new Vector2(0, -radius));
            p.LineTo(center + new Vector2(radius, 0));
            p.LineTo(center + new Vector2(0, radius));
            p.LineTo(center + new Vector2(-radius, 0));
            p.ClosePath();
            if (fill) p.Fill();
            else p.Stroke();
        }

        public static Rect Box(VisualElement el) => el != null ? new Rect(0, 0, el.layout.width, el.layout.height) : Rect.zero;

        // Four tiny bone-ivory corner registration squares matching the Start Screen.
        public static void DrawCornerSquares(Painter2D p, Rect r, float inset = 22f, float size = 6f, float alpha = 0.92f)
        {
            if (r.width < 120 || r.height < 120) return;
            var c = new Color(Ivory.r, Ivory.g, Ivory.b, alpha);
            float h = size * 0.5f;
            RectFill(p, inset - h, inset - h, size, size, c);
            RectFill(p, r.width - inset - h, inset - h, size, size, c);
            RectFill(p, inset - h, r.height - inset - h, size, size, c);
            RectFill(p, r.width - inset - h, r.height - inset - h, size, size, c);
        }

        // Subtle architectural frame with 4 corner hollow diamonds & optional micro-ticks.
        public static void DrawArchitecturalFrame(Painter2D p, Rect r, bool drawTicks = true, float borderAlpha = 0.58f)
        {
            if (r.width < 24 || r.height < 24) return;
            var line = new Color(Ivory.r, Ivory.g, Ivory.b, borderAlpha);
            var dim = new Color(Ivory.r, Ivory.g, Ivory.b, 0.88f);
            float pad = 4.5f;
            float x0 = pad, y0 = pad, x1 = r.width - pad, y1 = r.height - pad;
            Line(p, new Vector2(x0, y0), new Vector2(x1, y0), line, 1f);
            Line(p, new Vector2(x1, y0), new Vector2(x1, y1), line, 1f);
            Line(p, new Vector2(x1, y1), new Vector2(x0, y1), line, 1f);
            Line(p, new Vector2(x0, y1), new Vector2(x0, y0), line, 1f);

            // Corner hollow diamonds centered cleanly on the 4 corners
            float d = 4.2f;
            var bg = ObsidianPanel;
            foreach (var pt in new[] {
                new Vector2(x0, y0),
                new Vector2(x1, y0),
                new Vector2(x1, y1),
                new Vector2(x0, y1)
            })
            {
                Diamond(p, pt, d, bg, true);
                Diamond(p, pt, d, dim, false, 1.15f);
            }

            if (drawTicks)
            {
                var tickC = new Color(Ivory.r, Ivory.g, Ivory.b, 0.55f);
                for (int i = 0; i < 4; i++)
                {
                    RectFill(p, x1 - 36 + i * 5, y0 + 5, 2.5f, 2.5f, tickC);
                    RectFill(p, x0 + 12 + i * 5, y1 - 8, 2.5f, 2.5f, tickC);
                }
            }
        }

        // Subtle dark perspective dot-grid on modal overlays (Pause / Settings / Bag).
        public static void DrawDotGrid(Painter2D p, Rect r, float spacing = 36f, float alpha = 0.08f)
        {
            if (r.width < 60 || r.height < 60) return;
            var dot = new Color(Ivory.r, Ivory.g, Ivory.b, alpha);
            for (float y = spacing * 0.5f; y < r.height; y += spacing)
                for (float x = spacing * 0.5f; x < r.width; x += spacing)
                    RectFill(p, x, y, 1.4f, 1.4f, dot);
        }

        // Scheme C Boss bar whiskers: [■]────◇ on both ends.
        public static void DrawBossWhiskers(Painter2D p, Rect r)
        {
            if (r.width < 200) return;
            float y = r.height * 0.5f;
            float barLeft = 56f, barRight = r.width - 56f;
            var lineC = new Color(Ivory.r, Ivory.g, Ivory.b, 0.72f);
            var sqC = Ivory;
            // Left square + whisker + diamond
            RectFill(p, barLeft - 11f, y - 2.5f, 5f, 5f, sqC);
            Line(p, new Vector2(10f, y), new Vector2(barLeft - 14f, y), lineC, 1f);
            Diamond(p, new Vector2(6f, y), 4f, Ivory, false, 1.1f);
            // Right square + whisker + diamond
            RectFill(p, barRight + 6f, y - 2.5f, 5f, 5f, sqC);
            Line(p, new Vector2(barRight + 14f, y), new Vector2(r.width - 10f, y), lineC, 1f);
            Diamond(p, new Vector2(r.width - 6f, y), 4f, Ivory, false, 1.1f);
        }

        // Scheme B Top-Left Objective hairline with hollow diamond at right tip.
        public static void DrawObjectiveRule(Painter2D p, Rect r)
        {
            if (r.width < 30) return;
            float y = r.height * 0.5f;
            Line(p, new Vector2(0, y), new Vector2(r.width - 10f, y), new Color(Ivory.r, Ivory.g, Ivory.b, 0.72f), 1f);
            Diamond(p, new Vector2(r.width - 5f, y), 4f, Ivory, false, 1.1f);
        }

        // Scheme B Bottom-Right Open Architectural L-Bracket with hollow diamonds and corner square.
        public static void DrawWeaponBracket(Painter2D p, Rect r)
        {
            if (r.width < 60 || r.height < 40) return;
            float right = r.width - 6f;
            float bottom = r.height - 6f;
            var lineC = new Color(Ivory.r, Ivory.g, Ivory.b, 0.78f);
            Line(p, new Vector2(10f, bottom), new Vector2(right, bottom), lineC, 1f);
            Line(p, new Vector2(right, bottom), new Vector2(right, 10f), lineC, 1f);
            // Tiny micro-ticks along bottom rail
            var tick = new Color(Ivory.r, Ivory.g, Ivory.b, 0.36f);
            for (float x = 22f; x < right - 18f; x += 14f)
                Line(p, new Vector2(x, bottom), new Vector2(x, bottom - 3f), tick, 1f);
            // Corner solid square
            RectFill(p, right - 3f, bottom - 3f, 6f, 6f, Ivory);
            // Open tip hollow diamonds
            Diamond(p, new Vector2(6f, bottom), 3.8f, Ivory, false, 1.1f);
            Diamond(p, new Vector2(right, 6f), 3.8f, Ivory, false, 1.1f);
        }

        // Scheme B 3 geometric weapon channel diamonds (Red / Blue / Blade).
        public static void DrawChannelDiamonds(Painter2D p, Rect r, int activeSlot, bool hasRed, bool hasBlue, bool hasBlade)
        {
            float cy = r.height * 0.5f;
            float[] xs = { 10f, 27f, 44f };
            bool[] has = { hasRed, hasBlue, hasBlade };
            Color[] cols = { PolarRed, PolarBlue, Ivory };
            for (int i = 0; i < 3; i++)
            {
                var c = cols[i];
                bool active = i == activeSlot;
                float rad = active ? 5.2f : 4.2f;
                if (active)
                {
                    Diamond(p, new Vector2(xs[i], cy), rad, c, true);
                    Diamond(p, new Vector2(xs[i], cy), rad + 2.2f, new Color(c.r, c.g, c.b, 0.55f), false, 1f);
                }
                else
                {
                    var dim = new Color(c.r, c.g, c.b, has[i] ? 0.65f : 0.22f);
                    Diamond(p, new Vector2(xs[i], cy), rad, dim, false, 1.15f);
                }
            }
        }

        // Start-Screen-style double-pillar header bracket (used by Settings & Inventory).
        public static void DrawTitleOrnament(Painter2D p, Rect r)
        {
            if (r.width < 80 || r.height < 36) return;
            var lineC = new Color(Ivory.r, Ivory.g, Ivory.b, 0.65f);
            float rightLine = r.width - 14f;
            // Left double vertical ivory pillar
            RectFill(p, 0, 5, 3.5f, r.height - 10, Ivory);
            RectFill(p, 6, 5, 1.5f, r.height - 10, new Color(Ivory.r, Ivory.g, Ivory.b, 0.72f));
            // Top hairline bracket with diamond & micro-ticks
            Line(p, new Vector2(14, 1.5f), new Vector2(rightLine, 1.5f), lineC, 1f);
            Line(p, new Vector2(rightLine, 1.5f), new Vector2(rightLine, 14), lineC, 1f);
            Diamond(p, new Vector2(r.width - 5.5f, 9), 3.4f, Ivory, false, 1f);
            for (int i = 0; i < 4; i++)
                RectFill(p, 18 + i * 5, 4.5f, 2.2f, 2.2f, new Color(Ivory.r, Ivory.g, Ivory.b, 0.55f));
            // Bottom hairline bracket with right corner diamond
            Line(p, new Vector2(14, r.height - 1.5f), new Vector2(rightLine, r.height - 1.5f), lineC, 1f);
            Line(p, new Vector2(rightLine, r.height - 14), new Vector2(rightLine, r.height - 1.5f), lineC, 1f);
            Diamond(p, new Vector2(r.width - 5.5f, r.height - 9), 3.4f, Ivory, false, 1f);
        }
    }
}
