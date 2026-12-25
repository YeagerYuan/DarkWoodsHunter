using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class Hunter
    {
        const string StudioScenePath = "Assets/DarkWoods/Game/Scenes/零号摄影棚.unity";
        internal bool InStudio => arena && arena.gameObject.scene.path == StudioScenePath;

        // The studio also supports empty-magazine and tactical reload previews in builds.
        // In the editor the existing debug toggle can still switch to finite reserves.
        internal bool UnlimitedReserve
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (dev && dev.Ammo) return true;
#endif
                return InStudio || (pack!=null && pack.Count(Item.无限弹药装置)>0);
            }
        }
    }

    public partial class HunterHUD
    {
        VisualElement studioHud, studioTools, fullSettings;
        Label studioReadout;
        bool studioGuide;

        void SetupStudioHUD()
        {
            Show(battle, false);
            tab = 1;
            root.styleSheets.Add(Resources.Load<StyleSheet>("DarkWoodsUI/Studio"));
            fullSettings = settings.Q(className: "tuning-dialog");
            settings.Q<Label>(className: "dialog-title").text = "零号摄影棚";
            settings.Q<Label>(className: "muted").text = "U  取景与动画　　C  切换视角　　H  准星与弹量";
            studioTools = new VisualElement { name = "studio-tools" };
            settings.Add(studioTools);

            // Keep the framing tools, backpack and tuning UI on their own layers.
            studioHud = new VisualElement { name = "studio-hud", pickingMode = PickingMode.Ignore };
            studioHud.AddToClassList("stretch");
            Show(studioHud, false);
            root.Add(studioHud);
            studioHud.generateVisualContent += ctx =>
            {
                var center = studioHud.contentRect.center;
                Polygon(ctx.painter2D, center, 2.3f, 16, new Color(0, 0, 0, .56f), 1, true);
                Polygon(ctx.painter2D, center, 1.45f, 16, Color.white, 1, true);
            };

            studioReadout = new Label { name = "studio-readout", pickingMode = PickingMode.Ignore };
            studioHud.Add(studioReadout);
        }

        // Keep the original sandbox controls available, but outside the preview area.
        void OpenStudioTools()
        {
            settings.AddToClassList("studio-open");
            Show(fullSettings, false);
            Show(studioTools, true);
            studioTools.Clear();
            var heading = new VisualElement();
            heading.AddToClassList("studio-heading");
            heading.Add(new Label("零号摄影棚"));
            heading.Add(new Button(() => { h.tuning = false; h.Lock(true); }) { text = "收起   I" });
            studioTools.Add(heading);
            var rifle = new Button(() => { h.SelectStudioRifle(); OpenStudioTools(); })
                { name = "studio-kv2", text = "KV2（蓝）　·　06 双臂" };
            rifle.EnableInClassList("current", h.HasKV2 && h.slot == 1);
            studioTools.Add(rifle);
            var gait = new Button(() => { h.StudioUpright = !h.StudioUpright; OpenStudioTools(); })
            {
                name = "studio-gait",
                text = h.StudioUpright ? "切换步态　 抱枪移动  /  竖枪疾跑" : "切换步态　 持枪移动  /  抱枪疾跑"
            };
            gait.SetEnabled(h.HasKV2 && !h.ThirdPersonPreview);
            studioTools.Add(gait);
            studioTools.Add(new Label("WASD 移动　左 Shift 疾跑　空格跳跃\n左 Ctrl 蹲下　疾跑中按下滑铲\n左键开火　右键举盾　R 换弹　Q 同色切枪")
                { name = "studio-help" });
            studioTools.Add(new VisualElement { name = "studio-rule" });
            AddWeaponChoices(0, Item.红枪, Item.壹之反转, Item.沙漠之蝎红);
            AddWeaponChoices(1, Item.蓝枪, Item.零之顺转, Item.沙漠之蝎蓝);
            var blade = new Button(() => { h.Select(2); OpenStudioTools(); }) { text = "3　 " + Item.刀.Label() };
            blade.SetEnabled(h.EquippedKind(2) != null);
            blade.EnableInClassList("current", h.slot == 2);
            studioTools.Add(blade);
            studioTools.Add(new VisualElement { name = "studio-rule" });
            var edit = new Button(h.OpenFraming) { text = h.slot == 2 ? "U　手模与刀具动画" : "U　手模与枪械取景" };
            edit.SetEnabled(h.CanOpenFraming);
            if (!h.CanOpenFraming)
                edit.text = h.ThirdPersonPreview ? "取景需切回第一人称" : $"装备{Item.红枪.Label()}或{Item.刀.Label()}取景";
            studioTools.Add(edit);
            studioTools.Add(new Button(() => { h.SetThirdPersonPreview(!h.ThirdPersonPreview); OpenStudioTools(); })
                { text = h.ThirdPersonPreview ? "C　切回第一人称" : "C　预览第三人称" });
            studioTools.Add(new Button(() => { studioGuide = !studioGuide; OpenStudioTools(); })
                { text = studioGuide ? "H　隐藏准星与动作数据" : "H　显示准星与动作数据" });
            var advanced = new Button(() =>
            {
                settings.RemoveFromClassList("studio-open");
                Show(studioTools, false);
                Show(fullSettings, true);
                BuildOptions();
            }) { text = "完整设置与选关", name = "studio-advanced" };
            studioTools.Add(advanced);
            DisableFocus(studioTools);
        }

        void AddWeaponChoices(int slot, Item pistol, Item orb, Item smg)
        {
            var row = new VisualElement();
            row.AddToClassList("studio-row");
            var current = h.EquippedKind(slot);
            var select = new Button(() => { h.Select(slot); OpenStudioTools(); })
                { text = (slot + 1) + "　 " + (h.IsCarbine(slot) ? RifleName(slot) : current?.Label() ?? "空槽") };
            select.EnableInClassList("current", h.slot == slot);
            row.Add(select);
            var cycle = new Button(() =>
            {
                if (current == Item.蓝色步枪) h.CycleStudioSidearm();
                else h.SetSlotWeapon(slot, current == pistol ? smg : current == smg ? orb : pistol);
                h.Select(slot);
                OpenStudioTools();
            }) { text = "换枪" };
            cycle.AddToClassList("cycle");
            row.Add(cycle);
            row.SetEnabled(current.HasValue);
            studioTools.Add(row);
        }

        static string RifleName(int slot) => slot == 0 ? "KV2（红）" : "KV2（蓝）";

        void UpdateStudioHUD(bool visible)
        {
            bool available = visible && !h.Frozen && !h.wheel;
            if (available && Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
                studioGuide = !studioGuide;
            Show(studioHud, available && studioGuide);
            if (!available || !studioGuide || Time.unscaledTime < nextReadout) return;
            nextReadout = Time.unscaledTime + .05f;
            string text = h.HasKV2 ? RifleName(h.slot) : h.WeaponName;
            if (h.Armed && h.slot < 2)
                text += "　 " + (h.ReloadFraction >= 0 ? "换弹中" : h.AmmoReadout);
            var v = h.LocalMoveVelocity;
            float horizontal = Mathf.Sqrt(v.x * v.x + v.z * v.z);
            if (h.StudioAction.Length != 0) text += "　 " + h.StudioAction;
            text += $"　 {horizontal:0.0} m/s　 体力 {h.stamina:0}/{h.balance.体力上限:0}";
            if (studioReadout.text != text) studioReadout.text = text;
        }
    }
}
