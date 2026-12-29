using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class HunterHUD
    {
        string packNotice;
        Stack dragging;
        int tab;
        Label dragLabel;
        FieldPack dragOwner;
        int dragPointer = -1;
        int dragStartCell = -1;
        LootContainer shownBox;
        int shownCells = -1;

        sealed class PackCell
        {
            public FieldPack owner;
            public int cell;
        }

        void SetupPack()
        {
            dragLabel = labels["drag"]; dragLabel.pickingMode = PickingMode.Ignore; Show(dragLabel, false);

            var bagCanvas = root.Q("bagCanvas");
            if (bagCanvas != null)
            {
                bagCanvas.generateVisualContent += ctx =>
                {
                    var box = EndflowerUI.Box(bagCanvas);
                    EndflowerUI.DrawDotGrid(ctx.painter2D, box, 36f, 0.06f);
                    EndflowerUI.DrawCornerSquares(ctx.painter2D, box, 22f, 6f, 0.92f);
                };
            }
            var packDialog = root.Q("packDialog");
            if (packDialog != null)
                packDialog.generateVisualContent += ctx => EndflowerUI.DrawArchitecturalFrame(ctx.painter2D, EndflowerUI.Box(packDialog), true, 0.56f);
            var packTitleWrap = root.Q("packTitleWrap");
            if (packTitleWrap != null)
                packTitleWrap.generateVisualContent += ctx => EndflowerUI.DrawTitleOrnament(ctx.painter2D, EndflowerUI.Box(packTitleWrap));
            var packGrad = root.Q("packGrad");
            if (packGrad != null && EndflowerUI.GradientRule)
                packGrad.style.backgroundImage = new StyleBackground(EndflowerUI.GradientRule);
            var packFooterRule = root.Q("packFooterRule");
            if (packFooterRule != null)
            {
                packFooterRule.generateVisualContent += ctx =>
                {
                    var r = EndflowerUI.Box(packFooterRule);
                    float y = r.height * 0.5f;
                    EndflowerUI.Line(ctx.painter2D, new Vector2(8, y), new Vector2(r.width - 8, y), EndflowerUI.Hairline, 1f);
                    EndflowerUI.Diamond(ctx.painter2D, new Vector2(4, y), 3.6f, EndflowerUI.Ivory, false, 1f);
                    EndflowerUI.Diamond(ctx.painter2D, new Vector2(r.width - 4, y), 3.6f, EndflowerUI.Ivory, false, 1f);
                };
            }
            var tuningDialog = root.Q("tuningDialog");
            if (tuningDialog != null)
                tuningDialog.generateVisualContent += ctx => EndflowerUI.DrawArchitecturalFrame(ctx.painter2D, EndflowerUI.Box(tuningDialog), false, 0.5f);

            bag.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (dragging == null) return;
                var at = bag.WorldToLocal(evt.position);
                dragLabel.style.left = at.x + 12; dragLabel.style.top = at.y + 10;
            });
            bag.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (dragging == null || evt.button != 0) return;
                var element = bag.panel.Pick(evt.position);
                while (element != null && !(element.userData is PackCell)) element = element.parent;
                var target = element?.userData as PackCell;
                if (target == null || (target.owner == dragOwner && (target.cell == dragStartCell || target.cell == dragging.cell)))
                {
                    if (target == null) lastClicked = null;
                    EndDrag(); return;
                }
                int limit = target.owner == h.pack ? int.MaxValue : (h.Searching ? h.Searching.Revealed : 0);
                bool moved;
                if (target.owner == dragOwner)
                {
                    var probe = new Stack { kind = dragging.kind, vertical = dragging.vertical, cell = target.cell };
                    moved = (target.owner == h.pack || target.owner.Visible(probe, limit)) && target.owner.Move(dragging, target.cell);
                }
                else moved = dragOwner.Transfer(dragging, target.owner, target.cell, limit);
                packNotice = moved ? "已移动" : "空间不足、尚未搜索或槽位不符";
                lastClicked = null; EndDrag(); RefreshPack();
            });
            bag.RegisterCallback<PointerCaptureOutEvent>(evt => { if (evt.pointerId == dragPointer) EndDrag(); });
        }

        void EndDrag()
        {
            int id = dragPointer; dragPointer = -1; dragStartCell = -1; dragging = null; dragOwner = null;
            if (id >= 0 && bag.HasPointerCapture(id)) bag.ReleasePointer(id);
            if (dragLabel != null) Show(dragLabel, false);
        }

        void UpdateSearch()
        {
            if (!h.bag || !h.Searching) { shownBox = null; shownCells = -1; return; }
            var box = h.Searching;
            box.SearchFor(Time.deltaTime);
            if (UnityEngine.InputSystem.Keyboard.current?.spaceKey.wasPressedThisFrame == true)
                TakeAll(box);
            if (dragging == null && (shownBox != box || shownCells != box.Revealed))
            {
                shownBox = box; shownCells = box.Revealed; RefreshPack();
            }
        }

        void TakeAll(LootContainer box)
        {
            if (!box || !h.bag || h.Searching != box || dragging != null || modal || h.tuning ||
                box.Opening || !box.Searched || box.Inventory.items.Count == 0) return;
            int moved = box.TakeAll(h.pack);
            int left = box.Inventory.items.Count;
            packNotice = left == 0 ? "物资已全部转移" :
                (moved > 0 ? "已转移部分物资，" : "") + $"空间不足，容器内还剩 {left} 件";
            lastClicked = null;
            RefreshPack();
        }

        void SearchAction(VisualElement column, LootContainer box)
        {
            int count = box.Inventory.items.Count;
            var row = new VisualElement();
            row.AddToClassList("ivory-btn-wrap");
            row.AddToClassList("loot-action");
            column.Add(row);
            var rail = new VisualElement();
            rail.AddToClassList("btn-rail");
            row.Add(rail);
            var button = new Button(() => TakeAll(box))
                { name = "takeAll", text = "◀  一键转移", focusable = false };
            button.AddToClassList("ivory-button");
            var key = new Label("Space") { pickingMode = PickingMode.Ignore };
            key.AddToClassList("loot-key");
            button.Add(key);
            button.SetEnabled(box.Searched && count > 0);
            row.Add(button);
            var hint = new Label(!box.Searched ? "搜索完毕后可一键转移" :
                count == 0 ? "容器已空" : $"{count} 件物资 · 优先补齐装备区");
            hint.AddToClassList("loot-hint");
            column.Add(hint);
        }

        void RefreshPack()
        {
            var grids = root.Q("grids"); grids.Clear(); h.SyncGuns();
            if (archive != null)
            {
                var archiveBtn = root.Q<Button>("archive");
                if (archiveBtn != null)
                {
                    int got = archive.档案.Count(c => State(c) > 0);
                    archiveBtn.text = $"■   记忆收藏    {got:00} / {archive.档案.Length:00}";
                }
            }

            var left = new VisualElement(); left.style.flexDirection = FlexDirection.Row; grids.Add(left);
            PackGrid(left, "01   /   武器", h.pack, h.pack.GearStart, 1, 7, true, false);
            PackGrid(left, "02   /   装备区", h.pack, 0, h.pack.tactical.x, h.pack.tactical.y, false, false);
            PackGrid(left, "03   /   背包仓储", h.pack, h.pack.StorageStart, h.pack.storage.x, h.pack.storage.y, false, true);
            if (h.Searching)
            {
                var box = h.Searching; var inv = box.Inventory;
                string caption = box.Searched ? "04   /   搜寻容器" : $"搜索中  {box.Revealed}/{inv.GearStart}";
                PackGrid(grids, caption, inv, 0, inv.storage.x, inv.storage.y, false, false);
            }
            string Stock(int i)
            {
                var kind = (Item)i;
                int stored = h.pack.items.Where(s => s.kind == kind && s.cell >= h.pack.StorageStart && s.cell < h.pack.GearStart).Sum(s => s.count);
                return $"{h.magazine[i]} / {h.pack.Count(kind)} / {stored}";
            }
            Write("stock", $"弹匣 / 装备区备弹 / 背包备弹      <color=#D9443A>■</color> 红  {Stock(0)}      <color=#4288D4>■</color> 蓝  {Stock(1)}");
            string notice = packNotice ?? "";
            if (notice.Length == 0 && h.Searching && h.Searching.Searched && h.Searching.Inventory.items.Count > 0)
                notice = "<color=#F4D573>搜索完毕，点击「一键转移」或按空格键收取物资。</color>";
            Write("packNotice", notice);
        }

        void BindItemPointer(VisualElement el, FieldPack owner, Stack stack, int anchorCell, bool chest, int revealed)
        {
            el.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button == 1)
                {
                    var rotated = new Stack { kind = stack.kind, cell = stack.cell, vertical = !stack.vertical };
                    packNotice = (!chest || owner.Visible(rotated, revealed)) && owner.Rotate(stack) ? "已旋转" : "无法旋转";
                    lastClicked = null; RefreshPack(); return;
                }
                if (evt.button != 0) return;
                if (lastClicked == stack && Time.unscaledTime - lastClickTime < .35f)
                {
                    bool moved;
                    if (h.Searching)
                    {
                        var dest = chest ? h.pack : h.Searching.Inventory;
                        moved = owner.Transfer(stack, dest, -1, chest ? int.MaxValue : h.Searching.Revealed);
                    }
                    else if (!chest)
                    {
                        moved = h.pack.QuickMoveZone(stack);
                    }
                    else moved = false;
                    packNotice = moved ? "已快速移动" : "没有可用空间或槽位不符";
                    lastClicked = null; EndDrag(); RefreshPack(); return;
                }
                lastClicked = stack; lastClickTime = Time.unscaledTime;
                dragging = stack; dragOwner = owner; dragStartCell = anchorCell; dragPointer = evt.pointerId; bag.CapturePointer(dragPointer);
                dragLabel.text = stack.kind.Label();
                dragLabel.style.borderLeftColor = EndflowerUI.ItemPolarityColor(stack.kind);
                var at = bag.WorldToLocal(evt.position);
                dragLabel.style.left = at.x + 12; dragLabel.style.top = at.y + 10; Show(dragLabel, true);
            });
        }

        static string ShortBagLabel(Item kind) => kind switch
        {
            Item.红枪 => "置壹算子",
            Item.蓝枪 => "归零算子",
            Item.刀 => "归零之刃",
            Item.巴贝奇的工业核心 => "巴贝奇核心",
            Item.利维坦的守卫核心 => "利维坦核心",
            Item.赫尔墨斯的通讯核心 => "赫尔墨斯核心",
            _ => kind.Label()
        };

        void PackGrid(VisualElement parent, string title, FieldPack owner, int start, int width, int height, bool gear, bool isStorage)
        {
            var col = new VisualElement(); col.AddToClassList("column");
            var heading = new Label(title); heading.AddToClassList("column-title"); col.Add(heading);
            parent.Add(col);
            bool chest = owner != h.pack;
            int revealed = chest ? h.Searching.Revealed : int.MaxValue;
            float hMax = Mathf.Clamp(root.layout.height - 295f, 240, 396);

            if (gear)
            {
                float slotW = 190f;
                float slotH = Mathf.Floor(hMax / 7f) - 4f;
                int[] order = { 0, 3, 5, 1, 4, 6, 2 };
                for (int y = 0; y < 7; y++)
                {
                    int n = start + order[y];
                    var stack = owner.At(n);
                    var slotEl = new VisualElement();
                    slotEl.AddToClassList("weapon-slot");
                    slotEl.style.width = slotW;
                    slotEl.style.height = slotH;
                    slotEl.style.borderLeftColor = y == 6 ? EndflowerUI.Ivory : EndflowerUI.PolarityAccent(y < 3 ? 0 : 1);
                    slotEl.userData = new PackCell { owner = owner, cell = n };

                    bool isEquipped = stack != null && stack == owner.Equipped(stack.kind.Slot());
                    bool isHeld = isEquipped && h.Armed && stack.kind.Slot() == h.slot;
                    if (isHeld) slotEl.AddToClassList("weapon-active");
                    else if (isEquipped) slotEl.AddToClassList("weapon-equipped");

                    string labelText = stack == null
                        ? (y < 3 ? "红色枪位" : y < 6 ? "蓝色枪位" : "刀位")
                        : (isEquipped ? "◆  " : "") + ShortBagLabel(stack.kind);
                    var lbl = new Label(labelText) { pickingMode = PickingMode.Ignore };
                    lbl.AddToClassList("weapon-slot-label");
                    if (stack == null) lbl.AddToClassList("weapon-slot-empty");
                    slotEl.Add(lbl);

                    if (stack != null)
                    {
                        var tex = EndflowerUI.WeaponIcon(stack.kind);
                        if (tex)
                        {
                            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                            icon.AddToClassList("weapon-slot-icon");
                            icon.style.backgroundImage = new StyleBackground(tex);
                            slotEl.Add(icon);
                        }
                        slotEl.tooltip = stack.kind.Label();
                        BindItemPointer(slotEl, owner, stack, n, false, revealed);
                    }
                    col.Add(slotEl);
                }
                return;
            }

            float cellW = Mathf.Floor(Mathf.Min(chest ? 200f : 56f, (chest ? 200f : h.Searching ? 430f : 490f) / width));
            float cellH = Mathf.Floor(Mathf.Min(48f, (hMax - (chest ? 74f : 0f)) / height - 2f));
            float stepX = cellW + 2f;
            float stepY = cellH + 2f;

            var surface = new VisualElement();
            surface.AddToClassList("grid-surface");
            surface.style.width = width * stepX;
            surface.style.height = height * stepY;
            col.Add(surface);
            if (chest) SearchAction(col, h.Searching);

            // Base grid drop-target cells
            for (int y = 0; y < height; y++)
            {
                var row = new VisualElement(); row.AddToClassList("row");
                surface.Add(row);
                for (int x = 0; x < width; x++)
                {
                    int n = start + y * width + x;
                    var stack = owner.At(n);
                    bool hidden = chest && (n >= revealed || (stack != null && !owner.Visible(stack, revealed)));
                    var cell = new Label(hidden ? (n == revealed ? "…" : "·") : "");
                    cell.AddToClassList("cell");
                    if (hidden) cell.AddToClassList("cell-hidden");
                    cell.style.width = cellW;
                    cell.style.height = cellH;
                    if (isStorage && y == 0 && !hidden && stack == null)
                    {
                        var idx = new Label((x + 1).ToString("00")) { pickingMode = PickingMode.Ignore };
                        idx.AddToClassList("col-index");
                        cell.Add(idx);
                    }
                    if (!hidden) cell.userData = new PackCell { owner = owner, cell = n };
                    row.Add(cell);
                }
            }

            // Subtle Orchid watermark on storage grid
            if (isStorage && EndflowerUI.OrchidCrest)
            {
                var wm = new VisualElement { pickingMode = PickingMode.Ignore };
                wm.AddToClassList("grid-watermark");
                wm.style.backgroundImage = new StyleBackground(EndflowerUI.OrchidCrest);
                surface.Add(wm);
            }

            // Unified spanning item tiles overlaid cleanly over grid cells
            int end = start + width * height;
            foreach (var stack in owner.items)
            {
                if (stack.cell < start || stack.cell >= end) continue;
                if (chest && !owner.Visible(stack, revealed)) continue;
                int local = stack.cell - start;
                int lx = local % width;
                int ly = local / width;
                var sz = stack.Size;

                float tileW = sz.x * stepX - 2f;
                float tileH = sz.y * stepY - 2f;
                var tile = new VisualElement();
                tile.AddToClassList("item-tile");
                tile.style.left = lx * stepX + 1f;
                tile.style.top = ly * stepY + 1f;
                tile.style.width = tileW;
                tile.style.height = tileH;
                tile.style.borderBottomColor = EndflowerUI.ItemPolarityColor(stack.kind);
                tile.userData = new PackCell { owner = owner, cell = stack.cell };

                bool activeGadget = !chest && owner.Tactical(stack) &&
                    (stack.kind == Item.跳跃型装置 || stack.kind == Item.无限弹药装置);
                bool isToken = TokenAccess.Kind(stack.kind) != BossTokens.无;
                if (activeGadget || isToken) tile.AddToClassList("item-tile-active");

                bool compactTile = tileH < 38f;
                if (!compactTile)
                {
                    var nameLbl = new Label(ShortBagLabel(stack.kind)) { pickingMode = PickingMode.Ignore };
                    nameLbl.AddToClassList("item-tile-name");
                    if (tileW < 52f) nameLbl.style.fontSize = 8.5f;
                    tile.Add(nameLbl);
                }

                var tex = EndflowerUI.ItemIcon(stack.kind);
                if (tex)
                {
                    var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("item-tile-icon");
                    if (compactTile) { icon.style.marginTop = 2; icon.style.marginBottom = 2; icon.style.minHeight = 14; }
                    icon.style.backgroundImage = new StyleBackground(tex);
                    if (stack.kind == Item.红弹) icon.style.unityBackgroundImageTintColor = new Color(0.95f, 0.88f, 0.85f);
                    else if (stack.kind == Item.蓝弹) icon.style.unityBackgroundImageTintColor = new Color(0.84f, 0.91f, 0.98f);
                    tile.Add(icon);
                }

                if ((int)stack.kind < 2)
                {
                    var cnt = new Label("×" + stack.count) { pickingMode = PickingMode.Ignore };
                    cnt.AddToClassList("item-tile-count");
                    tile.Add(cnt);
                }
                else if (activeGadget)
                {
                    var badge = new Label("生效") { pickingMode = PickingMode.Ignore };
                    badge.AddToClassList("item-tile-badge");
                    tile.Add(badge);
                }

                // Tooltips matching exact game rules
                if (isToken)
                    tile.tooltip = stack.kind.Label() + " · 靠近门按 F 提交，装备区和仓储均可使用";
                else if (stack.kind == Item.无限弹药装置)
                    tile.tooltip = "装备区生效 · 无限备弹，仍需换弹";
                else if (stack.kind == Item.跳跃型装置)
                    tile.tooltip = $"放在装备区，跳高 ×{FieldGear.Current.跳高倍率:0.##}，无需消耗";
                else
                    tile.tooltip = stack.kind.Label() + ((int)stack.kind < 2 ? " ×" + stack.count : "");

                BindItemPointer(tile, owner, stack, stack.cell, chest, revealed);
                surface.Add(tile);
            }
        }

        Stack lastClicked;
        float lastClickTime;

        void SetupSettings()
        {
            root.Q<Button>("traces").clicked += () => { h.showTraces = !h.showTraces; BuildOptions(); };
            root.Q<Button>("hitboxes").clicked += () => { h.showHitboxes = !h.showHitboxes; BuildOptions(); };
            root.Q<Button>("resetLab").clicked += () => h.ReloadCurrentScene();
            string[] pages = { "极性与护盾", "玩家与枪感", "巡逻机器人与弹幕", "关卡与刷怪", "极性与 Boss 调试", "关卡调试器" };
            tab = 5;
            for (int i = 0; i < pages.Length; i++)
            {
                int page = i;
                root.Q("tabs").Add(new Button(() => { tab = page; BuildOptions(); root.Q<ScrollView>("options").scrollOffset = Vector2.zero; }) { text = pages[i], focusable = false });
            }
        }

        void CloseSettingsPopups()
        {
            var panelRoot = document != null ? document.rootVisualElement : null;
            if (panelRoot == null) return;
            var tree = panelRoot.panel?.visualTree ?? panelRoot;
            panelRoot.panel?.focusController?.focusedElement?.Blur();
            foreach (var popup in tree.Query(className: GenericDropdownMenu.ussClassName).ToList())
            {
                using (var cancel = NavigationCancelEvent.GetPooled())
                {
                    cancel.target = popup;
                    popup.SendEvent(cancel);
                }
                if (popup.parent != null) popup.RemoveFromHierarchy();
            }
        }

        void BuildOptions()
        {
            CloseSettingsPopups();
            var area = root.Q<ScrollView>("options"); area.Clear();
            void Number(string name, float lo, float hi, float current, Action<float> set)
            {
                var s = new Slider(lo, hi) { value = current, label = $"{name}  {current:0.##}" };
                s.RegisterValueChangedCallback(e => { set(e.newValue); s.label = $"{name}  {e.newValue:0.##}"; });
                area.Add(s);
            }
            void ActionButton(string name, Action act) => area.Add(new Button(act) { text = name, focusable = false });
            root.Q<Button>("traces").text = "弹道显示  " + (h.showTraces ? "开" : "关");
            root.Q<Button>("hitboxes").text = "碰撞框  " + (h.showHitboxes ? "开" : "关");
            for (int i = 0; i < root.Q("tabs").childCount; i++) root.Q("tabs")[i].EnableInClassList("selected", i == tab);
            if (tab == 1 && h.CanOpenFraming)
                ActionButton((h.HasOrchidView ? "第一人称取景  ·  调整手模与角度" : "战斗刀  ·  手模与动画方案") + (DebugPlay.Enabled ? "  U" : ""), h.OpenFraming);
            if (h.dev) h.dev.BuildPage(tab, area, BuildOptions);
            if (tab >= 4) return;
            var b = h.balance;
            if (tab == 0)
            {
                Number("正面防护角度", 30, 180, b.正面防护角度, v => b.正面防护角度 = v);
                Number("举盾移速系数", .1f, 1, b.举盾移速系数, v => b.举盾移速系数 = v);
                Number("直线弹体力消耗", 0, 100, b.直线弹消耗, v => b.直线弹消耗 = v);
                Number("追踪弹体力消耗", 0, 100, b.追踪弹消耗, v => b.追踪弹消耗 = v);
                Number("破盾停用（秒）", 0, 3, b.破盾时长, v => b.破盾时长 = v);
            }
            else if (tab == 1)
            {
                if (h.arena.IsPolarity)
                {
                    foreach (int color in new[] { 0, 1 })
                    {
                        var kinds = color == 0
                            ? new[] { Item.红枪, Item.壹之反转, Item.沙漠之蝎红, Item.红狙, Item.红色步枪 }
                            : new[] { Item.蓝枪, Item.零之顺转, Item.沙漠之蝎蓝, Item.蓝狙, Item.蓝色步枪 };
                        var choices = kinds.Select(k => k.Label()).ToList();
                        var cur = h.EquippedKind(color) ?? kinds[0];
                        int idx = Mathf.Max(0, Array.IndexOf(kinds, cur));
                        var picker = new DropdownField(color == 0 ? "红色武器" : "蓝色武器", choices, idx);
                        picker.RegisterValueChangedCallback(e =>
                        {
                            int picked = choices.IndexOf(e.newValue);
                            if (picked >= 0) h.SetSlotWeapon(color, kinds[picked]);
                            BuildOptions();
                        });
                        area.Add(picker);
                    }
                }
                ActionButton((DebugPlay.Enabled ? "视角模式（快捷键 C）：" : "视角模式：") + (h.ThirdPersonPreview ? "第三人称预览" : "第一人称"), () => { h.SetThirdPersonPreview(!h.ThirdPersonPreview); BuildOptions(); });
                Number("视角灵敏度", .1f, 4, h.sensitivity, v => { h.sensitivity = v; PlayerPrefs.SetFloat("DarkWoods.Mouse", v); PlayerPrefs.Save(); });
                Number("玩家生命上限", 50, 500, b.生命上限, v => { b.生命上限 = v; h.health = Mathf.Min(h.health, v); });
                Number("共享体力上限", 50, 500, b.体力上限, v => { b.体力上限 = v; h.stamina = Mathf.Min(h.stamina, v); });
                Number("当前武器切入（秒）", .05f, 2, h.Weapon.draw, v => h.Weapon.draw = v);
                Number("基础伤害", 1, 200, h.Weapon.damage, v => h.Weapon.damage = v);
                Number("爆头倍率", 1, 8, h.Weapon.headshot, v => h.Weapon.headshot = v);
                Number("战术换弹（秒）", .1f, 4, h.Weapon.reload, v => h.Weapon.reload = v);
                Number("空仓换弹（秒）", .1f, 5, h.Weapon.emptyReload, v => h.Weapon.emptyReload = v);
                Number("射速（发/分）", 40, 1200, h.Weapon.rpm, v => h.Weapon.rpm = v);
            }
            else if (tab == 2)
            {
                var drone = h.arena.Monsters.FirstOrDefault(e => e && e.data && e.data.种类 == Family.工蜂);
                if (!drone) { area.Add(new Label("场上暂无巡逻机器人")); return; }
                var m = drone.data;
                area.Add(new Label("当前巡逻机器人  " + m.名称));
                Number("移动速度（米/秒）", 1, 8, m.移速, v => m.移速 = v); Number("弹丸初速（米/秒）", 3, 30, m.弹速, v => m.弹速 = v);
                Number("开火预警（秒）", .2f, 2, m.预警, v => m.预警 = v); Number("变色间隔（秒）", 1, 10, m.换色间隔, v => m.换色间隔 = v);
                Number("攻击间隔（秒）", .2f, 10, m.开火间隔, v => m.开火间隔 = v); Number("连发数量", 1, 5, m.连发, v => m.连发 = Mathf.RoundToInt(v)); Number("连发间隔（秒）", .1f, .5f, m.连发间隔, v => m.连发间隔 = v);
            }
            else
            {
                if (h.arena.IsPolarity && !h.arena.UsesMonsterGates && !h.InHarbour && !h.InNexus)
                {
                    ActionButton("进入下一波", h.arena.NextWave);
                    if (h.arena.mode == Arena.Mode.极性战斗)
                    {
                        ActionButton("波次模式", () => h.arena.SetMode(0));
                        ActionButton("无限补怪", () => h.arena.SetMode(1));
                        ActionButton("静止木桩", () => h.arena.SetMode(2));
                    }
                }
                Number("背景音乐", 0, 1, BattleScore.Volume, v => BattleScore.Volume = v);
                var credits = new Label(BattleScore.Credit);
                credits.style.whiteSpace = WhiteSpace.Normal;
                area.Add(credits);
                foreach (var s in h.arena.library.关卡) ActionButton(ArenaNames.Display(s), () => SceneManager.LoadScene(s));
                foreach (var path in h.arena.library.自建关卡路径)
                    ActionButton(System.IO.Path.GetFileNameWithoutExtension(path), () => SceneManager.LoadScene(path));
            }
        }
    }
}
