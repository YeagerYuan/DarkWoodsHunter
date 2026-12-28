using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class Hunter
    {
        internal StudioRange rangePreview;
        const string StudioScenePath = "Assets/DarkWoods/Game/Scenes/零号摄影棚.unity";
        internal bool InStudio => arena && arena.gameObject.scene.path == StudioScenePath;

        // The studio also supports empty-magazine and tactical reload previews in builds.
        // In the editor the existing debug toggle can still switch to finite reserves.
        internal bool UnlimitedReserve
        {
            get
            {
                if (dev && InStudio) return dev.Ammo;
                if (dev && dev.Ammo) return true;
                return InStudio || (pack!=null && pack.Count(Item.无限弹药装置)>0);
            }
        }
    }

    public partial class HunterHUD
    {
        VisualElement studioHud, studioTools, fullSettings;
        Label studioReadout;
        bool studioGuide, lensVisible, showReticle;

        void SetupStudioHUD()
        {
            Show(battle, false);
            tab = 1;
            root.styleSheets.Add(Resources.Load<StyleSheet>("DarkWoodsUI/Studio"));
            fullSettings = settings.Q(className: "tuning-dialog");
            settings.Q<Label>(className: "dialog-title").text = "零号摄影棚";
            settings.Q<Label>(className: "muted").text = "U  取景与动画　　C  切换视角　　H  动作与命中";
            studioTools = new VisualElement { name = "studio-tools" };
            settings.Add(studioTools);

            // Keep the framing tools, backpack and tuning UI on their own layers.
            studioHud = new VisualElement { name = "studio-hud", pickingMode = PickingMode.Ignore };
            studioHud.AddToClassList("stretch");
            Show(studioHud, false);
            root.Add(studioHud);
            studioHud.generateVisualContent += ctx =>
            {
                if (!showReticle) return;
                var center = studioHud.contentRect.center;
                PaintRange(ctx.painter2D, center);
                if (lensVisible) return;
                PaintStudioDot(ctx.painter2D, center);
            };

            studioReadout = new Label { name = "studio-readout", pickingMode = PickingMode.Ignore };
            studioHud.Add(studioReadout);
            rangePrompt = new Label { name = "range-prompt", pickingMode = PickingMode.Ignore };
            studioHud.Add(rangePrompt);
            rangeNumbers = new RangeNumber[StudioRange.PostCount];
            for (int i = 0; i < rangeNumbers.Length; ++i)
            {
                rangeNumbers[i] = new RangeNumber();
                studioHud.Add(rangeNumbers[i]);
            }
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
            heading.Add(new Button(() => { h.tuning = false; h.Lock(true); }) { text = DebugPlay.Enabled ? "收起   I" : "收起   Esc" });
            studioTools.Add(heading);
            AddStudioGuns(0, Item.红色步枪, Item.红枪, Item.红狙);
            AddStudioGuns(1, Item.蓝色步枪, Item.蓝枪, Item.蓝狙);
            RangeControls();
            bool knife = h.slot == 2;
            if (knife)
            {
                string hint = h.ThirdPersonPreview ? "C 切回第一人称测试持刀动作" : "06 双臂　独立武器相机 55°";
                studioTools.Add(new Label(hint) { name = "studio-optics" });
            }
            else if (h.HasStudioSniper)
            {
                string hint = h.ThirdPersonPreview ? "C 切回第一人称测试 4× 目镜" : "射后自动落镜拉栓　按住右键回镜";
                studioTools.Add(new Label(hint) { name = "studio-optics" });
            }
            else
            {
                string carry = h.HasStudioPistol ? "横枪" : "抱枪";
                var gaits = new VisualElement { name = "studio-gaits" };
                gaits.AddToClassList("studio-row");
                gaits.Add(new Button(() => { h.StudioCarryOnMove = !h.StudioCarryOnMove; OpenStudioTools(); })
                {
                    name = "studio-move",
                    text = h.StudioCarryOnMove ? $"移动　{carry}" : "移动　持枪慢走",
                    tooltip = "切换 WASD 移动动作，移速不变"
                });
                gaits.Add(new Button(() => { h.StudioUpright = !h.StudioUpright; OpenStudioTools(); })
                {
                    name = "studio-gait",
                    text = h.StudioUpright ? "疾跑　竖枪" : $"疾跑　{carry}",
                    tooltip = "切换左 Shift 疾跑动作，移速不变"
                });
                gaits.SetEnabled(h.HasStudioWeapon && !h.ThirdPersonPreview);
                studioTools.Add(gaits);
            }
            string right = h.StudioSniper != null ? "按住右键开镜" : h.IsMarksman(h.slot) ? "右键切倍率" : "右键举盾";
            string controls = knife ? "左键挥刀　1 切红枪　2 切蓝枪" : $"左键开火　{right}　R 换弹　Q 同色切枪";
            studioTools.Add(new Label($"WASD 移动　左 Shift 疾跑　空格跳跃\n左 Ctrl 蹲下　疾跑中按下滑铲\n{controls}")
                { name = "studio-help" });
            studioTools.Add(new VisualElement { name = "studio-rule" });
            AddWeaponChoices(0, Item.红枪, Item.壹之反转, Item.沙漠之蝎红);
            AddWeaponChoices(1, Item.蓝枪, Item.零之顺转, Item.沙漠之蝎蓝);
            var blade = new Button(() => { h.Select(2); OpenStudioTools(); }) { name = "studio-knife", text = "3　 " + Item.刀.Label() };
            blade.SetEnabled(h.EquippedKind(2) != null);
            blade.EnableInClassList("current", knife);
            studioTools.Add(blade);
            studioTools.Add(new VisualElement { name = "studio-rule" });
            if (knife)
            {
                var preview = new Button(h.OpenFraming)
                {
                    name = "studio-knife-preview",
                    text = (DebugPlay.Enabled ? "U　" : "") + "持刀动画测试"
                };
                preview.SetEnabled(h.CanOpenFraming);
                studioTools.Add(preview);
            }
            else if (h.CanOpenFraming)
            {
                studioTools.Add(new Button(h.OpenFraming) { text = "U　手模与枪械取景" });
            }
            else
            {
                var tools = new VisualElement { name = "studio-model-tools" };
                tools.AddToClassList("studio-row");
                tools.Add(new Button(() => { h.SelectStudioWeapon(Item.红枪, true); OpenStudioTools(); })
                {
                    name = "studio-orchid",
                    text = h.ThirdPersonPreview ? "取景需切回第一人称" : "原手枪　U 取景",
                    tooltip = "切到原版手枪，按 U 调整手模和取景"
                });
                if (h.HasStudioPistol && !h.ThirdPersonPreview && Studio.KV5Gait.Installed)
                    tools.Add(new Button(Studio.KV5Gait.Launch) { text = "KV5 步态调节器", name = "studio-kv5-gait" });
                tools.SetEnabled(!h.ThirdPersonPreview && !h.Healing);
                studioTools.Add(tools);
            }
            studioTools.Add(new Button(() => { h.SetThirdPersonPreview(!h.ThirdPersonPreview); OpenStudioTools(); })
                { text = h.ThirdPersonPreview ? "C　切回第一人称" : "C　预览第三人称" });
            studioTools.Add(new Button(() => { studioGuide = !studioGuide; OpenStudioTools(); })
                { text = studioGuide ? "H　隐藏动作与命中数据" : "H　显示动作与命中数据" });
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

        void AddStudioGuns(int channel, Item rifle, Item pistol, Item sniper)
        {
            bool red = channel == 0;
            var row = new VisualElement { name = red ? "studio-red-arms" : "studio-arms" };
            row.AddToClassList("studio-row");
            row.AddToClassList("studio-guns");
            row.Add(new Label(red ? "1 红" : "2 蓝"));
            var equipped = h.EquippedKind(channel);
            void Gun(Item kind, string id, string title)
            {
                var button = new Button(() => { h.SelectStudioWeapon(kind); OpenStudioTools(); })
                {
                    name = (red ? "studio-red-" : "studio-") + id,
                    text = title
                };
                button.EnableInClassList("current", h.HasStudioWeapon && h.slot == channel && equipped == kind);
                row.Add(button);
            }
            Gun(rifle, "kv2", "KV2 步枪");
            Gun(pistol, "kv5", "KV5 手枪");
            Gun(sniper, "kv5r", "KV5R 狙击");
            row.SetEnabled(!h.Healing);
            studioTools.Add(row);
        }

        string StudioName(Item? kind)
        {
            string model = kind switch
            {
                Item.红色步枪 or Item.蓝色步枪 => "KV2",
                Item.红狙 or Item.蓝狙 => "KV5R",
                Item.红枪 when h.HasOrchidView => null,
                Item.红枪 or Item.蓝枪 => "KV5",
                _ => null
            };
            if (model == null) return kind?.Label() ?? "空槽";
            return model + (kind.Value.Slot() == 0 ? "（红）" : "（蓝）");
        }

        void AddWeaponChoices(int slot, Item pistol, Item orb, Item smg)
        {
            var row = new VisualElement();
            row.AddToClassList("studio-row");
            var current = h.EquippedKind(slot);
            var select = new Button(() => { h.Select(slot); OpenStudioTools(); })
                { text = (slot + 1) + "　 " + StudioName(current) };
            select.EnableInClassList("current", h.slot == slot);
            row.Add(select);
            var cycle = new Button(() =>
            {
                if (current is Item.红色步枪 or Item.蓝色步枪 or Item.红狙 or Item.蓝狙) h.CycleStudioSidearm(slot);
                else h.SetSlotWeapon(slot, current == pistol ? smg : current == smg ? orb : pistol);
                h.Select(slot);
                OpenStudioTools();
            }) { text = "换枪" };
            cycle.AddToClassList("cycle");
            row.Add(cycle);
            row.SetEnabled(current.HasValue);
            studioTools.Add(row);
        }

        void UpdateStudioHUD(bool visible)
        {
            bool available = visible && !h.Frozen && !h.wheel;
            if (available && Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
                studioGuide = !studioGuide;
            bool aiming = UpdateRange(available);
            bool throughGlass = h.StudioSniper?.Optic.Visible == true;
            bool reticle = studioGuide || aiming;
            if (throughGlass != lensVisible || reticle != showReticle)
            {
                lensVisible = throughGlass;
                showReticle = reticle;
                studioHud.MarkDirtyRepaint();
            }
            bool damage = available && DrawRangeNumbers();
            Show(studioHud, available && (showReticle || damage));
            Show(studioReadout, studioGuide);
            if (!available || !studioGuide) return;
            if (Time.unscaledTime < nextReadout && (!aiming || h.rangePreview.HitTime != Time.time)) return;
            nextReadout = Time.unscaledTime + .05f;
            string text = h.HasStudioWeapon ? StudioName(h.EquippedKind(h.slot)) : h.WeaponName;
            if (h.Armed && h.slot < 2)
                text += "　 " + (h.ReloadFraction >= 0 ? "换弹中" : h.AmmoReadout);
            var v = h.LocalMoveVelocity;
            float horizontal = Mathf.Sqrt(v.x * v.x + v.z * v.z);
            if (h.StudioAction.Length != 0) text += "　 " + h.StudioAction;
            text += $"　 {horizontal:0.0} m/s　 体力 {h.stamina:0}/{h.balance.体力上限:0}";
            text += RangeSummary();
            if (studioReadout.text != text) studioReadout.text = text;
        }
    }
}
