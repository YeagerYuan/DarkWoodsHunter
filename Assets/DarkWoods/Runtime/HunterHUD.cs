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
        readonly Dictionary<string, Label> labels = new();
        readonly Dictionary<string, VisualElement> bars = new();
        readonly List<VisualElement> enemies = new();
        readonly List<Stack> quick = new();
        Vector2 direction;
        int sector = -1;
        float guardAmount, nextReadout;
        bool wasBag, wasTuning;
        static readonly Color mint = new(.46f,.90f,.67f), gold = new(1,.76f,.32f), muted = new(.64f,.74f,.75f);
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
            foreach (var bar in root.Query(className:"bar").ToList()) bars[bar.name] = bar;
            battle = root.Q("battle"); wheel = root.Q("wheel"); dial = root.Q("dial");
            bag = root.Q("bag"); settings = root.Q("settings"); ink = root.Q("aim");
            ink.generateVisualContent += PaintCombat; dial.generateVisualContent += PaintWheel;
            var closeBagBtn = root.Q<Button>("closeBag");
            closeBagBtn.focusable = false;
            closeBagBtn.clicked += () => { h.bag=false; h.Lock(true); ClearFocus(); };
            var closeSettingsBtn = root.Q<Button>("closeSettings");
            closeSettingsBtn.focusable = false;
            closeSettingsBtn.clicked += () => { h.tuning=false; ClearFocus(); };
            foreach (var btnName in new[] { "archive", "traces", "hitboxes", "resetLab" })
            {
                var btn = root.Q<Button>(btnName);
                if (btn != null) btn.focusable = false;
            }
            foreach(var element in battle.Query<VisualElement>().ToList())element.pickingMode=PickingMode.Ignore;
            root.pickingMode=PickingMode.Ignore;document.rootVisualElement.pickingMode=PickingMode.Ignore;
            SetupPack(); SetupSettings(); SetupArchive();
            root.style.unityFontDefinition = FontDefinition.FromFont(UiFont);
            if(h.Prologue || gameObject.scene.name is "修普诺斯港" or "修普诺斯港（原版）")SetupPlayerMenu();
            if (h.InStudio) SetupStudioHUD();
        }

        internal static Font UiFont => Resources.Load<Font>("DarkWoodsUI/NotoSansCJKsc-Regular");

        static void Show(VisualElement e,bool on){var value=on?DisplayStyle.Flex:DisplayStyle.None;if(e.style.display.value!=value||e.style.display.keyword==StyleKeyword.Null)e.style.display=value;}
        void Write(string key,string value){var label=labels[key];if(label.text!=value)label.text=value;}
        void Bar(string key,float fraction){bars[key].style.width=Length.Percent(100*Mathf.Clamp01(fraction));}
        public void BeginWheel()
        {
            quick.Clear();
            quick.AddRange(h.pack.items.Where(s=>h.pack.Tactical(s)&&s.kind==Item.急救包).OrderBy(s=>s.cell));
            sector = quick.Count > 0 ? 0 : -1;
            direction = Vector2.zero;
            h.selectedKit = quick.Count > 0 ? quick[0] : null;
            foreach(var old in dial.Query<Label>(className:"kit-caption").ToList())old.RemoveFromHierarchy();
            for(int i=0;i<quick.Count && quick.Count<=12;i++){
                var v=WheelPoint(i*Mathf.PI*2/Sectors,147);
                var label=new Label("急救包");label.AddToClassList("kit-caption");label.AddToClassList("center");label.style.position=Position.Absolute;label.style.width=72;label.style.left=212+v.x-36;label.style.top=212+v.y+13;dial.Add(label);
            }
        }
        int Sectors=>Mathf.Max(8,quick.Count);
        public void TrackWheel(Vector2 delta)
        {
            if(quick.Count==0){sector=-1;h.selectedKit=null;return;}
            direction=Vector2.ClampMagnitude(direction+new Vector2(delta.x,-delta.y),85);
            if(direction.sqrMagnitude<18*18)
            {
                sector=0; h.selectedKit=quick[0];
                return;
            }
            float angle=Mathf.Repeat(Mathf.Atan2(direction.x,-direction.y),Mathf.PI*2);
            float step=Mathf.PI*2/Sectors;
            int raw=Mathf.FloorToInt(angle/step+.5f)%Sectors;
            if(raw<quick.Count) sector=raw;
            else if(quick.Count==1) sector=0;
            else sector=angle<(quick.Count-1+Sectors)*.5f*step ? quick.Count-1 : 0;
            h.selectedKit = quick[sector];
        }
        void LateUpdate()
        {
            // 回复期间仍允许玩家单独打开暂停菜单或调试面板。
            if(replyScore)replyScore.AllowDuringReply(!MenuOpen && !h.tuning);
            if(root==null||!h.arena||h.pack==null||MenuOpen)return;
            if(h.tuning){
                if(!wasTuning){
                    Show(battle,false);Show(bag,false);Show(wheel,false);
                    if(wasBag){EndDrag();wasBag=false;}
                    settings.BringToFront();Show(settings,true);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    if(modal || CanSkipDialogue)tab=5;
                    if(tab==5)root.Q<ScrollView>("options").scrollOffset=Vector2.zero;
#endif
                    if (studioHud != null)
                    {
                        Show(studioHud, false);
                        OpenStudioTools();
                    }
                    else BuildOptions();
                    wasTuning=true;
                }
                return;
            }
            if(!h.tuning && wasTuning){CloseSettingsPopups();wasTuning=false;}
            bool storyModal=StoryTick();
            bool hidden=h.Frozen || h.wheel;
            if(h.portHUD)PortTick(hidden);
            TickBossSpeech(hidden);
            sonny?.Tick(hidden);
            if(h.FurnaceCamera || h.Reconstructing){Show(battle,false);Show(wheel,false);return;}
            if(storyModal)return;
            if(DriveUi())return;
            CrosswalkDisplay();
            UpdateSearch();
            Show(bag,h.bag);Show(settings,h.tuning);Show(wheel,h.wheel);
            bool visible=true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            visible=!(h.dev && (h.dev.HideHud||h.dev.Popup));
#endif
            if (studioHud != null) UpdateStudioHUD(visible);
            else Show(battle,visible && !h.bag&&!h.tuning&&!h.wheel&&!h.map);
            if(h.bag&&!wasBag){packNotice="";RefreshPack();}
            if(!h.bag && wasBag){lastClicked=null;EndDrag();ClearFocus();}
            wasBag=h.bag;wasTuning=h.tuning;
            if(h.wheel){
                Write("wheelTitle",h.selectedKit!=null?"急救包":"道具轮盘");
                string emptyHint = h.pack.CountStorage(Item.急救包) > 0
                    ? "装备区无急救包 — 按 B 从背包仓储拖入装备区"
                    : "背包内暂无急救包";
                Write("wheelHint",quick.Count==0?emptyHint:h.selectedKit!=null?"松开 Tab 使用":"移动鼠标选择");
                dial.MarkDirtyRepaint();return;
            }
            if(h.bag||h.tuning||h.map||studioHud!=null)return;
            guardAmount=Mathf.MoveTowards(guardAmount,h.guard?1:0,Time.deltaTime*8);
            ink.MarkDirtyRepaint();
            string heli=SonnySignals.HelicopterPrompt(h);
            var terminal=MemoryTerminal.Nearby(h);
            PassageDoor door = null;
            ColorGate signalDoor = null;
            ArenaObject aimedLoot = null;
            if(heli.Length==0 && !terminal) h.InteractionTargets(out door,out signalDoor,out aimedLoot,h.arena.IsPolarity || h.Classic);
            if(heli.Length>0)
                InteractionTag(SonnySignals.BoardingPoint.position+Vector3.up*1.45f,heli.StartsWith("[F]")?"登上直升机":"", "F");
            else if(terminal)
                InteractionTag(terminal.屏幕?terminal.屏幕.bounds.center:terminal.transform.position+Vector3.up*1.25f,"上传记忆体","F");
            else if(signalDoor)
                InteractionTag(signalDoor.TokenAnchor,signalDoor.信物门禁.Prompt(h),"F");
            else if(door && !door.Locked)
                InteractionTag(door.PromptAnchor,door.Prompt.Replace("[F]","").TrimStart('F',' '),"F");
            else if(aimedLoot)
                InteractionTag(aimedLoot.Focus,aimedLoot.类型==Role.弹药桌?"搜索补给台":aimedLoot.ActionText,h.PickupBinding);
            else if(lootTag!=null)Show(lootTag,false);
            if(Time.unscaledTime>=nextReadout) { nextReadout=Time.unscaledTime+.075f; UpdateReadouts(); }
        }
        void UpdateReadouts()
        {
            bool polarity=h.arena.IsPolarity;
            var boss=h.arena.Boss;
            var color=Color.Lerp(Effects.Polar(h.slot),Color.white,.19f);
            var whale=h.arena.Whale;
            Show(root.Q("boss"),whale || (boss&&boss.health>0));Show(root.Q("identity"),false);Show(root.Q("metrics"),false);
            bool nexusActive = TrafficNexus.Instance && TrafficNexus.Instance.Active;
            if(polarity){
                Show(root.Q("encounter"), nexusActive);
                Show(labels["energy"].parent, h.guard || h.JumpBoosted || h.stamina < h.balance.体力上限 - .1f);
            }
            Show(root.Q("loadout"),polarity||h.Classic);Show(root.Q("condition"),polarity||h.arena.mode==Arena.Mode.恐怖||h.arena.mode==Arena.Mode.射击);
            if(whale){
                Write("bossTitle",whale.Alive ? $"利维坦　{(whale.配置.Count>1?whale.CurrentPhase.阶段名+"　":"")}{whale.Life:0} / {whale.CurrentPhase.核心生命:0}　护盾 {whale.Shield/whale.CurrentPhase.破盾所需累计反射秒数:P0}" : "利维坦　已击破");
                Bar("bossLife",whale.Life/whale.CurrentPhase.核心生命);
            }
            else if(boss)
            {
                Write("bossTitle",boss.P15
                    ? (boss.P15Final ? "查尔斯·巴贝奇——崩坏的热炉核心" : "查尔斯·巴贝奇——自动化工厂的管理者")
                    : $"{boss.data.名称}　／　{boss.StageTitle}　　{boss.StageHP:0} / {boss.StageMax:0}");
                Bar("bossLife",boss.StageHP/boss.StageMax);
            }
            Write("title",polarity?("黑暗森林　／　"+(boss || whale?"首领战":"极性训练")):ArenaNames.Display(gameObject.scene.name));
            string mode=h.arena.刷怪模式==2?"静止木桩":h.arena.刷怪模式==1?"无限补怪":$"第 {h.arena.wave:00} 波";
            Write("scenario",polarity?$"{(boss || whale?"首领挑战":mode)}　／　击倒 {h.kills:00}":h.arena.mode==Arena.Mode.射击?$"蓝队 {h.arena.localMatch?.scores[1]??0}　红队 {(h.arena.localMatch?.scores[0]??0)+h.arena.teamKills}":h.arena.mode==Arena.Mode.恐怖?"体力耗尽后须恢复":"移动与交互");
            if(TrafficNexus.Instance && TrafficNexus.Instance.Active)CrosswalkReadout(TrafficNexus.Instance);
            else if(h.InNexus && TrafficNexus.Instance){
                Write("title","交通中枢　／　中心大道");
                Write("scenario",h.portHUD?"":TrafficNexus.Instance.Cleared?"中枢已离线　／　P 重新挑战":"步行进入路口中央，开始挑战");
            }
            else if(h.InHarbour){
                Write("title","灰潮港　／　自由探索");
                Write("scenario","M 打开地图");
            }
            root.Q("encounter").style.borderLeftColor=color;
            Write("polarity",h.WeaponName);labels["polarity"].style.color=color;
            Write("killTime",$"击杀 {(h.lastTTK<0?"—":h.lastTTK.ToString("0.0")+" 秒")}　秒伤 {h.Dps:0.0}");
            Write("accuracy",$"有效命中率 {Rate(h.hits,h.fired):0}%");Write("deflection",$"弹刀率 {Rate(h.deflected,h.fired):0}%");Write("blockRate",$"投射物格挡率 {Rate(h.blocks,h.incoming):0}%");
            float energy=h.stamina/Mathf.Max(1,h.balance.体力上限);
            Write("energy",$"体力　{(h.Tired?"疲劳":h.stamina<h.balance.跳跃消耗?"不足以起跳":h.JumpBoosted?$"跃升 ×{FieldGear.Current.跳高倍率:0.##}":"")}　{energy:0%}");Bar("energyBar",energy);bars["energyBar"].style.backgroundColor=h.Tired||h.stamina<h.balance.跳跃消耗?gold:mint;
            Write("life",$"生命　{Mathf.CeilToInt(h.health):000}");Bar("lifeBar",h.health/h.balance.生命上限);
            bool showBroken = polarity && h.Armed && !h.IsMarksman(h.slot) && h.Broken;
            Write("field", !polarity || !h.Armed ? ""
                : h.IsMarksman(h.slot) ? $"瞄准倍率   ×{h.Magnification:0.#}"
                : h.Broken ? (h.slot < 2 ? $"{(h.slot == 0 ? "红" : "蓝")}盾瘫痪　{h.BrokenRemaining:0.0}s" : $"护盾瘫痪　{h.BrokenRemaining:0.0}s")
                : h.guard ? $"{(h.slot == 0 ? "红" : "蓝")}盾已展开"
                : h.slot == 2 ? "" : h.slot == 0 ? "红色力场" : "蓝色力场");
            labels["field"].style.color = showBroken ? new Color(1f, .52f, .24f) : StyleKeyword.Null;
            Write("weapon",h.WeaponName);labels["weapon"].style.color=h.slot==2?mint:color;
            labels["rounds"].style.fontSize = h.Equipping ? 17 : StyleKeyword.Null;
            Write("rounds",h.Equipping?"切换装备中":h.AmmoReadout);
            Show(root.Q("reloadTrack"),h.ReloadFraction>=0);Bar("reloadBar",h.ReloadFraction);
            Show(labels["spent"],polarity && h.reportWave>1);Write("spent",h.AmmoReport);
            UpdateSampleHUD(polarity);
            UpdateEnemyLabels();
        }
        void UpdateSampleHUD(bool polarity){
            var mode=h.arena.mode;bool shooter=mode==Arena.Mode.射击,horror=mode==Arena.Mode.恐怖,classic=mode==Arena.Mode.经典靶场;
            var view=h.eye.rect;battle.style.left=Length.Percent(view.x*100);battle.style.right=Length.Percent((1-view.xMax)*100);battle.style.top=Length.Percent((1-view.yMax)*100);battle.style.bottom=Length.Percent(view.y*100);
            var counter=root.Q("bulletCounter");Show(counter,shooter);
            if(shooter){int n=h.SampleCapacity;if(counter.childCount!=n){counter.Clear();for(int i=0;i<n;i++){var bullet=new VisualElement();bullet.AddToClassList("bullet");counter.Add(bullet);}}
                for(int i=0;i<n;i++)counter[i].style.opacity=i<h.SampleRounds?1:.21f;}
            Show(root.Q("sampleStrip"),shooter||horror);Show(labels["sampleScore"],shooter);if(polarity)return;
            Show(root.Q("encounter"),classic);Show(root.Q("condition"),false);
            if(classic){
                Write("title",$"击倒靶标　／　{h.targetsCleared:00}");Write("scenario","");
                Write("weapon",new[]{"AK-47",h.Suppressed?"USP-S":"USP","匕首"}[h.slot]);
                labels["rounds"].style.color=gold;
            }
            if(shooter||horror){Bar("sampleMeter",shooter?h.health/h.balance.生命上限:h.stamina/h.balance.体力上限);
                if(horror){float energy=h.stamina/h.balance.体力上限;root.Q("sampleStrip").style.translate=new Translate(0,energy<.18f?Mathf.Sin(Time.time*19)*3:0);}}
            if(shooter)Write("sampleScore",$"{(h.arena.localMatch?.scores[0]??0)+h.arena.teamKills:00}　／　{h.arena.localMatch?.scores[1]??0:00}");
        }
        static float Rate(int count,int total)=>total==0?0:100f*count/total;
        void UpdateEnemyLabels()
        {
            float range=h.balance.敌人标签显示距离;
            float rangeSq=range*range;
            int index=0;var size=ink.contentRect.size;
            float scopeRadius = h.Scope > 0 ? Mathf.Min(size.x, size.y) * .43f : 0f;
            bool InScope(Vector3 v)
            {
                if (h.Scope <= 0) return true;
                Vector2 offset = new Vector2((v.x - .5f) * size.x, (.5f - v.y) * size.y);
                return offset.sqrMagnitude <= scopeRadius * scopeRadius;
            }
            if(h.arena.IsPolarity)foreach(var m in h.arena.Monsters){
                if(!m||m.Major||!m.data||m.health<=0||!m.hitBar.Visible)continue;
                var pos=m.transform.position+Vector3.up*.9f;var v=h.eye.WorldToViewportPoint(pos);
                if(v.z<=0||(pos-h.eye.transform.position).sqrMagnitude>rangeSq||v.x<.03f||v.x>.97f||v.y<.16f||v.y>.87f||!InScope(v))continue;
                if(Physics.Linecast(h.eye.transform.position,pos,out var obstacle,-1,QueryTriggerInteraction.Ignore)&&!obstacle.transform.IsChildOf(m.transform))continue;
                HealthBar(index++,v,size,m.health/m.MaxLife,m.hitBar);
            }
            if(h.arena.IsPolarity && h.InHarbour)foreach(var car in TrafficCarMonster.All){
                if(!car||car.Dead||!car.isActiveAndEnabled||!car.hitBar.Visible)continue;
                var pos=car.transform.position+Vector3.up*2.1f;var v=h.eye.WorldToViewportPoint(pos);
                if(v.z<=0||(pos-h.eye.transform.position).sqrMagnitude>rangeSq||v.x<.05f||v.x>.95f||v.y<.18f||v.y>.85f||!InScope(v))continue;
                if(Physics.Linecast(h.eye.transform.position,pos,out var obstacle,-1,QueryTriggerInteraction.Ignore)&&!obstacle.transform.IsChildOf(car.transform))continue;
                HealthBar(index++,v,size,car.生命/Mathf.Max(1,car.最大生命),car.hitBar);
            }
            for(;index<enemies.Count;index++)Show(enemies[index],false);
        }
    }
}

namespace DarkWoods {
    public static class ArenaNames{
        public static string Display(string s){switch(s){case "Gym_FlatGround":return "开阔平地";case "Boss_LamentTower_Resonance":return "叹息之塔 · 共鸣井";case "Boss_LamentTower":return "浮台井 · 原地图";case "Trial_LamentStone":return "叹息之石 · 试炼场";case "Boss_PillarOfLament":return "叹息之柱 · 首领关";default:return s;}}
    }
}
