using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class HunterHUD
    {
        internal VisualElement FramingRoot => root;
    }

    public partial class Hunter
    {
        OrchidFramingPanel framingPanel;
        int framingClosedFrame = -2;
        bool waitForRelease;
        internal bool SupportsOrchidFraming => InHarbour || InStudio;
        internal bool HasOrchidView => orchid && orchid.isActiveAndEnabled && orchid.CanFrame && !ThirdPersonPreview && !Driving;
        bool CanPreviewKnife => slot == 2 && !ThirdPersonPreview && !Driving;
        Studio.StudioKnifeMotion PreviewStudioKnife => CanPreviewKnife && InStudio ? StudioKnife : null;
        HarbourKnifeHands KnifeHands => CanPreviewKnife && InHarbour && held &&
            held.TryGetComponent<HarbourKnifeHands>(out var knife) && knife.isActiveAndEnabled ? knife : null;
        internal bool CanOpenFraming => HasOrchidView || PreviewStudioKnife != null || KnifeHands;

        // Runs before vehicle, debug and player actions. UI event propagation alone cannot
        // suppress bindings that poll the Input System directly.
        bool FramingInput()
        {
            var keys = Keyboard.current;
            bool toggle = keys != null && keys.uKey.wasPressedThisFrame &&
                (DebugPlay.Enabled || (framingPanel != null && PreviewStudioKnife != null));
            if (framingPanel != null)
            {
                if (health <= 0 || !CanOpenFraming || toggle || (keys != null && keys.escapeKey.wasPressedThisFrame))
                    CancelFraming();
                return true;
            }
            if (waitForRelease)
            {
                var mouse = Mouse.current;
                if (Time.frameCount <= framingClosedFrame || (mouse != null &&
                    (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed)))
                    return true;
                waitForRelease = false;
                return true;
            }
            if (!toggle || !CanOpenFraming || bag || wheel || map || cinematic || HarbourWorld.Loading) return false;
            OpenFraming();
            return framingPanel != null;
        }

        internal void OpenFraming()
        {
            if (framingPanel != null || !CanOpenFraming || health <= 0 || bag || wheel || map || cinematic || HarbourWorld.Loading) return;
            if (TrafficNexus.Instance && TrafficNexus.Instance.Active) { Notice("首领战中无法打开取景面板"); return; }
            if (dev && dev.Popup) return;
            if (dev && dev.Flying) { Notice(DebugPlay.Enabled ? "请先按 V 退出自由飞行" : "请先在调试面板关闭穿墙飞行"); return; }
            if (PreviewStudioKnife != null)
            {
                inspecting = 0;
                knifeContactAt = -1f;
            }
            tuning = guard = false;
            reloadEnd = 0;
            healStart = -100;
            selectedKit = null;
            Scope = 0;
            Lock(false);
            framingPanel = new OrchidFramingPanel(GetComponent<HunterHUD>().FramingRoot, orchid, KnifeHands,
                PreviewStudioKnife, CloseFraming);
        }

        internal void CancelFraming() => CloseFraming(false);

        void CloseFraming(bool saved)
        {
            if (framingPanel == null) return;
            framingPanel.Dispose(saved);
            framingPanel = null;
            framingClosedFrame = Time.frameCount;
            waitForRelease = true;
            if (health > 0 && !bag && !tuning && !wheel && !map) Lock(true);
            if (saved) Notice(slot == 2 ? "已保存归零之刃手模和动画方案" : "已保存第一人称取景");
        }

#if UNITY_EDITOR
        static void EditOrchidView()
        {
            if (UnityEditor.EditorApplication.isPlaying && Current && Current.CanOpenFraming)
                Current.OpenFraming();
            else
                UnityEditor.EditorUtility.DisplayDialog("第一人称取景",
                    "请在灰潮港或零号摄影棚中切到第一人称，装备置壹算子或归零之刃后按 U。", "知道了");
        }
#endif
    }

    internal sealed class OrchidFramingPanel
    {
        readonly OrchidView view;
        readonly OrchidViews original;
        readonly HarbourKnifeHands knife;
        readonly Studio.StudioKnifeMotion studioKnife;
        readonly bool originalSleeves, originalFpp;
        readonly Button align;
        readonly VisualElement layer, canvas;
        readonly Slider[] sliders = new Slider[6];
        readonly FloatField[] fields = new FloatField[6];
        readonly Label status;
        readonly Button[] modes = new Button[3], previews = new Button[5];
        int mode, dragMode, pointer = -1;
        Vector2 last;

        public OrchidFramingPanel(VisualElement root, OrchidView view, HarbourKnifeHands knife,
            Studio.StudioKnifeMotion studioKnife, System.Action<bool> close)
        {
            this.view = view;
            this.knife = knife;
            this.studioKnife = studioKnife;
            layer = new VisualElement { name = "orchid-framing" };
            layer.AddToClassList("stretch");
            layer.styleSheets.Add(Resources.Load<StyleSheet>("DarkWoodsUI/OrchidFraming"));
            var panel = new VisualElement { name = "orchid-panel" };
            if (knife || studioKnife != null)
            {
                originalSleeves = knife && knife.Sleeves;
                originalFpp = knife && knife.UseFpp;
                layer.Add(panel);
                BuildKnifePanel(panel, close);
                root.Add(layer);
                return;
            }
            original = view.Views;
            canvas = new VisualElement { name = "orchid-canvas", focusable = true };
            canvas.AddToClassList("stretch");
            layer.Add(canvas);
            canvas.RegisterCallback<PointerDownEvent>(Begin);
            canvas.RegisterCallback<PointerMoveEvent>(Drag);
            canvas.RegisterCallback<PointerUpEvent>(End);
            canvas.RegisterCallback<PointerCaptureOutEvent>(_ => pointer = -1);
            canvas.RegisterCallback<WheelEvent>(Zoom);

            layer.Add(panel);
            var top = Row(panel, "of-top");
            Text(top, "第一人称取景", "of-title");
            Text(top, view.gameObject.scene.name + "   /   01", "of-id");
            AddCollapse(panel, top, "展开取景（U / Esc 退出）");
            Text(panel, "在画面上拖动  ·  右键旋转  ·  滚轮调远近", "of-secondary");
            Text(panel, "按住 Shift 精调，单键触控板可切换下方模式", "of-secondary");

            var modeRow = Row(panel, "of-modes");
            string[] names = { "移动", "旋转", "侧倾" };
            for (int i = 0; i < modes.Length; i++)
            {
                int id = i;
                modes[i] = AddButton(modeRow, names[i], () => SetMode(id));
            }
            SetMode(0);

            string[] labels = { "左右  %", "上下  %", "推近  mm", "仰角  °", "偏航  °", "侧倾  °" };
            for (int i = 0; i < labels.Length; i++)
            {
                int id = i;
                var row = Row(panel, "of-axis");
                if (i == 3) row.AddToClassList("of-gap");
                Text(row, labels[i], "of-axis-name");
                var slider = new Slider(OrchidPose.Min[i], OrchidPose.Max[i]) { name = "slider-" + id };
                var field = new FloatField { name = "value-" + id, isDelayed = true, formatString = "0.00" };
                slider.RegisterValueChangedCallback(e => Set(id, e.newValue));
                field.RegisterValueChangedCallback(e => Set(id, e.newValue));
                sliders[i] = slider;
                fields[i] = field;
                row.Add(slider);
                row.Add(field);
            }

            var alignment = Row(panel, "of-align");
            status = Text(alignment, "", "of-status");
            align = AddButton(alignment, "对齐准星", () => {
                Set(3, 0); Set(4, 0);
                if (view.Views.previewRifle) Set(5, 0);
            });
            var templates = Row(panel, "of-choice");

            var materials = Row(panel, "of-choice");
            var showFinish = Choice(materials, "材质", "精修", "原版", useOriginal =>
            {
                var pose = view.Pose;
                pose.originalMaterials = useOriginal;
                view.Pose = pose;
            });
            var showHands = HandChoices(Row(panel, "of-choice"));
            void SelectTemplate(bool rifle)
            {
                var views = view.Views;
                views.previewRifle = rifle;
                view.Views = views;
                materials.style.display = rifle ? DisplayStyle.None : DisplayStyle.Flex;
                showFinish(view.Pose.originalMaterials);
                showHands();
                align.text = rifle ? "重置角度" : "对齐准星";
                SetOffsets(view.Pose);
            }
            var showTemplate = Choice(templates, "模板", "手枪", "步枪", SelectTemplate, view.HasRifle);
            showTemplate(original.previewRifle);
            SelectTemplate(original.previewRifle);

            Text(panel, "动作预览", "of-section");
            var previewRow = Row(panel, "of-preview");
            string[] animations = { "定格", "待机", "走路", "奔跑", "开火" };
            for (int i = 0; i < previews.Length; i++)
            {
                int id = i;
                previews[i] = AddButton(previewRow, animations[i], () => SetMotion(id));
            }
            SetMotion(0);
            var actions = Row(panel, "of-actions");
            AddButton(actions, "重置取景", () => SetOffsets(default));
            AddButton(actions, "取消", () => close(false));
            AddButton(actions, "保存并退出", () => {
                if (view.SavePose()) close(true);
                else status.text = "保存失败，请检查资源权限";
            }).AddToClassList("of-save");
#if UNITY_EDITOR
            Text(panel, "保存到工程   /   U 或 Esc 取消本次修改", "of-footer");
#else
            Text(panel, "保存到本机   /   U 或 Esc 取消本次修改", "of-footer");
#endif
            root.Add(layer);
        }

        void AddCollapse(VisualElement panel, VisualElement header, string label)
        {
            var expand = AddButton(layer, label, () => panel.style.display = DisplayStyle.Flex);
            expand.name = "orchid-expand";
            expand.style.display = DisplayStyle.None;
            expand.clicked += () => expand.style.display = DisplayStyle.None;
            AddButton(header, "收起", () => {
                panel.style.display = DisplayStyle.None;
                expand.style.display = DisplayStyle.Flex;
            });
        }

        void BuildKnifePanel(VisualElement panel, System.Action<bool> close)
        {
            bool studio = studioKnife != null;
            string ClipLabel(int id) => studio ? studioKnife.ClipLabel(id) : knife.ClipLabel(id);
            float ClipLength(int id) => studio ? studioKnife.ClipLength(id) : knife.ClipLength(id);

            panel.AddToClassList("of-knife");
            var header = Row(panel, "of-top");
            Text(header, "归零之刃", "of-title");
            Text(header, (studio ? "零号摄影棚" : knife.gameObject.scene.name) + "   /   03", "of-id");
            AddCollapse(panel, header, "展开面板（U / Esc 退出）");
            VisualElement schemes = null;
            if (studio)
                Text(panel, "06 双臂　·　独立武器相机 55°", "of-secondary");
            else
            {
                var selectHands = Choice(Row(panel, "of-choice"), "手模", "紫袖手", "04 双臂",
                    use04 => knife.Preview(!use04));
                selectHands(!originalSleeves);
                schemes = Row(panel, "of-choice");
            }

            var heading = Row(panel, "of-clip-heading");
            Text(heading, studio ? "动画测试" : "动作预览", "of-section");
            var title = Text(heading, "", "of-clip-title");
            var count = Text(heading, "", "of-clip-count");
            var track = new VisualElement { name = "knife-track" };
            var progress = new VisualElement { name = "knife-progress" };
            track.Add(progress);
            panel.Add(track);
            var list = new ScrollView(ScrollViewMode.Vertical) {
                name = "knife-clips", horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Auto
            };
            if (studio) list.AddToClassList("of-studio-clips");
            panel.Add(list);
            var controls = Row(panel, "of-clip-controls");
            var auto = new Button { text = "连播" };
            Button[] clips = System.Array.Empty<Button>();
            int selected = 0;
            float started = 0, duration = 0;
            bool playing = false, continuous = false;

            void SetContinuous(bool on)
            {
                continuous = on;
                auto.text = on ? "停止连播" : "连播";
                auto.EnableInClassList("of-active", on);
            }

            void Select(int index, bool play)
            {
                clips[selected].RemoveFromClassList("of-active");
                selected = (index + clips.Length) % clips.Length;
                clips[selected].AddToClassList("of-active");
                title.text = studio ? $"{studioKnife.ClipNumber(selected):00}  {ClipLabel(selected)}" : ClipLabel(selected);
                count.text = $"{selected + 1:00} / {clips.Length:00}";
                progress.style.width = Length.Percent(0);
                playing = play;
                if (!play) return;
                list.ScrollTo(clips[selected]);
                duration = Mathf.Max(.01f, ClipLength(selected));
                started = Time.unscaledTime;
                if (studio) studioKnife.PlayPreview(selected);
                else knife.PlayPreview(selected);
            }

            void Reload()
            {
                SetContinuous(false);
                playing = false;
                list.contentContainer.Clear();
                list.scrollOffset = Vector2.zero;
                clips = new Button[studio ? studioKnife.ClipCount : knife.ClipCount];
                controls.SetEnabled(clips.Length > 0);
                for (int i = 0; i < clips.Length; i++)
                {
                    int id = i;
                    int number = studio ? studioKnife.ClipNumber(id) : id + 1;
                    var clip = AddButton(list, string.Empty, () => Select(id, true));
                    clip.name = $"knife-clip-{number:00}";
                    clip.AddToClassList("of-clip");
                    Text(clip, $"{number:00}", "of-clip-number").pickingMode = PickingMode.Ignore;
                    Text(clip, ClipLabel(id), "of-clip-name").pickingMode = PickingMode.Ignore;
                    Text(clip, $"{ClipLength(id):0.00} 秒", "of-clip-length").pickingMode = PickingMode.Ignore;
                    clips[id] = clip;
                }
                selected = 0;
                if (clips.Length > 0) Select(0, false);
                else title.text = "暂无可用动作";
            }

            AddButton(controls, "上一段", () => Select(selected - 1, true));
            AddButton(controls, "重播", () => Select(selected, true));
            AddButton(controls, "下一段", () => Select(selected + 1, true));
            controls.Add(auto);
            auto.clicked += () => {
                SetContinuous(!continuous);
                if (continuous && !playing) Select(selected, true);
            };
            if (studio) studioKnife.StopPreview();
            else
            {
                var selectScheme = Choice(schemes, "动画方案", "原版", "FPP 49", useFpp => {
                    knife.SetFpp(useFpp);
                    Reload();
                }, knife.HasFpp);
                selectScheme(originalFpp);
                knife.StopPreview();
            }
            Reload();

            // The scheduler follows the overlay so a collapsed panel can keep playing.
            layer.schedule.Execute(() => {
                if (!playing || (!studio && !knife)) return;
                float elapsed = Time.unscaledTime - started;
                progress.style.width = Length.Percent(100 * Mathf.Clamp01(elapsed / duration));
                if (elapsed < duration) return;
                if (continuous) Select(selected + 1, true);
                else playing = false;
            }).Every(30);

            if (studio)
            {
                var exit = Row(panel, "of-actions");
                Text(exit, "U 或 Esc 退出测试", "of-secondary");
                AddButton(exit, "退出测试", () => close(false)).name = "studio-knife-exit";
                return;
            }
            var message = Text(panel, "仅保存手模和动画方案，U 或 Esc 取消", "of-footer");
            var buttons = Row(panel, "of-actions");
            AddButton(buttons, "取消", () => close(false));
            AddButton(buttons, "保存并退出", () => {
                if (knife.Save()) close(true);
                else message.text = "保存失败，请检查资源权限";
            }).AddToClassList("of-save");
        }

        static VisualElement Row(VisualElement parent, string css)
        {
            var row = new VisualElement();
            row.AddToClassList("of-row");
            row.AddToClassList(css);
            parent.Add(row);
            return row;
        }

        static Label Text(VisualElement parent, string text, string css)
        {
            var label = new Label(text);
            label.AddToClassList(css);
            parent.Add(label);
            return label;
        }

        static Button AddButton(VisualElement row, string name, System.Action action)
        {
            var button = new Button(action) { text = name };
            row.Add(button);
            return button;
        }

        static System.Action<bool> Choice(VisualElement row, string label, string first, string second,
            System.Action<bool> change, bool secondAvailable = true)
        {
            Text(row, label, "of-section");
            var left = new Button { text = first };
            var right = new Button { text = second };
            row.Add(left);
            row.Add(right);
            right.SetEnabled(secondAvailable);
            void Highlight(bool useSecond)
            {
                left.EnableInClassList("of-active", !useSecond);
                right.EnableInClassList("of-active", useSecond);
            }
            left.clicked += () => { change(false); Highlight(false); };
            right.clicked += () => { change(true); Highlight(true); };
            return Highlight;
        }

        System.Action HandChoices(VisualElement row)
        {
            row.AddToClassList("of-hands");
            Text(row, "手模", "of-section");
            var mechanical = new Button { text = "机械手" };
            var sleeves = new Button { text = "紫袖手" };
            var arms04 = new Button { text = "04 双臂" };
            row.Add(mechanical);
            row.Add(sleeves);
            row.Add(arms04);
            mechanical.clicked += () => Choose(OrchidHandModel.Mechanical);
            sleeves.clicked += () => Choose(OrchidHandModel.Sleeves);
            arms04.clicked += () => Choose(OrchidHandModel.Arms04);
            void Choose(OrchidHandModel model)
            {
                var pose = view.Pose;
                if (view.InStudio) pose.studioHands = model;
                else pose.harbourHands = model;
                view.Pose = pose;
                Refresh();
            }
            void Refresh()
            {
                var active = view.ActiveHands;
                sleeves.SetEnabled(view.HasCharacterHands);
                arms04.SetEnabled(view.HasArms04);
                mechanical.EnableInClassList("of-active", active == OrchidHandModel.Mechanical);
                sleeves.EnableInClassList("of-active", active == OrchidHandModel.Sleeves);
                arms04.EnableInClassList("of-active", active == OrchidHandModel.Arms04);
            }
            return Refresh;
        }

        void SetMode(int id)
        {
            mode = id;
            for (int i = 0; i < modes.Length; i++) modes[i].EnableInClassList("of-active", id == i);
        }

        void SetMotion(int id)
        {
            view.ShowMotion((OrchidView.Preview)(id + 1));
            for (int i = 0; i < previews.Length; i++) previews[i].EnableInClassList("of-active", id == i);
        }

        void SetOffsets(OrchidPose pose)
        {
            for (int i = 0; i < 6; i++) Set(i, pose[i]);
        }

        void Set(int id, float value)
        {
            var pose = view.Pose;
            pose[id] = value;
            view.Pose = pose;
            sliders[id].SetValueWithoutNotify(pose[id]);
            fields[id].SetValueWithoutNotify(pose[id]);
            bool centre = pose.angles.x == 0 && pose.angles.y == 0;
            status.text = view.Views.previewRifle ? "步枪预览 · 仅改变外观" : centre ? "朝向已对齐准星" : "自由角度 · 仅改变外观";
            status.EnableInClassList("of-free", !centre && !view.Views.previewRifle);
        }

        void Begin(PointerDownEvent e)
        {
            if (pointer >= 0 || e.button < 0 || e.button > 2) return;
            canvas.Focus();
            pointer = e.pointerId;
            dragMode = e.button == 1 ? 1 : e.button == 2 ? 2 : mode;
            last = e.position;
            canvas.CapturePointer(pointer);
            e.StopPropagation();
        }

        void Drag(PointerMoveEvent e)
        {
            if (pointer != e.pointerId || !canvas.HasPointerCapture(pointer)) return;
            Vector2 current = e.position;
            Vector2 delta = current - last;
            last = current;
            Vector2 size = canvas.contentRect.size;
            if (size.x <= 0 || size.y <= 0) return;
            if (e.shiftKey) delta *= .15f;
            var pose = view.Pose;
            if (dragMode == 0)
            {
                Set(0, pose[0] + 100 * delta.x / size.x);
                Set(1, pose[1] - 100 * delta.y / size.y);
            }
            else if (dragMode == 1)
            {
                Set(4, pose[4] + 100 * delta.x / size.y);
                Set(3, pose[3] - 100 * delta.y / size.y);
            }
            else Set(5, pose[5] + 180 * delta.x / size.y);
            e.StopPropagation();
        }

        void End(PointerUpEvent e)
        {
            if (e.pointerId != pointer) return;
            canvas.ReleasePointer(pointer);
            pointer = -1;
        }

        void Zoom(WheelEvent e)
        {
            Set(2, view.Pose[2] - Mathf.Clamp(e.delta.y, -4, 4) * (e.shiftKey ? .25f : 1.5f));
            e.StopPropagation();
        }

        public void Dispose(bool saved)
        {
            if (pointer >= 0) canvas.ReleasePointer(pointer);
            layer.RemoveFromHierarchy();
            if (studioKnife != null)
            {
                studioKnife.StopPreview();
                return;
            }
            if (knife)
            {
                knife.StopPreview();
                if (!saved)
                {
                    knife.SetFpp(originalFpp);
                    knife.Preview(originalSleeves);
                }
                return;
            }
            if (!view) return;
            if (!saved) view.Views = original;
            view.ShowMotion(OrchidView.Preview.Off);
        }
    }
}
