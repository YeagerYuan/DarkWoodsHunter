using UnityEngine;
using UnityEngine.UIElements;

namespace DarkWoods
{
    internal sealed class DamageBar
    {
        float lastHit = float.NegativeInfinity;
        float previous;
        public bool Visible => Time.time - lastHit < 5f;
        public float Trail(float fraction) => Mathf.Lerp(previous, fraction, Mathf.Clamp01((Time.time - lastHit - .22f) / .45f));
        public void Hit(float fraction)
        {
            previous = Mathf.Max(fraction, Trail(fraction));
            lastHit = Time.time;
        }
    }

    public partial class HunterHUD
    {
        VisualElement lootTag;
        Label useKey, lootCaption;
        bool greenPrompt;

        static void Frame(VisualElement e, Color line, float radius)
        {
            var s = e.style;
            s.borderTopWidth = s.borderBottomWidth = s.borderRightWidth = s.borderLeftWidth = 1;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = line;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = radius;
        }

        // Endflower Obsidian + Bone-Ivory World Interaction Tag
        void InteractionTag(Vector3 anchor, string action, string binding, bool token = false)
        {
            if (lootTag == null)
            {
                lootTag = new VisualElement { pickingMode = PickingMode.Ignore };
                var style = lootTag.style;
                style.position = Position.Absolute;
                style.flexDirection = FlexDirection.Row;
                style.backgroundColor = new Color(0.09f, 0.09f, 0.082f, 0.92f);
                style.alignItems = Align.Center;
                style.height = 34;
                style.paddingLeft = 5; style.paddingRight = 13;
                Frame(lootTag, new Color(0.937f, 0.922f, 0.875f, 0.58f), 0);
                useKey = new Label { pickingMode = PickingMode.Ignore };
                useKey.style.backgroundColor = EndflowerUI.Ivory;
                useKey.style.color = EndflowerUI.Ink;
                useKey.style.unityTextAlign = TextAnchor.MiddleCenter;
                useKey.style.unityFontStyleAndWeight = FontStyle.Bold;
                useKey.style.minWidth = 24; useKey.style.height = 24;
                useKey.style.fontSize = 13;
                Frame(useKey, EndflowerUI.Ivory, 0);
                lootCaption = new Label { pickingMode = PickingMode.Ignore };
                lootCaption.style.color = EndflowerUI.Ivory;
                lootCaption.style.marginLeft = 10;
                lootCaption.style.fontSize = 13.5f;
                lootTag.Add(useKey); lootTag.Add(lootCaption);
                battle.Insert(0, lootTag);
            }
            if (greenPrompt != token)
            {
                greenPrompt = token;
                Color tint = token ? new Color(.38f, 1f, .73f) : EndflowerUI.Ivory;
                useKey.style.backgroundColor = lootCaption.style.color = tint;
                Frame(useKey, tint, 0);
                Frame(lootTag, token ? tint : new Color(.937f, .922f, .875f, .58f), 0);
            }
            var v = h.eye.WorldToViewportPoint(anchor);
            bool visible = v.z > 0 && v.x >= 0 && v.x <= 1 && v.y >= 0 && v.y <= 1 && !string.IsNullOrEmpty(action);
            Show(lootTag, visible);
            if (!visible) return;
            useKey.text = binding;
            lootCaption.text = action;
            var size = battle.contentRect.size;
            float width = float.IsNaN(lootTag.layout.width) ? 180 : lootTag.layout.width;
            lootTag.style.left = Mathf.Clamp(v.x * size.x + 25, 0, Mathf.Max(0, size.x - width - 8));
            lootTag.style.top = Mathf.Clamp((1 - v.y) * size.y - 45, 0, Mathf.Max(0, size.y - 40));
        }

        // Endflower Crisp Obsidian-Bordered Bone-Ivory Enemy Health Bar + Muted Crimson Delayed Trail
        void HealthBar(int index, Vector3 view, Vector2 size, float health, DamageBar damage)
        {
            if (index == enemies.Count)
            {
                var rootBar = new VisualElement { pickingMode = PickingMode.Ignore };
                rootBar.style.position = Position.Absolute;
                rootBar.style.width = 86; rootBar.style.height = 6;
                rootBar.style.backgroundColor = new Color(0.09f, 0.09f, 0.08f, 0.88f);
                Frame(rootBar, new Color(0.05f, 0.05f, 0.045f, 0.96f), 0);
                foreach (var tint in new[] { EndflowerUI.DamageTrail, EndflowerUI.Ivory })
                {
                    var fill = new VisualElement { pickingMode = PickingMode.Ignore };
                    fill.style.position = Position.Absolute;
                    fill.style.height = Length.Percent(100);
                    fill.style.backgroundColor = tint;
                    rootBar.Add(fill);
                }
                battle.Insert(0, rootBar);
                enemies.Add(rootBar);
            }
            var bar = enemies[index];
            Show(bar, true);
            bar.style.left = view.x * size.x - 43;
            bar.style.top = (1 - view.y) * size.y - 14;
            bar[0].style.width = Length.Percent(100 * Mathf.Clamp01(damage.Trail(health)));
            bar[1].style.width = Length.Percent(100 * Mathf.Clamp01(health));
        }
    }
}
