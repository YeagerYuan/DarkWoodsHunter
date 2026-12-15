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
        internal bool HasOrchidView => orchid && orchid.isActiveAndEnabled && !ThirdPersonPreview && !Driving;

        // Runs before vehicle, debug and player actions. UI event propagation alone cannot
        // suppress bindings that poll the Input System directly.
        bool FramingInput()
        {
            var keys = Keyboard.current;
            bool toggle = keys != null && keys.uKey.wasPressedThisFrame;
            if (framingPanel != null)
            {
                if (health <= 0 || !HasOrchidView || toggle || (keys != null && keys.escapeKey.wasPressedThisFrame))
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
            if (!toggle || !HasOrchidView || bag || wheel || map || cinematic) return false;
            OpenFraming();
            return framingPanel != null;
        }

        internal void OpenFraming()
        {
            if (framingPanel != null || !HasOrchidView || health <= 0 || bag || wheel || map || cinematic) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (dev && dev.Popup) return;
            if (dev && dev.Flying) { Notice("请先按 V 退出自由飞行"); return; }
#endif
            tuning = guard = false;
            Lock(false);
            framingPanel = new OrchidFramingPanel(GetComponent<HunterHUD>().FramingRoot, orchid, CloseFraming);
        }

        internal void CancelFraming() => CloseFraming(false);

        void CloseFraming(bool saved)
        {
            if (framingPanel == null) return;
            framingPanel.Dispose(saved);
            framingPanel = null;
            framingClosedFrame = Time.frameCount;
            waitForRelease = true;
            if (health > 0 && !bag && !tuning && !wheel) Lock(true);
            if (saved) Notice("已保存第一人称取景");
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("工具/灰潮港/第一人称取景（播放中）")]
        static void EditOrchidView()
        {
            if (UnityEditor.EditorApplication.isPlaying && Current && Current.HasOrchidView)
                Current.OpenFraming();
            else
                UnityEditor.EditorUtility.DisplayDialog("第一人称取景",
                    "请播放灰潮港，使用第一人称和 1 号位赤焰手枪，然后在游戏画面按 U。", "知道了");
        }
#endif
    }

    internal sealed class OrchidFramingPanel
    {
        readonly OrchidView view;
        readonly OrchidPose original;
        readonly VisualElement layer, canvas;
        readonly Slider[] sliders = new Slider[6];
        readonly FloatField[] fields = new FloatField[6];
        readonly Label status;
        readonly Button[] modes = new Button[3], previews = new Button[5];
        int mode, dragMode, pointer = -1;
        Vector2 last;

        public OrchidFramingPanel(VisualElement root, OrchidView view, System.Action<bool> close)
        {
            this.view = view;
            original = view.Pose;
            layer = new VisualElement { name = "orchid-framing" };
            layer.AddToClassList("stretch");
            layer.styleSheets.Add(Resources.Load<StyleSheet>("DarkWoodsUI/OrchidFraming"));
            canvas = new VisualElement { name = "orchid-canvas", focusable = true };
            canvas.AddToClassList("stretch");
            layer.Add(canvas);
            canvas.RegisterCallback<PointerDownEvent>(Begin);
            canvas.RegisterCallback<PointerMoveEvent>(Drag);
            canvas.RegisterCallback<PointerUpEvent>(End);
            canvas.RegisterCallback<PointerCaptureOutEvent>(_ => pointer = -1);
            canvas.RegisterCallback<WheelEvent>(Zoom);

            var panel = new VisualElement { name = "orchid-panel" };
            layer.Add(panel);
            var top = Row(panel, "of-top");
            Text(top, "第一人称取景", "of-title");
            Text(top, "灰潮港   /   01", "of-id");
            var expand = AddButton(layer, "展开取景", () => panel.style.display = DisplayStyle.Flex);
            expand.name = "orchid-expand";
            expand.style.display = DisplayStyle.None;
            expand.clicked += () => expand.style.display = DisplayStyle.None;
            AddButton(top, "收起", () => {
                panel.style.display = DisplayStyle.None;
                expand.style.display = DisplayStyle.Flex;
            });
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
            AddButton(alignment, "对齐准星", () => { Set(3, 0); Set(4, 0); });

            var materials = Row(panel, "of-materials");
            Text(materials, "材质", "of-section");
            var refined = new Button { text = "精修" };
            var classic = new Button { text = "原版" };
            materials.Add(refined);
            materials.Add(classic);
            void SelectMaterials(bool useOriginal)
            {
                var pose = view.Pose;
                pose.originalMaterials = useOriginal;
                view.Pose = pose;
                refined.EnableInClassList("of-active", !useOriginal);
                classic.EnableInClassList("of-active", useOriginal);
            }
            refined.clicked += () => SelectMaterials(false);
            classic.clicked += () => SelectMaterials(true);
            SelectMaterials(original.originalMaterials);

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
            SetOffsets(original);
            root.Add(layer);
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
            status.text = centre ? "朝向已对齐准星" : "自由角度 · 仅改变外观";
            status.EnableInClassList("of-free", !centre);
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
            if (!view) return;
            if (!saved) view.Pose = original;
            view.ShowMotion(OrchidView.Preview.Off);
        }
    }
}
