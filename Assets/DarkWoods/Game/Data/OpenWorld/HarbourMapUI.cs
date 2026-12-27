using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace DarkWoods
{
    // 灰潮港二维大地图（M 键开关，步行/驾车通用）、尼尔风格红/黄任务圆圈、
    // 追踪指示条、抵达提醒以及驾车时的道路点击自动导航。
    public sealed class HarbourMapUI : MonoBehaviour
    {
        public const float MapMinX = -360f, MapMaxX = 360f;
        public const float MapMinZ = -430f, MapMaxZ = 360f;
        public const float MapWidth = MapMaxX - MapMinX;   // 720m
        public const float MapHeight = MapMaxZ - MapMinZ;  // 790m

        public static HarbourMapUI Instance { get; private set; }
        public bool IsOpen { get; private set; }

        UIDocument doc;
        VisualElement root, mapBackdrop, canvas, sidePanel, hudStrip, arrivalBanner, toastBox;
        Label headerMode, sideBadge, sideTitle, sideDesc, sideMeta, toastLabel;
        Button trackBtn, navTaskBtn, cancelNavBtn;
        Label hudTrackTitle, hudTrackDir, hudTrackDist, hudNavText, arrivalText;

        HarbourTask selectedTask;
        Texture2D mapTex;
        float toastUntil, arrivalUntil;
        readonly HashSet<string> arrivedIds = new();

        public static void Ensure()
        {
            if (Instance) return;
            var go = new GameObject("灰潮港  /  二维地图与任务界面");
            Instance = go.AddComponent<HarbourMapUI>();
        }

        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            mapTex = Resources.Load<Texture2D>("HarbourMap");
            BuildUI();
            SetOpen(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Toggle() => SetOpen(!IsOpen);

        public static void ForceClose()
        {
            if (Instance && Instance.IsOpen) Instance.SetOpen(false);
        }

        public void SetOpen(bool open)
        {
            var h = Hunter.Current;
            if (open && (!h || h.cinematic || h.health <= 0)) return;
            if (open && TrafficNexus.Instance && TrafficNexus.Instance.Active)
            {
                h.Notice("首领战期间无法打开大地图");
                return;
            }
            IsOpen = open;
            if (h)
            {
                h.map = open;
                if (open) { h.bag = false; h.tuning = false; h.CancelModalActions(); h.Lock(false); }
                else if (!h.bag && !h.tuning && !h.wheel) h.Lock(true);
            }
            if (mapBackdrop != null) mapBackdrop.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open)
            {
                if (!selectedTask && HarbourTask.Tracked) selectedTask = HarbourTask.Tracked;
                RefreshSidePanel();
                canvas?.MarkDirtyRepaint();
            }
        }

        void Update()
        {
            var h = Hunter.Current;
            if (!h || h.cinematic || h.health <= 0)
            {
                if (IsOpen) SetOpen(false);
                if (hudStrip != null) hudStrip.style.display = DisplayStyle.None;
                if (arrivalBanner != null) arrivalBanner.style.display = DisplayStyle.None;
                return;
            }

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.mKey.wasPressedThisFrame && !h.bag && !h.tuning && !h.wheel && (IsOpen || !h.Frozen))
                    Toggle();
                else if (IsOpen && kb.escapeKey.wasPressedThisFrame)
                    SetOpen(false);
            }

            if (IsOpen)
            {
                UpdateMapState(h);
                canvas?.MarkDirtyRepaint();
            }
            UpdateHudAndArrival(h);
        }

        void UpdateMapState(Hunter h)
        {
            var ap = h.Driving && h.Vehicle ? h.Vehicle.GetComponent<TideCarAutopilot>() : null;
            bool navOn = ap && ap.Active;
            headerMode.text = h.Driving
                ? (navOn ? $"驾驶模式  ·  自动导航进行中（剩余 {ap.RemainingMeters:F0}m）  ·  左键/右键点击马路重设目的地"
                         : "驾驶模式  ·  左键点击马路或右键任意道路启动自动导航（限速 50 km/h）")
                : "步行模式  ·  点击红/黄任务圆圈查看详情并追踪";
            cancelNavBtn.style.display = navOn ? DisplayStyle.Flex : DisplayStyle.None;
            toastBox.style.opacity = Time.unscaledTime < toastUntil ? 1f : 0f;
            RefreshSidePanel();
        }

        void UpdateHudAndArrival(Hunter h)
        {
            bool hideHud = (TrafficNexus.Instance && TrafficNexus.Instance.Active) || IsOpen || h.bag || h.tuning || h.wheel || h.health <= 0;
            var pos = h.Driving && h.Vehicle ? h.Vehicle.transform.position : h.transform.position;
            var yaw = h.Driving && h.Vehicle ? h.Vehicle.transform.eulerAngles.y : h.transform.eulerAngles.y;

            // 抵达任务圆圈检测
            foreach (var t in HarbourTask.All)
            {
                if (!t || t.完成) continue;
                float d = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(t.Center.x, t.Center.z));
                if (d <= t.半径 && arrivedIds.Add(t.Id))
                {
                    bool autoComplete = t.类型 == HarbourTaskKind.一般任务 && !t.GetComponent<SpecialZoneEntrance>();
                    if (autoComplete) t.Complete();
                    arrivalText.text = autoComplete
                        ? $"探索任务已完成  ·  {t.标题}"
                        : t.类型 == HarbourTaskKind.首领
                            ? $"已进入首领区域  ·  {t.标题}"
                            : $"已抵达任务区域  ·  {t.标题}";
                    arrivalUntil = Time.unscaledTime + 3.6f;
                }
                else if (d > t.半径 + 12f)
                {
                    arrivedIds.Remove(t.Id);
                }
            }

            bool showArrival = !hideHud && Time.unscaledTime < arrivalUntil;
            arrivalBanner.style.display = showArrival ? DisplayStyle.Flex : DisplayStyle.None;

            var tracked = HarbourTask.Tracked;
            var ap = h.Driving && h.Vehicle ? h.Vehicle.GetComponent<TideCarAutopilot>() : null;
            bool navOn = ap && ap.Active;
            hudStrip.style.display = hideHud ? DisplayStyle.None : DisplayStyle.Flex;

            if (tracked && !tracked.完成)
            {
                var delta = tracked.Center - pos; delta.y = 0;
                float dist = delta.magnitude;
                float bearing = Mathf.DeltaAngle(yaw, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg);
                hudTrackDir.text = ArrowFor(bearing);
                hudTrackDir.style.color = tracked.Tint;
                hudTrackTitle.text = (tracked.类型 == HarbourTaskKind.首领 ? "[首领] " : "[任务] ") + tracked.标题;
                hudTrackDist.text = dist <= tracked.半径 ? "已到达范围内" : $"{dist:F0} m";
                hudTrackTitle.parent.style.display = DisplayStyle.Flex;
            }
            else
            {
                hudTrackTitle.parent.style.display = DisplayStyle.None;
            }

            hudNavText.text = navOn
                ? $"自动导航中  ·  剩余 {ap.RemainingMeters:F0} m  ·  按 WASD / 空格接管  ·  [M] 地图"
                : "[M] 灰潮港全图";
        }

        static string ArrowFor(float angleDeg)
        {
            if (angleDeg >= -22.5f && angleDeg < 22.5f) return "↑";
            if (angleDeg >= 22.5f && angleDeg < 67.5f) return "↗";
            if (angleDeg >= 67.5f && angleDeg < 112.5f) return "→";
            if (angleDeg >= 112.5f && angleDeg < 157.5f) return "↘";
            if (angleDeg <= -22.5f && angleDeg > -67.5f) return "↖";
            if (angleDeg <= -67.5f && angleDeg > -112.5f) return "←";
            if (angleDeg <= -112.5f && angleDeg > -157.5f) return "↙";
            return "↓";
        }

        void ShowToast(string msg, float dur = 2.6f)
        {
            toastLabel.text = msg;
            toastUntil = Time.unscaledTime + dur;
            toastBox.style.opacity = 1f;
        }

        // ---------- 世界坐标 <-> 画布像素坐标 ----------
        Vector2 WorldToCanvas(Vector3 w, Rect r)
        {
            float u = (w.x - MapMinX) / MapWidth;
            float v = 1f - (w.z - MapMinZ) / MapHeight;
            return r.position + new Vector2(u * r.width, v * r.height);
        }

        Vector3 CanvasToWorld(Vector2 local, Rect r)
        {
            float u = Mathf.Clamp01((local.x - r.x) / Mathf.Max(1f, r.width));
            float v = Mathf.Clamp01((local.y - r.y) / Mathf.Max(1f, r.height));
            return new Vector3(MapMinX + u * MapWidth, 0, MapMaxZ - v * MapHeight);
        }

        float MetersToPixels(float meters, Rect r) => meters / MapWidth * r.width;

        void OnMapClick(PointerDownEvent evt)
        {
            if (evt.button != 0 && evt.button != 1) return;
            var r = canvas.contentRect;
            if (r.width < 10 || r.height < 10) return;
            Vector2 click = evt.localPosition;
            var world = CanvasToWorld(click, r);
            var h = Hunter.Current;
            bool driving = h && h.Driving && h.Vehicle;

            // 右键在驾驶时直接导航至马路（穿透任务圆圈）
            if (evt.button == 1)
            {
                if (driving)
                {
                    var ap = TideCarAutopilot.For(h.Vehicle);
                    if (ap.StartTo(world, out string msg))
                    {
                        ShowToast($"已设定自动导航目的地（{ap.RemainingMeters:F0}m）");
                        canvas.MarkDirtyRepaint();
                    }
                    else ShowToast(msg, 2.8f);
                }
                else ShowToast("提示：驾驶「潮汐 09」时右键点击马路可直接导航", 2f);
                return;
            }

            // 1. 左键优先命中未完成任务圆圈（已完成任务不拦截驾车道路点击）
            HarbourTask hitTask = null;
            float best = float.MaxValue;
            foreach (var t in HarbourTask.All)
            {
                if (!t) continue;
                if (driving && t.完成 && HarbourRoadGraph.TryPickRoadPoint(world, out _)) continue;
                var c = WorldToCanvas(t.Center, r);
                float pr = Mathf.Max(16f, MetersToPixels(t.半径, r));
                float d = Vector2.Distance(click, c);
                if (d <= pr && d < best) { best = d; hitTask = t; }
            }
            if (hitTask)
            {
                selectedTask = hitTask;
                RefreshSidePanel();
                canvas.MarkDirtyRepaint();
                return;
            }

            // 2. 驾驶状态点击马路 → 启动自动导航
            if (driving)
            {
                var ap = TideCarAutopilot.For(h.Vehicle);
                if (ap.StartTo(world, out string msg))
                {
                    ShowToast($"已设定自动导航目的地（{ap.RemainingMeters:F0}m）");
                    canvas.MarkDirtyRepaint();
                }
                else
                {
                    ShowToast(msg, 2.8f);
                }
            }
            else
            {
                selectedTask = null;
                RefreshSidePanel();
                ShowToast("提示：驾驶「潮汐 09」时点击马路可开启自动导航", 2f);
            }
        }

        void RefreshSidePanel()
        {
            if (!selectedTask)
            {
                sideBadge.text = "灰潮港战术总览";
                sideBadge.style.color = new Color(.84f, .82f, .76f);
                sideTitle.text = "点击任务圆圈查看详情";
                sideDesc.text = $"红色圆圈代表首领 / 特殊区域任务，黄色圆圈代表一般探索任务。\n\n金色中线标出中心大道。东西 {HarbourGrid.Layout.eastWest.lanes} 车道，南北 {HarbourGrid.Layout.northSouth.lanes} 车道。\n\n驾车时点击地图上的任意马路即可启动自动导航（限速 50 km/h，靠右行驶，按 WASD 或空格随时接管）。";
                sideMeta.text = $"当前区域任务数：{HarbourTask.All.Count}";
                trackBtn.style.display = DisplayStyle.None;
                navTaskBtn.style.display = DisplayStyle.None;
                return;
            }

            var h = Hunter.Current;
            var pos = h ? (h.Driving && h.Vehicle ? h.Vehicle.transform.position : h.transform.position) : Vector3.zero;
            float dist = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(selectedTask.Center.x, selectedTask.Center.z));
            bool tracked = HarbourTask.Tracked == selectedTask;

            sideBadge.text = selectedTask.完成 ? "已完成" : selectedTask.类型 == HarbourTaskKind.首领 ? "首领目标  ·  BOSS" : "一般任务";
            sideBadge.style.color = selectedTask.Tint;
            sideTitle.text = selectedTask.标题;
            sideDesc.text = string.IsNullOrEmpty(selectedTask.描述) ? "前往标记圆圈区域执行调查或战斗。" : selectedTask.描述;
            sideMeta.text = $"直线距离：{dist:F0} m    ·    区域半径：{selectedTask.半径:F0} m";

            trackBtn.style.display = selectedTask.完成 ? DisplayStyle.None : DisplayStyle.Flex;
            trackBtn.text = tracked ? "取消追踪" : "追踪此任务";
            navTaskBtn.style.display = h && h.Driving && h.Vehicle ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // ---------- 二维地图矢量绘制（尼尔风格圆圈 + 路网 + 导航线 + 玩家/车辆） ----------
        void DrawMapOverlay(MeshGenerationContext ctx)
        {
            var r = canvas.contentRect;
            if (r.width < 10 || r.height < 10) return;
            var p = ctx.painter2D;

            // 按各轴的地图比例描出道路，宽度与点击判定、街区占地共用 HarbourGrid。
            for (int i = 0; i < HarbourRoadGraph.Lines; i++)
            {
                float axis = HarbourGrid.Line(i);
                bool avenue = HarbourGrid.IsAvenue(axis);
                for (int hAxis = 0; hAxis < 2; hAxis++)
                {
                    bool east = hAxis == 0;
                    float half = HarbourGrid.HalfWidth(axis, east);
                    var section = HarbourGrid.Layout.Along(east);
                    float scale = east ? r.height / MapHeight : r.width / MapWidth;
                    void Stripe(float offset, float width, Color tint, float start, float end)
                    {
                        Vector2 At(float d) => WorldToCanvas(east ? new Vector3(d,0,axis+offset) : new Vector3(axis+offset,0,d),r);
                        p.strokeColor=tint;
                        p.lineWidth=width;
                        p.BeginPath(); p.MoveTo(At(start)); p.LineTo(At(end)); p.Stroke();
                    }
                    Stripe(0, 2 * half * scale, avenue ? new Color(.24f,.29f,.31f,.60f) : new Color(.78f,.84f,.86f,.28f), HarbourGrid.Origin, HarbourGrid.Max);
                    if (!avenue) continue;
                    for (int j=0; j<HarbourGrid.Blocks; j++)
                    {
                        float a=HarbourGrid.PlotMin(j,east), b=HarbourGrid.PlotMax(j,east);
                        Stripe(0, section.median ? Mathf.Max(2, scale*1.2f) : 1.1f, new Color(.99f,.78f,.39f,.94f), a, b);
                        for (int side=-1; side<=1; side+=2)
                        {
                            Stripe(side*half, .88f, new Color(.94f,.93f,.85f,.78f), a,b);
                            if (scale * section.laneWidth < 1.1f) continue;
                            for (int lane=1; lane<section.EachWay; lane++)
                                Stripe(side*(section.Island+lane*section.laneWidth),Mathf.Min(.72f,.35f*scale*section.laneWidth),new Color(.89f,.92f,.92f,.55f),a,b);
                        }
                    }
                }
            }

            // 2. 自动导航路线折线与终点菱形
            var h = Hunter.Current;
            var ap = h && h.Driving && h.Vehicle ? h.Vehicle.GetComponent<TideCarAutopilot>() : null;
            if (ap && ap.Active && ap.Route.Count > 1)
            {
                p.strokeColor = new Color(.25f, .92f, .96f, .92f);
                p.lineWidth = 3f;
                p.BeginPath();
                p.MoveTo(WorldToCanvas(ap.Route[0], r));
                for (int i = 1; i < ap.Route.Count; i++) p.LineTo(WorldToCanvas(ap.Route[i], r));
                p.Stroke();

                var dest = WorldToCanvas(ap.Destination, r);
                p.fillColor = new Color(.25f, .92f, .96f, .95f);
                p.BeginPath();
                p.MoveTo(dest + new Vector2(0, -8));
                p.LineTo(dest + new Vector2(8, 0));
                p.LineTo(dest + new Vector2(0, 8));
                p.LineTo(dest + new Vector2(-8, 0));
                p.ClosePath();
                p.Fill();
            }

            // 3. 尼尔风格任务圆圈（红色=首领，黄色=一般任务）
            float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 3.4f);
            foreach (var t in HarbourTask.All)
            {
                if (!t) continue;
                var c = WorldToCanvas(t.Center, r);
                float pr = Mathf.Max(14f, MetersToPixels(t.半径, r));
                var col = t.Tint;
                bool isSel = t == selectedTask;
                bool isTrk = t == HarbourTask.Tracked;

                // 半透明填充底圆
                p.fillColor = new Color(col.r, col.g, col.b, t.完成 ? .10f : isSel ? .28f : .18f);
                p.BeginPath(); p.Arc(c, pr, 0, 360); p.ClosePath(); p.Fill();

                // 主描边环
                p.strokeColor = new Color(col.r, col.g, col.b, t.完成 ? .45f : .92f);
                p.lineWidth = isSel || isTrk ? 2.6f : 1.8f;
                p.BeginPath(); p.Arc(c, pr, 0, 360); p.Stroke();

                // 尼尔风内细环 + 四向十字刻度
                p.strokeColor = new Color(col.r, col.g, col.b, t.完成 ? .25f : .52f);
                p.lineWidth = 1f;
                p.BeginPath(); p.Arc(c, pr * .78f, 0, 360); p.Stroke();
                float tick = 5f;
                foreach (var dir in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
                {
                    p.BeginPath(); p.MoveTo(c + dir * (pr - tick)); p.LineTo(c + dir * (pr + tick)); p.Stroke();
                }

                // 追踪中增加脉冲外波
                if (isTrk && !t.完成)
                {
                    float outer = pr + 4f + pulse * 8f;
                    p.strokeColor = new Color(col.r, col.g, col.b, (1f - pulse) * .75f);
                    p.lineWidth = 1.6f;
                    p.BeginPath(); p.Arc(c, outer, 0, 360); p.Stroke();
                }

                // 中心小圆点
                p.fillColor = col;
                p.BeginPath(); p.Arc(c, 3.2f, 0, 360); p.ClosePath(); p.Fill();
            }

            // 4. 玩家载具与红/蓝交通车怪物标记
            foreach (var mob in TrafficCarMonster.All)
            {
                if (!mob || mob.Dead) continue;
                var mp = WorldToCanvas(mob.transform.position, r);
                p.fillColor = mob.极性 == 0 ? new Color(.95f, .22f, .18f, .92f) : new Color(.20f, .58f, 1f, .92f);
                p.BeginPath(); p.Arc(mp, 3.6f, 0, 360); p.ClosePath(); p.Fill();
            }
            foreach (var car in TideCar.Fleet)
            {
                if (!car) continue;
                var cp = WorldToCanvas(car.transform.position, r);
                p.fillColor = car.Driver ? new Color(.35f, .95f, 1f) : new Color(.72f, .86f, .92f, .85f);
                p.BeginPath();
                p.MoveTo(cp + new Vector2(-5, -3)); p.LineTo(cp + new Vector2(5, -3));
                p.LineTo(cp + new Vector2(5, 3)); p.LineTo(cp + new Vector2(-5, 3));
                p.ClosePath(); p.Fill();
            }

            // 5. 玩家位置与朝向箭头
            if (h)
            {
                var pos = h.Driving && h.Vehicle ? h.Vehicle.transform.position : h.transform.position;
                float yaw = (h.Driving && h.Vehicle ? h.Vehicle.transform.eulerAngles.y : h.transform.eulerAngles.y) * Mathf.Deg2Rad;
                var pp = WorldToCanvas(pos, r);
                var fwd = new Vector2(Mathf.Sin(yaw), -Mathf.Cos(yaw));
                var right = new Vector2(-fwd.y, fwd.x);

                p.fillColor = new Color(.97f, .96f, .90f, 1f);
                p.strokeColor = new Color(.06f, .08f, .10f, .95f);
                p.lineWidth = 1.6f;
                p.BeginPath();
                p.MoveTo(pp + fwd * 11f);
                p.LineTo(pp - fwd * 7f + right * 6.5f);
                p.LineTo(pp - fwd * 3.5f);
                p.LineTo(pp - fwd * 7f - right * 6.5f);
                p.ClosePath();
                p.Fill();
                p.Stroke();
            }
        }

        // ---------- 构建 UI Toolkit 界面 ----------
        void BuildUI()
        {
            doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = Resources.Load<PanelSettings>("DarkWoodsUI/CombatPanel");
            doc.sortingOrder = 45;
            root = doc.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            root.style.position = Position.Absolute;
            root.style.left = root.style.right = root.style.top = root.style.bottom = 0;
            var font = HunterHUD.UiFont;
            if (font) root.style.unityFontDefinition = FontDefinition.FromFont(font);

            // === 1. 常驻 HUD 顶部追踪条 ===
            hudStrip = new VisualElement { pickingMode = PickingMode.Ignore };
            hudStrip.style.position = Position.Absolute;
            hudStrip.style.top = 14; hudStrip.style.left = 0; hudStrip.style.right = 0;
            hudStrip.style.alignItems = Align.Center;
            root.Add(hudStrip);

            var trackBar = new VisualElement { pickingMode = PickingMode.Ignore };
            trackBar.style.flexDirection = FlexDirection.Row;
            trackBar.style.alignItems = Align.Center;
            trackBar.style.backgroundColor = new Color(.09f, .09f, .082f, .86f);
            trackBar.style.borderLeftWidth = 3; trackBar.style.borderLeftColor = EndflowerUI.Ivory;
            trackBar.style.paddingLeft = 14; trackBar.style.paddingRight = 14;
            trackBar.style.paddingTop = 6; trackBar.style.paddingBottom = 6;
            trackBar.style.marginBottom = 4;

            hudTrackDir = new Label("↑");
            hudTrackDir.style.fontSize = 18; hudTrackDir.style.marginRight = 10;
            hudTrackTitle = new Label();
            hudTrackTitle.style.fontSize = 14; hudTrackTitle.style.color = new Color(.95f, .93f, .88f);
            hudTrackTitle.style.marginRight = 14;
            hudTrackDist = new Label();
            hudTrackDist.style.fontSize = 14; hudTrackDist.style.color = new Color(.84f, .82f, .76f);
            trackBar.Add(hudTrackDir); trackBar.Add(hudTrackTitle); trackBar.Add(hudTrackDist);
            hudStrip.Add(trackBar);

            hudNavText = new Label("[M] 灰潮港全图");
            hudNavText.style.fontSize = 12; hudNavText.style.color = new Color(.84f, .86f, .82f, .82f);
            hudNavText.style.backgroundColor = new Color(.05f, .06f, .07f, .52f);
            hudNavText.style.paddingLeft = 10; hudNavText.style.paddingRight = 10;
            hudNavText.style.paddingTop = 3; hudNavText.style.paddingBottom = 3;
            hudStrip.Add(hudNavText);

            // === 2. 抵达任务区域横幅 ===
            arrivalBanner = new VisualElement { pickingMode = PickingMode.Ignore };
            arrivalBanner.style.position = Position.Absolute;
            arrivalBanner.style.top = 96; arrivalBanner.style.left = 0; arrivalBanner.style.right = 0;
            arrivalBanner.style.alignItems = Align.Center;
            arrivalBanner.style.display = DisplayStyle.None;
            arrivalText = new Label();
            arrivalText.style.fontSize = 18; arrivalText.style.color = new Color(.96f, .93f, .84f);
            arrivalText.style.letterSpacing = 3;
            arrivalText.style.backgroundColor = new Color(.09f, .09f, .082f, .92f);
            arrivalText.style.borderTopWidth = 1; arrivalText.style.borderBottomWidth = 1;
            arrivalText.style.borderTopColor = arrivalText.style.borderBottomColor = EndflowerUI.HairlineStrong;
            arrivalText.style.paddingLeft = 28; arrivalText.style.paddingRight = 28;
            arrivalText.style.paddingTop = 9; arrivalText.style.paddingBottom = 9;
            arrivalBanner.Add(arrivalText);
            root.Add(arrivalBanner);

            // === 3. 全屏二维大地图面板 ===
            mapBackdrop = new VisualElement();
            mapBackdrop.style.position = Position.Absolute;
            mapBackdrop.style.left = mapBackdrop.style.right = mapBackdrop.style.top = mapBackdrop.style.bottom = 0;
            mapBackdrop.style.backgroundColor = new Color(.075f, .075f, .068f, .95f);
            mapBackdrop.generateVisualContent += ctx => EndflowerUI.DrawCornerSquares(ctx.painter2D, EndflowerUI.Box(mapBackdrop), 20f, 6f, 0.9f);
            mapBackdrop.style.paddingLeft = 32; mapBackdrop.style.paddingRight = 32;
            mapBackdrop.style.paddingTop = 22; mapBackdrop.style.paddingBottom = 22;
            root.Add(mapBackdrop);

            // 顶栏
            var topBar = new VisualElement();
            topBar.style.flexDirection = FlexDirection.Row;
            topBar.style.alignItems = Align.Center;
            topBar.style.marginBottom = 14;
            topBar.style.borderBottomWidth = 1;
            topBar.style.borderBottomColor = new Color(.78f, .76f, .70f, .35f);
            topBar.style.paddingBottom = 10;

            var titleLbl = new Label("灰潮港  /  战区二维地图");
            titleLbl.style.fontSize = 22; titleLbl.style.color = EndflowerUI.Ivory;
            EndflowerUI.ApplySerif(titleLbl);
            titleLbl.style.letterSpacing = 4; titleLbl.style.marginRight = 24;
            headerMode = new Label();
            headerMode.style.fontSize = 13; headerMode.style.color = new Color(.75f, .80f, .78f);
            headerMode.style.flexGrow = 1;

            cancelNavBtn = MakeBtn("取消自动导航", () =>
            {
                var h = Hunter.Current;
                if (h && h.Vehicle) h.Vehicle.GetComponent<TideCarAutopilot>()?.Cancel();
            });
            cancelNavBtn.style.marginRight = 10;
            cancelNavBtn.style.display = DisplayStyle.None;
            var closeBtn = MakeBtn("关闭 [M / Esc]", () => SetOpen(false));
            topBar.Add(titleLbl); topBar.Add(headerMode); topBar.Add(cancelNavBtn); topBar.Add(closeBtn);
            mapBackdrop.Add(topBar);

            // 主体：左地图 + 右侧任务详情卡
            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexGrow = 1;
            mapBackdrop.Add(body);

            var mapHost = new VisualElement();
            mapHost.style.flexGrow = 1;
            mapHost.style.alignItems = Align.Center;
            mapHost.style.justifyContent = Justify.Center;
            mapHost.style.marginRight = 22;
            body.Add(mapHost);

            canvas = new VisualElement();
            canvas.style.width = 640;
            canvas.style.height = 702; // 严格保持 720 : 790 比例
            canvas.style.flexShrink = 0;
            mapHost.style.flexBasis = 0;
            mapHost.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                var host = evt.newRect;
                float k = Mathf.Min(host.width / MapWidth, host.height * .98f / MapHeight);
                if (k <= 0) return;
                canvas.style.width = MapWidth * k;
                canvas.style.height = MapHeight * k;
            });
            canvas.style.backgroundColor = new Color(.10f, .12f, .14f, 1f);
            canvas.style.borderTopWidth = canvas.style.borderBottomWidth = canvas.style.borderLeftWidth = canvas.style.borderRightWidth = 1.5f;
            canvas.style.borderTopColor = canvas.style.borderBottomColor = canvas.style.borderLeftColor = canvas.style.borderRightColor = new Color(.78f, .76f, .70f, .45f);
            if (mapTex) canvas.style.backgroundImage = new StyleBackground(mapTex);
            canvas.generateVisualContent += DrawMapOverlay;
            canvas.RegisterCallback<PointerDownEvent>(OnMapClick);
            mapHost.Add(canvas);

            // 提示浮条
            toastBox = new VisualElement { pickingMode = PickingMode.Ignore };
            toastBox.style.position = Position.Absolute;
            toastBox.style.bottom = 18;
            toastBox.style.backgroundColor = EndflowerUI.ObsidianPanel;
            toastBox.style.borderLeftWidth = 3; toastBox.style.borderLeftColor = EndflowerUI.Ivory;
            toastBox.style.paddingLeft = 16; toastBox.style.paddingRight = 16;
            toastBox.style.paddingTop = 8; toastBox.style.paddingBottom = 8;
            toastBox.style.opacity = 0;
            toastLabel = new Label();
            toastLabel.style.fontSize = 14; toastLabel.style.color = new Color(.96f, .94f, .88f);
            toastBox.Add(toastLabel);
            mapHost.Add(toastBox);

            // 右侧任务详情卡
            sidePanel = new VisualElement();
            sidePanel.style.width = 330;
            sidePanel.style.backgroundColor = EndflowerUI.ObsidianPanel;
            sidePanel.generateVisualContent += ctx => EndflowerUI.DrawArchitecturalFrame(ctx.painter2D, EndflowerUI.Box(sidePanel), false, 0.45f);
            sidePanel.style.borderTopWidth = sidePanel.style.borderBottomWidth = sidePanel.style.borderLeftWidth = sidePanel.style.borderRightWidth = 1;
            sidePanel.style.borderTopColor = sidePanel.style.borderBottomColor = sidePanel.style.borderLeftColor = sidePanel.style.borderRightColor = new Color(.78f, .76f, .70f, .28f);
            sidePanel.style.paddingLeft = 20; sidePanel.style.paddingRight = 20;
            sidePanel.style.paddingTop = 20; sidePanel.style.paddingBottom = 20;
            body.Add(sidePanel);

            sideBadge = new Label();
            sideBadge.style.fontSize = 12; sideBadge.style.letterSpacing = 3; sideBadge.style.marginBottom = 8;
            sideTitle = new Label();
            sideTitle.style.fontSize = 20; sideTitle.style.color = new Color(.95f, .93f, .88f);
            sideTitle.style.marginBottom = 12; sideTitle.style.whiteSpace = WhiteSpace.Normal;
            sideDesc = new Label();
            sideDesc.style.fontSize = 14; sideDesc.style.color = new Color(.80f, .79f, .75f);
            sideDesc.style.whiteSpace = WhiteSpace.Normal; sideDesc.style.marginBottom = 16;
            sideMeta = new Label();
            sideMeta.style.fontSize = 12; sideMeta.style.color = new Color(.65f, .67f, .64f);
            sideMeta.style.marginBottom = 18;

            trackBtn = MakeBtn("追踪此任务", () =>
            {
                if (!selectedTask) return;
                HarbourTask.Track(HarbourTask.Tracked == selectedTask ? null : selectedTask);
                RefreshSidePanel();
                canvas.MarkDirtyRepaint();
            });
            trackBtn.style.marginBottom = 10;

            navTaskBtn = MakeBtn("驾车自动导航至附近道路", () =>
            {
                var h = Hunter.Current;
                if (!selectedTask || !h || !h.Driving || !h.Vehicle) return;
                var road = HarbourGrid.NearestRoadPoint(selectedTask.Center);
                var ap = TideCarAutopilot.For(h.Vehicle);
                if (ap.StartTo(road, out string msg)) { ShowToast($"已设定路线前往「{selectedTask.标题}」附近道路"); canvas.MarkDirtyRepaint(); }
                else ShowToast(msg);
            });

            // 图例
            var legend = new VisualElement();
            legend.style.marginTop = 26;
            legend.style.borderTopWidth = 1; legend.style.borderTopColor = new Color(.78f, .76f, .70f, .25f);
            legend.style.paddingTop = 14;
            legend.Add(LegendRow(new Color(.86f, .16f, .12f), "红色圆圈  ·  首领 / 特殊区域"));
            legend.Add(LegendRow(new Color(.93f, .71f, .12f), "黄色圆圈  ·  一般探索任务"));
            legend.Add(LegendRow(new Color(.95f, .22f, .18f), "红/蓝圆点  ·  极性巡航车（击毁掉物资）"));
            legend.Add(LegendRow(new Color(.72f, .86f, .92f), "青白方块  ·  可驾驶载具「潮汐 09」"));
            legend.Add(LegendRow(new Color(.25f, .92f, .96f), "青色折线  ·  车辆自动导航路径"));
            legend.Add(LegendRow(new Color(.97f, .96f, .90f), "白色箭头  ·  玩家当前位置与朝向"));

            sidePanel.Add(sideBadge); sidePanel.Add(sideTitle); sidePanel.Add(sideDesc);
            sidePanel.Add(sideMeta); sidePanel.Add(trackBtn); sidePanel.Add(navTaskBtn);
            sidePanel.Add(legend);
        }

        static Button MakeBtn(string text, System.Action onClick)
        {
            var b = new Button(onClick) { text = text, focusable = false };
            b.style.backgroundColor = EndflowerUI.ObsidianCell;
            b.style.color = EndflowerUI.Ivory;
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 1;
            b.style.borderTopColor = b.style.borderBottomColor = b.style.borderLeftColor = b.style.borderRightColor = EndflowerUI.HairlineStrong;
            b.style.borderTopLeftRadius = b.style.borderTopRightRadius = b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 0;
            b.style.paddingTop = 8; b.style.paddingBottom = 8; b.style.paddingLeft = 14; b.style.paddingRight = 14;
            b.style.fontSize = 13.5f;
            return b;
        }

        static VisualElement LegendRow(Color c, string text)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 7;
            var dot = new VisualElement();
            dot.style.width = 10; dot.style.height = 10;
            dot.style.borderTopLeftRadius = dot.style.borderTopRightRadius = dot.style.borderBottomLeftRadius = dot.style.borderBottomRightRadius = 5;
            dot.style.backgroundColor = c;
            dot.style.marginRight = 10;
            var lbl = new Label(text);
            lbl.style.fontSize = 12; lbl.style.color = new Color(.78f, .78f, .74f);
            row.Add(dot); row.Add(lbl);
            return row;
        }
    }
}
