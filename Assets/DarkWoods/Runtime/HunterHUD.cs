using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class HunterHUD : MonoBehaviour
    {
        Hunter h;
        UIDocument document;
        VisualElement root, battle, wheel, dial, bag, settings, ink;
        VisualElement weaponArt, weaponAccent, weaponChannels, bossShieldWrap, energyWrap;
        readonly Dictionary<string, Label> labels = new();
        readonly Dictionary<string, VisualElement> bars = new();
        readonly List<VisualElement> enemies = new();
        readonly List<Stack> quick = new();
        readonly DamageBar lifeDamage = new(), bossDamage = new();
        float lastLifeFrac = 1f, lastBossFrac = 1f;
        int lastBossKey;
        string lastWeaponIcon;
        int lastWeaponChannel = -1, lastAvailableChannels = -1;
        Vector2 direction;
        int sector = -1;
        float guardAmount, nextReadout;
        bool wasBag, wasTuning;
        static readonly Color mint = EndflowerUI.Ivory, gold = EndflowerUI.WarnAmber, muted = EndflowerUI.Stone;

        void Awake()
        {
            h = GetComponent<Hunter>();
            var go = new GameObject("作战界面");
            go.transform.SetParent(transform, false);
            go.SetActive(false);
            document = go.AddComponent<UIDocument>();
            document.panelSettings = Resources.Load<PanelSettings>("DarkWoodsUI/CombatPanel");
            document.visualTreeAsset = Resources.Load<VisualTreeAsset>("DarkWoodsUI/Combat");
            document.sortingOrder = 5;
            go.SetActive(true);
            root = document.rootVisualElement.Q("screen");
            foreach (var label in root.Query<Label>().ToList())
                if (!string.IsNullOrEmpty(label.name)) labels[label.name] = label;
            foreach (var bar in root.Query(className: "bar").ToList()) bars[bar.name] = bar;
            battle = root.Q("battle"); wheel = root.Q("wheel"); dial = root.Q("dial");
            bag = root.Q("bag"); settings = root.Q("settings"); ink = root.Q("aim");
            ink.generateVisualContent += PaintCombat; dial.generateVisualContent += PaintWheel;

            // Wait for the first readout before showing any objective or boss decoration.
            Show(root.Q("encounter"), false);
            Show(root.Q("boss"), false);
            Show(root.Q("identity"), false);
            Show(root.Q("metrics"), false);
            var crest = root.Q("objCrest");
            if (crest != null && EndflowerUI.OrchidCrest)
                crest.style.backgroundImage = new StyleBackground(EndflowerUI.OrchidCrest);
            var objRule = root.Q("objRule");
            if (objRule != null) objRule.generateVisualContent += ctx => EndflowerUI.DrawObjectiveRule(ctx.painter2D, EndflowerUI.Box(objRule));

            var bossBand = root.Q("bossBarBand");
            if (bossBand != null) bossBand.generateVisualContent += ctx => EndflowerUI.DrawBossWhiskers(ctx.painter2D, EndflowerUI.Box(bossBand));
            bossShieldWrap = root.Q("bossShieldWrap");
            if (labels.TryGetValue("bossTitle", out var bossLbl)) EndflowerUI.ApplySerif(bossLbl);

            energyWrap = root.Q("energyWrap");
            var weaponFrame = root.Q("weaponFrame");
            if (weaponFrame != null) weaponFrame.generateVisualContent += ctx => EndflowerUI.DrawWeaponBracket(ctx.painter2D, EndflowerUI.Box(weaponFrame));
            var weaponGrad = root.Q("weaponGrad");
            if (weaponGrad != null && EndflowerUI.GradientRule)
                weaponGrad.style.backgroundImage = new StyleBackground(EndflowerUI.GradientRule);
            weaponArt = root.Q("weaponArt");
            if (weaponArt != null) weaponArt.style.scale = new Scale(new Vector2(-1, 1));
            weaponAccent = root.Q("weaponAccent");
            weaponChannels = root.Q("weaponChannels");
            if (weaponChannels != null)
            {
                weaponChannels.generateVisualContent += ctx =>
                {
                    int mask = lastAvailableChannels;
                    EndflowerUI.DrawChannelDiamonds(ctx.painter2D, weaponChannels.contentRect,
                        lastWeaponIcon == null ? -1 : lastWeaponChannel, (mask & 1) != 0, (mask & 2) != 0, (mask & 4) != 0);
                };
            }

            var closeBagBtn = root.Q<Button>("closeBag");
            closeBagBtn.focusable = false;
            closeBagBtn.clicked += () => { h.bag = false; h.Lock(true); ClearFocus(); };
            var closeSettingsBtn = root.Q<Button>("closeSettings");
            if (DebugPlay.Enabled) closeSettingsBtn.text = "返回游戏（I / Esc）";
            closeSettingsBtn.focusable = false;
            closeSettingsBtn.clicked += () => { h.tuning = false; ClearFocus(); };
            foreach (var btnName in new[] { "archive", "traces", "hitboxes", "resetLab" })
            {
                var btn = root.Q<Button>(btnName);
                if (btn != null) btn.focusable = false;
            }
            foreach (var element in battle.Query<VisualElement>().ToList()) element.pickingMode = PickingMode.Ignore;
            root.pickingMode = PickingMode.Ignore; document.rootVisualElement.pickingMode = PickingMode.Ignore;
            SetupPack(); SetupSettings(); SetupArchive();
            root.style.unityFontDefinition = FontDefinition.FromFont(UiFont);
            if (labels.TryGetValue("bossTitle", out var bt)) EndflowerUI.ApplySerif(bt);
            if (labels.TryGetValue("packHeading", out var ph)) EndflowerUI.ApplySerif(ph);
            if (h.Prologue || h.arena.Nyx || gameObject.scene.name is "修普诺斯港" or "修普诺斯港（原版）" or "修普诺斯港_雨后遗城") SetupPlayerMenu();
            if (h.InStudio) SetupStudioHUD();
        }

        internal static Font UiFont => Resources.Load<Font>("DarkWoodsUI/NotoSansCJKsc-Regular");

        static void Show(VisualElement e, bool on)
        {
            if (e == null) return;
            var value = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (e.style.display.value != value || e.style.display.keyword == StyleKeyword.Null) e.style.display = value;
        }
        void Write(string key, string value)
        {
            if (!labels.TryGetValue(key, out var label)) return;
            if (label.text != value) label.text = value;
        }
        void Bar(string key, float fraction)
        {
            if (!bars.TryGetValue(key, out var bar)) return;
            bar.style.width = Length.Percent(100f * Mathf.Clamp01(fraction));
        }

        void UpdateBossTrack(int bossKey, float fraction)
        {
            fraction = Mathf.Clamp01(fraction);
            if (bossKey != lastBossKey || fraction > lastBossFrac + 0.02f)
            {
                lastBossKey = bossKey;
                lastBossFrac = fraction;
                bossDamage.Hit(fraction);
            }
            else if (fraction < lastBossFrac - 0.001f)
            {
                bossDamage.Hit(lastBossFrac);
                lastBossFrac = fraction;
            }
            Bar("bossLife", fraction);
            Bar("bossTrail", Mathf.Max(fraction, bossDamage.Trail(fraction)));
        }

        public void BeginWheel()
        {
            quick.Clear();
            quick.AddRange(h.pack.items.Where(s => h.pack.Tactical(s) && s.kind == Item.急救包).OrderBy(s => s.cell));
            sector = quick.Count > 0 ? 0 : -1;
            direction = Vector2.zero;
            h.selectedKit = quick.Count > 0 ? quick[0] : null;
            foreach (var old in dial.Query<Label>(className: "kit-caption").ToList()) old.RemoveFromHierarchy();
            for (int i = 0; i < quick.Count && quick.Count <= 12; i++)
            {
                var v = WheelPoint(i * Mathf.PI * 2 / Sectors, 147);
                var label = new Label("急救包"); label.AddToClassList("kit-caption"); label.AddToClassList("center");
                label.style.position = Position.Absolute; label.style.width = 72;
                label.style.left = 212 + v.x - 36; label.style.top = 212 + v.y + 16;
                label.style.color = i == sector ? EndflowerUI.Ink : EndflowerUI.Ivory;
                label.style.textShadow = i == sector ? new TextShadow() : new TextShadow { color = new Color(0.04f, 0.04f, 0.035f, 0.9f), offset = new Vector2(0, 1), blurRadius = 3 };
                dial.Add(label);
            }
        }
        int Sectors => Mathf.Max(8, quick.Count);
        public void TrackWheel(Vector2 delta)
        {
            if (quick.Count == 0) { sector = -1; h.selectedKit = null; return; }
            direction = Vector2.ClampMagnitude(direction + new Vector2(delta.x, -delta.y), 85);
            if (direction.sqrMagnitude < 18 * 18)
            {
                sector = 0; h.selectedKit = quick[0];
            }
            else
            {
                float angle = Mathf.Repeat(Mathf.Atan2(direction.x, -direction.y), Mathf.PI * 2);
                float step = Mathf.PI * 2 / Sectors;
                int raw = Mathf.FloorToInt(angle / step + .5f) % Sectors;
                if (raw < quick.Count) sector = raw;
                else if (quick.Count == 1) sector = 0;
                else sector = angle < (quick.Count - 1 + Sectors) * .5f * step ? quick.Count - 1 : 0;
                h.selectedKit = quick[sector];
            }
            var captionsList = dial.Query<Label>(className: "kit-caption").ToList();
            for (int i = 0; i < captionsList.Count; i++)
            {
                bool active = i == sector;
                captionsList[i].style.color = active ? EndflowerUI.Ink : EndflowerUI.Ivory;
                captionsList[i].style.textShadow = active ? new TextShadow() : new TextShadow { color = new Color(0.04f, 0.04f, 0.035f, 0.9f), offset = new Vector2(0, 1), blurRadius = 3 };
            }
        }

        void LateUpdate()
        {
            // 回复期间仍允许玩家单独打开暂停菜单或调试面板。
            if (replyScore) replyScore.AllowDuringReply(!MenuOpen && !h.tuning);
            if (MenuOpen || h.tuning) sonny?.SuspendFilm();
            if (root == null || !h.arena || h.pack == null || MenuOpen) return;
            if (h.tuning)
            {
                if (!wasTuning)
                {
                    Show(battle, false); Show(bag, false); Show(wheel, false);
                    if (wasBag) { EndDrag(); wasBag = false; }
                    settings.BringToFront(); Show(settings, true);
                    if (modal || CanSkipDialogue) tab = 5;
                    if (tab == 5) root.Q<ScrollView>("options").scrollOffset = Vector2.zero;
                    if (studioHud != null)
                    {
                        Show(studioHud, false);
                        OpenStudioTools();
                    }
                    else BuildOptions();
                    wasTuning = true;
                }
                return;
            }
            if (!h.tuning && wasTuning) { CloseSettingsPopups(); wasTuning = false; }
            bool storyModal = StoryTick();
            bool hidden = h.Frozen || h.wheel;
            if (h.portHUD) PortTick(hidden);
            TickBossSpeech(hidden);
            sonny?.Tick(hidden);
            if (h.FurnaceCamera || h.Reconstructing) { Show(battle, false); Show(wheel, false); return; }
            if (storyModal) return;
            if (DriveUi()) return;
            CrosswalkDisplay();
            UpdateSearch();
            // 首次翻盖时搜格已经开始，开盖完成后再显示物资界面。
            Show(bag, h.bag && (!h.Searching || !h.Searching.Opening));
            Show(settings, h.tuning); Show(wheel, h.wheel);
            bool visible = !(h.dev && (h.dev.HideHud || h.dev.Popup));
            if (studioHud != null) UpdateStudioHUD(visible);
            else
            {
                bool playing = visible && !h.bag && !h.tuning && !h.wheel && !h.map;
                Show(battle, playing);
                DrawCombatNumbers(playing && !hidden && !h.Driving);
            }
            if (h.bag && !wasBag) { packNotice = ""; RefreshPack(); }
            if (!h.bag && wasBag) { lastClicked = null; EndDrag(); ClearFocus(); }
            wasBag = h.bag; wasTuning = h.tuning;
            if (h.wheel)
            {
                Write("wheelTitle", h.selectedKit != null ? "急救包" : "道具轮盘");
                string emptyHint = h.pack.CountStorage(Item.急救包) > 0
                    ? "装备区无急救包 — 按 B 从背包仓储拖入装备区"
                    : "背包内暂无急救包";
                Write("wheelHint", quick.Count == 0 ? emptyHint : h.selectedKit != null ? "松开 Tab 使用" : "移动鼠标选择");
                dial.MarkDirtyRepaint(); return;
            }
            if (h.bag || h.tuning || h.map || studioHud != null) return;
            guardAmount = Mathf.MoveTowards(guardAmount, h.guard ? 1 : 0, Time.deltaTime * 8);
            ink.MarkDirtyRepaint();
            string heli = SonnySignals.HelicopterPrompt(h);
            var terminal = MemoryTerminal.Nearby(h);
            PassageDoor door = null;
            ColorGate signalDoor = null;
            ArenaObject aimedLoot = null;
            if (heli.Length == 0 && !terminal) h.InteractionTargets(out door, out signalDoor, out aimedLoot, h.arena.IsPolarity || h.Classic);
            if (heli.Length > 0)
                InteractionTag(SonnySignals.BoardingPoint.position + Vector3.up * 1.45f, heli.StartsWith("[F]") ? "登上直升机" : "", "F");
            else if (terminal)
                InteractionTag(terminal.屏幕 ? terminal.屏幕.bounds.center : terminal.transform.position + Vector3.up * 1.25f, "上传记忆体", "F");
            else if (h.arena.TowerGate && h.arena.TowerGate.InReach(h))
                InteractionTag(h.arena.TowerGate.Anchor, h.arena.TowerGate.Prompt(h), "F", true);
            else if (signalDoor)
                InteractionTag(signalDoor.TokenAnchor, signalDoor.信物门禁.Prompt(h), "F", true);
            else if (door && !door.Locked)
                InteractionTag(door.PromptAnchor, door.Prompt.Replace("[F]", "").TrimStart('F', ' '), "F", door.NeedsTokens);
            else if (aimedLoot)
                InteractionTag(aimedLoot.Focus, aimedLoot.类型 == Role.弹药桌 ? "搜索补给台" : aimedLoot.ActionText, h.PickupBinding);
            else if (lootTag != null) Show(lootTag, false);
            if (Time.unscaledTime >= nextReadout) { nextReadout = Time.unscaledTime + .075f; UpdateReadouts(); }
        }

        void UpdateReadouts()
        {
            bool polarity = h.arena.IsPolarity;
            var boss = h.arena.Boss;
            var whale = h.arena.Whale;
            bool nexusActive = TrafficNexus.Instance && TrafficNexus.Instance.Active;
            var nyx = h.arena.Nyx;
            bool showBoss = nyx || whale || (boss && boss.health > 0) || nexusActive;

            Show(root.Q("boss"), showBoss);
            Show(bossShieldWrap, false);
            Show(root.Q("bossAction"), nyx || nexusActive);

            // 修普诺斯港不分配任务。交通中枢的战斗信息由首领栏显示。
            bool showEncounter = !h.portHUD && !h.Prologue &&
                (nexusActive || h.InHarbour || (h.InNexus && TrafficNexus.Instance));
            bool portWave = polarity && !showBoss && PortWaveReadout();
            Show(root.Q("objCrest"), !portWave);
            Show(root.Q("encounter"), portWave || showEncounter || h.arena.mode == Arena.Mode.经典靶场);

            Show(root.Q("loadout"), polarity || h.Classic);
            Show(root.Q("condition"), polarity || h.arena.mode == Arena.Mode.恐怖 || h.arena.mode == Arena.Mode.射击);

            // Top-Center Scheme C Boxless Boss Bar (no raw HP numbers)
            if (nyx)
            {
                Write("bossTitle", nyx.Title);
                Write("bossSub", nyx.Epithet);
                Write("bossAction", nyx.Hint);
                UpdateBossTrack(nyx.GetInstanceID() + nyx.Phase, nyx.Life / nyx.每阶段核心生命);
                Show(bossShieldWrap, nyx.Shield > .001f);
                Bar("bossShieldBar", nyx.Shield);
            }
            else if (whale)
            {
                Write("bossTitle", "利维坦");
                Write("bossSub", "这片海域的支配者");
                UpdateBossTrack(whale.GetInstanceID(), whale.Life / Mathf.Max(1f, whale.CurrentPhase.核心生命));
                float shieldFrac = whale.Alive && whale.CurrentPhase.破盾所需累计反射秒数 > 0.01f
                    ? Mathf.Clamp01(whale.Shield / whale.CurrentPhase.破盾所需累计反射秒数)
                    : 0f;
                Show(bossShieldWrap, whale.Alive && !nexusActive);
                Bar("bossShieldBar", shieldFrac);
            }
            else if (boss && boss.health > 0)
            {
                if (boss.P15)
                {
                    Write("bossTitle", "查尔斯·巴贝奇");
                    Write("bossSub", boss.P15Final ? "崩坏的热炉核心" : "自动化工厂的管理者");
                }
                else
                {
                    Write("bossTitle", boss.data.名称);
                    Write("bossSub", "");
                }
                UpdateBossTrack(boss.GetInstanceID(), boss.StageHP / Mathf.Max(1f, boss.StageMax));
            }

            if (nexusActive) CrosswalkReadout(TrafficNexus.Instance, showEncounter);
            else if (showEncounter && h.InNexus)
            {
                Write("title", "行动目标 / 交通中枢");
                Write("scenario", TrafficNexus.Instance.Cleared ? "中枢已离线" : "步行进入路口中央，开始挑战");
            }
            else if (showEncounter && h.InHarbour)
            {
                Write("title", "行动目标 / 灰潮港");
                Write("scenario", "自由探索区域");
            }

            // Bottom-Left Scheme C Vitals (no polarity banner, sleek HP + delayed trail + hairline stamina)
            float maxLife = Mathf.Max(1f, h.balance.生命上限);
            float lifeFrac = Mathf.Clamp01(h.health / maxLife);
            if (lifeFrac < lastLifeFrac - 0.001f) lifeDamage.Hit(lastLifeFrac);
            else if (lifeFrac > lastLifeFrac + 0.01f) lifeDamage.Hit(lifeFrac);
            lastLifeFrac = lifeFrac;

            Write("life", Mathf.CeilToInt(h.health).ToString("0"));
            Write("lifeMax", $"/ {Mathf.CeilToInt(maxLife):0}");
            Bar("lifeBar", lifeFrac);
            Bar("lifeTrail", Mathf.Max(lifeFrac, lifeDamage.Trail(lifeFrac)));

            float energy = Mathf.Clamp01(h.stamina / Mathf.Max(1f, h.balance.体力上限));
            Bar("energyBar", energy);
            if (bars.TryGetValue("energyBar", out var eb))
                eb.style.backgroundColor = h.Tired || h.stamina < h.balance.跳跃消耗 ? EndflowerUI.WarnAmber : new Color(EndflowerUI.Ivory.r, EndflowerUI.Ivory.g, EndflowerUI.Ivory.b, 0.88f);
            Show(energyWrap, true);

            // Strictly suppress "红色力场" / "蓝色力场" / "红盾已展开"; only show critical broken shield or active sniper zoom.
            bool showBroken = polarity && h.Armed && !h.IsMarksman(h.slot) && h.Broken;
            bool lens = CampaignLens;
            bool showZoom = polarity && h.Armed && h.IsMarksman(h.slot) && (lens || h.Scope > 0);
            string alert = showZoom ? $"瞄准倍率  ×{(lens ? Studio.KV5ROptic.Power : h.Magnification):0.#}"
                : showBroken ? $"护盾过载  {h.BrokenRemaining:0.0}s"
                : "";
            Write("field", alert);
            Show(labels["field"], alert.Length > 0);

            // Bottom-Right Scheme B Weapon Silhouette, 3 Diamond Pips & Tabular Ammo (zero key hints)
            string hudWeaponName = h.WeaponName switch
            {
                "置壹算子（红）" => "置壹算子",
                "归零算子（蓝）" => "归零算子",
                _ => h.WeaponName
            };
            Write("weapon", hudWeaponName);
            if (labels.TryGetValue("weapon", out var wLbl)) wLbl.style.color = EndflowerUI.Ivory;

            // 靶场和分屏示例使用独立武器栏，无红蓝极性。
            Item? currentKind = polarity && h.Armed ? h.EquippedKind(h.slot) : null;
            string icon = h.arena.mode switch
            {
                Arena.Mode.经典靶场 => h.slot switch { 0 => "wpn_rifle", 1 => "wpn_pistol", _ => "wpn_blade" },
                Arena.Mode.射击 => h.sampleWeapon switch { 0 => "wpn_rifle", 1 => "wpn_pistol", _ => "wpn_launcher" },
                _ => currentKind.HasValue ? EndflowerUI.WeaponArtKey(currentKind.Value) : null
            };
            int available = polarity ? (h.EquippedKind(0).HasValue ? 1 : 0) |
                (h.EquippedKind(1).HasValue ? 2 : 0) | (h.EquippedKind(2).HasValue ? 4 : 0) : 0;
            if (icon != lastWeaponIcon || h.slot != lastWeaponChannel || available != lastAvailableChannels)
            {
                lastWeaponIcon = icon;
                lastWeaponChannel = h.slot;
                lastAvailableChannels = available;
                var tex = EndflowerUI.Art(icon);
                var acc = currentKind.HasValue ? EndflowerUI.WeaponAccentIcon(currentKind.Value) : null;
                weaponArt.style.backgroundImage = tex ? new StyleBackground(tex) : StyleKeyword.Null;
                weaponAccent.style.backgroundImage = acc ? new StyleBackground(acc) : StyleKeyword.Null;
                weaponAccent.style.unityBackgroundImageTintColor = EndflowerUI.PolarityAccent(h.slot);
                Show(weaponArt, tex != null);
                Show(weaponAccent, acc != null);
                Show(weaponChannels, polarity);
                weaponChannels.MarkDirtyRepaint();
            }

            if (h.Equipping)
            {
                labels["rounds"].style.fontSize = 15;
                Write("rounds", "切换中");
                Write("roundsReserve", "");
            }
            else
            {
                labels["rounds"].style.fontSize = StyleKeyword.Null;
                string rawAmmo = h.AmmoReadout;
                int slash = rawAmmo.IndexOf('/');
                if (slash > 0)
                {
                    Write("rounds", rawAmmo.Substring(0, slash).Trim());
                    Write("roundsReserve", "/ " + rawAmmo.Substring(slash + 1).Trim());
                }
                else
                {
                    Write("rounds", rawAmmo);
                    Write("roundsReserve", "");
                }
            }

            Show(root.Q("reloadTrack"), h.ReloadFraction >= 0);
            Bar("reloadBar", h.ReloadFraction);
            Show(labels["spent"], polarity && h.reportWave > 1);
            Write("spent", h.AmmoReport);

            // Hidden/debug metrics compatibility
            Write("polarity", h.WeaponName);
            Write("killTime", $"击杀 {(h.lastTTK < 0 ? "—" : h.lastTTK.ToString("0.0") + " 秒")}  秒伤 {h.Dps:0.0}");
            Write("accuracy", $"有效命中率 {Rate(h.hits, h.fired):0}%");
            Write("deflection", $"弹刀率 {Rate(h.deflected, h.fired):0}%");
            Write("blockRate", $"投射物格挡率 {Rate(h.blocks, h.incoming):0}%");

            UpdateSampleHUD(polarity);
            UpdateEnemyLabels();
        }

        void UpdateSampleHUD(bool polarity)
        {
            var mode = h.arena.mode; bool shooter = mode == Arena.Mode.射击, horror = mode == Arena.Mode.恐怖, classic = mode == Arena.Mode.经典靶场;
            var view = h.eye.rect; battle.style.left = Length.Percent(view.x * 100); battle.style.right = Length.Percent((1 - view.xMax) * 100); battle.style.top = Length.Percent((1 - view.yMax) * 100); battle.style.bottom = Length.Percent(view.y * 100);
            var counter = root.Q("bulletCounter"); Show(counter, shooter);
            if (shooter)
            {
                int n = h.SampleCapacity;
                if (counter.childCount != n) { counter.Clear(); for (int i = 0; i < n; i++) { var bullet = new VisualElement(); bullet.AddToClassList("bullet"); counter.Add(bullet); } }
                for (int i = 0; i < n; i++) counter[i].style.opacity = i < h.SampleRounds ? 1 : .21f;
            }
            Show(root.Q("sampleStrip"), shooter || horror); Show(labels["sampleScore"], shooter); if (polarity) return;
            Show(root.Q("condition"), false);
            if (classic)
            {
                Write("title", $"击倒靶标  /  {h.targetsCleared:00}"); Write("scenario", "");
                Write("weapon", new[] { "AK-47", h.Suppressed ? "USP-S" : "USP", "匕首" }[h.slot]);
                labels["rounds"].style.color = EndflowerUI.Ivory;
            }
            if (shooter || horror)
            {
                Bar("sampleMeter", shooter ? h.health / h.balance.生命上限 : h.stamina / h.balance.体力上限);
                if (horror) { float energy = h.stamina / h.balance.体力上限; root.Q("sampleStrip").style.translate = new Translate(0, energy < .18f ? Mathf.Sin(Time.time * 19) * 3 : 0); }
            }
            if (shooter) Write("sampleScore", $"{(h.arena.localMatch?.scores[0] ?? 0) + h.arena.teamKills:00}  /  {h.arena.localMatch?.scores[1] ?? 0:00}");
        }

        static float Rate(int count, int total) => total == 0 ? 0 : 100f * count / total;

        bool CampaignLens => h.CampaignFirstPerson && !h.ThirdPersonPreview && h.StudioSniper?.Optic.Visible == true;

        Vector3 CombatProjection(Vector3 point)
        {
            var v = h.eye.WorldToViewportPoint(point);
            if (!CampaignLens || v.z <= 0) return v;

            // 目镜只放大中央的圆形区域。镜外沿用场景投影，镜框遮住的目标不画悬浮血条。
            var camera = h.StudioSniper.Optic.Camera;
            float radius = .5f * Studio.KV5ROptic.Power * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f)
                / Mathf.Tan(h.eye.fieldOfView * Mathf.Deg2Rad * .5f);
            var offset = new Vector2((v.x - .5f) * h.eye.aspect, v.y - .5f);
            if (offset.sqrMagnitude > radius * radius) return v;
            var through = camera.WorldToViewportPoint(point);
            offset = new Vector2(through.x - .5f, through.y - .5f);
            if (offset.sqrMagnitude > .25f) return Vector3.back;
            return new Vector3(.5f + offset.x * 2 * radius / h.eye.aspect, .5f + offset.y * 2 * radius, through.z);
        }

        void UpdateEnemyLabels()
        {
            float range = h.balance.敌人标签显示距离;
            float rangeSq = range * range;
            int index = 0; var size = ink.contentRect.size;
            float scopeRadius = h.Scope > 0 ? Mathf.Min(size.x, size.y) * .43f : 0f;
            bool InScope(Vector3 v)
            {
                if (h.Scope <= 0) return true;
                Vector2 offset = new Vector2((v.x - .5f) * size.x, (.5f - v.y) * size.y);
                return offset.sqrMagnitude <= scopeRadius * scopeRadius;
            }
            if (h.arena.IsPolarity) foreach (var m in h.arena.Monsters)
            {
                if (!m || m.Major || !m.data || m.health <= 0 || !m.hitBar.Visible) continue;
                var pos = m.transform.position + Vector3.up * .9f; var v = CombatProjection(pos);
                if (v.z <= 0 || (pos - h.eye.transform.position).sqrMagnitude > rangeSq || v.x < .03f || v.x > .97f || v.y < .16f || v.y > .87f || !InScope(v)) continue;
                if (Physics.Linecast(h.eye.transform.position, pos, out var obstacle, -1, QueryTriggerInteraction.Ignore) && !obstacle.transform.IsChildOf(m.transform)) continue;
                HealthBar(index++, v, size, m.health / m.MaxLife, m.hitBar);
            }
            if (h.arena.IsPolarity && h.InHarbour) foreach (var car in TrafficCarMonster.All)
            {
                if (!car || car.Dead || !car.isActiveAndEnabled || !car.hitBar.Visible) continue;
                var pos = car.transform.position + Vector3.up * 2.1f; var v = h.eye.WorldToViewportPoint(pos);
                if (v.z <= 0 || (pos - h.eye.transform.position).sqrMagnitude > rangeSq || v.x < .05f || v.x > .95f || v.y < .18f || v.y > .85f || !InScope(v)) continue;
                if (Physics.Linecast(h.eye.transform.position, pos, out var obstacle, -1, QueryTriggerInteraction.Ignore) && !obstacle.transform.IsChildOf(car.transform)) continue;
                HealthBar(index++, v, size, car.生命 / Mathf.Max(1, car.最大生命), car.hitBar);
            }
            for (; index < enemies.Count; index++) Show(enemies[index], false);
        }
    }
}

namespace DarkWoods
{
    public static class ArenaNames
    {
        public static string Display(string s)
        {
            switch (s)
            {
                case "Gym_FlatGround": return "开阔平地";
                case "Boss_LamentTower_Resonance": return "叹息之塔 · 共鸣井";
                case "Boss_LamentTower": return "浮台井 · 原地图";
                case "Trial_LamentStone": return "叹息之石 · 试炼场";
                case "Boss_PillarOfLament": return "叹息之柱 · 首领关";
                default: return s;
            }
        }
    }
}
