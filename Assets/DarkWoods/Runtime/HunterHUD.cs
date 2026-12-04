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
        VisualElement root, battle, wheel, dial, bag, settings, report, ink;
        readonly Dictionary<string, Label> labels = new();
        readonly Dictionary<string, VisualElement> bars = new();
        readonly List<Label> enemies = new();
        readonly List<Stack> quick = new();
        Vector2 direction;
        int sector = -1;
        float guardAmount, nextReadout;
        bool wasBag, wasTuning;
        static readonly Color mint = new(.46f,.90f,.67f), gold = new(1,.76f,.32f), muted = new(.64f,.74f,.75f);
        static readonly string[] names = {"红弹","蓝弹","急救包","赤焰手枪","蓝弧手枪","战斗刀"};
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
            bag = root.Q("bag"); settings = root.Q("settings"); report = root.Q("report"); ink = root.Q("aim");
            ink.generateVisualContent += PaintCombat; dial.generateVisualContent += PaintWheel;
            root.Q<Button>("closeBag").clicked += () => { h.bag=false; h.Lock(true); };
            root.Q<Button>("closeSettings").clicked += () => { h.tuning=false; h.Lock(true); };
            root.Q<Button>("retry").clicked += () => SceneManager.LoadScene(gameObject.scene.path);
            foreach(var element in battle.Query<VisualElement>().ToList())element.pickingMode=PickingMode.Ignore;
            root.pickingMode=PickingMode.Ignore;document.rootVisualElement.pickingMode=PickingMode.Ignore;
            SetupPack(); SetupSettings();
            // Native font fallback covers dynamic monster names and player-created levels on Windows.
            var face = Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","PingFang SC","Noto Sans CJK SC","SimHei","Arial"}, 18);
            if(face) {runtimeFont=face;root.style.unityFontDefinition = FontDefinition.FromFont(face);}
        }
        Font runtimeFont;
        void OnDestroy(){if(runtimeFont)Destroy(runtimeFont);}
        static void Show(VisualElement e,bool on){var value=on?DisplayStyle.Flex:DisplayStyle.None;if(e.style.display.value!=value||e.style.display.keyword==StyleKeyword.Null)e.style.display=value;}
        void Write(string key,string value){var label=labels[key];if(label.text!=value)label.text=value;}
        void Bar(string key,float fraction){bars[key].style.width=Length.Percent(100*Mathf.Clamp01(fraction));}
        public void BeginWheel()
        {
            quick.Clear();
            quick.AddRange(h.pack.items.Where(s=>h.pack.Tactical(s)&&s.kind==Item.急救包).OrderBy(s=>s.cell));
            sector=-1;direction=Vector2.zero;h.selectedKit=null;
            foreach(var old in dial.Query<Label>(className:"kit-caption").ToList())old.RemoveFromHierarchy();
            for(int i=0;i<quick.Count && quick.Count<=12;i++){
                var v=WheelPoint(i*Mathf.PI*2/Sectors,147);
                var label=new Label("急救包");label.AddToClassList("kit-caption");label.AddToClassList("center");label.style.position=Position.Absolute;label.style.width=72;label.style.left=212+v.x-36;label.style.top=212+v.y+13;dial.Add(label);
            }
        }
        int Sectors=>Mathf.Max(8,quick.Count);
        public void TrackWheel(Vector2 delta)
        {
            direction=Vector2.ClampMagnitude(direction+new Vector2(delta.x,-delta.y),85);
            float angle=Mathf.Repeat(Mathf.Atan2(direction.x,-direction.y),Mathf.PI*2);
            sector=direction.sqrMagnitude<18*18?-1:Mathf.FloorToInt(angle*Sectors/(Mathf.PI*2)+.5f)%Sectors;
            h.selectedKit=sector>=0 && sector<quick.Count?quick[sector]:null;
        }
        void LateUpdate()
        {
            if(root==null||!h.arena||h.pack==null)return;
            bool ended=h.health<=0||h.arena.finished&&h.arena.显示结算;
            Show(bag,h.bag&&!ended);Show(settings,h.tuning&&!ended);Show(wheel,h.wheel&&!ended);
            bool visible=true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
visible=!(h.dev && (h.dev.HideHud||h.dev.Popup));
#endif
Show(report,ended && visible);Show(battle,visible && !h.bag&&!h.tuning&&!h.wheel);
            if(ended){Write("result",h.health<=0?"训练失败":"战斗完成");Write("reportNumbers",$"红弹消耗 {h.spent[0]}　 蓝弹消耗 {h.spent[1]}　 护盾吸收 {h.blocks} 次");}
            if(h.bag&&!wasBag){packNotice="";RefreshPack();}
            if(h.tuning&&!wasTuning)BuildOptions();
            if(!h.bag && wasBag)EndDrag();
            wasBag=h.bag;wasTuning=h.tuning;
            if(h.wheel){
                Write("wheelTitle",h.selectedKit!=null?"急救包":"道具轮盘");
                Write("wheelHint",quick.Count==0?"装备区没有道具":h.selectedKit!=null?"松开 Tab 使用":"移动鼠标选择");
                dial.MarkDirtyRepaint();return;
            }
            if(h.bag||h.tuning)return;
            guardAmount=Mathf.MoveTowards(guardAmount,h.guard?1:0,Time.deltaTime*8);
            ink.MarkDirtyRepaint();
            if(Time.unscaledTime>=nextReadout) { nextReadout=Time.unscaledTime+.075f; UpdateReadouts(); }
        }
        void UpdateReadouts()
        {
            bool polarity=h.arena.IsPolarity;
            var boss=h.arena.Boss;
            var color=Color.Lerp(Effects.Polar(h.slot),Color.white,.19f);
            Show(root.Q("boss"),boss&&boss.health>0);Show(root.Q("identity"),polarity);Show(root.Q("metrics"),polarity);
            Show(root.Q("loadout"),polarity||h.Classic);Show(root.Q("condition"),polarity||h.arena.mode==Arena.Mode.恐怖||h.arena.mode==Arena.Mode.射击);
            if(boss){Write("bossTitle",$"{boss.data.名称}　／　阶段 {boss.PhaseIndex+1}　　{boss.health:0} / {boss.MaxLife:0}");Bar("bossLife",boss.health/boss.MaxLife);Write("bossCue",string.IsNullOrEmpty(boss.cue)&&boss.data.种类==Family.叹息之塔?"金色单箭绕塔，青色双箭换层　／　闪烁的台边表示危险高度":boss.cue??"");}
            Write("title",polarity?("黑暗森林　／　"+(boss?"首领战":"极性训练")):ArenaNames.Display(gameObject.scene.name));
            string mode=h.arena.刷怪模式==2?"静止木桩":h.arena.刷怪模式==1?"无限补怪":$"第 {h.arena.wave:00} 波";
            Write("scenario",polarity?$"{(boss?"首领挑战":mode)}　／　击倒 {h.kills:00}":h.arena.mode==Arena.Mode.射击?$"蓝队 {h.arena.localMatch?.scores[1]??0}　红队 {(h.arena.localMatch?.scores[0]??0)+h.arena.teamKills}":h.arena.mode==Arena.Mode.恐怖?"体力耗尽后须恢复":"移动与交互");
            root.Q("encounter").style.borderLeftColor=color;
            Write("polarity",new[]{"△　红极性　／　手枪","○　蓝极性　／　手枪","◇　战斗刀　／　无极性"}[h.slot]);labels["polarity"].style.color=color;
            Write("shieldHint",h.slot==2?"右键中立战术力场":"按住右键展开能量盾");
            Write("killTime",$"击杀 {(h.lastTTK<0?"—":h.lastTTK.ToString("0.0")+" 秒")}　秒伤 {h.Dps:0.0}");
            Write("accuracy",$"有效命中率 {Rate(h.hits,h.fired):0}%");Write("deflection",$"弹刀率 {Rate(h.deflected,h.fired):0}%");Write("blockRate",$"投射物格挡率 {Rate(h.blocks,h.incoming):0}%");
            float energy=h.stamina/Mathf.Max(1,h.balance.体力上限);
            Write("energy",$"体力　{(h.Tired?"疲劳":h.stamina<h.balance.跳跃消耗?"不足以起跳":"")}　{energy:0%}");Bar("energyBar",energy);bars["energyBar"].style.backgroundColor=h.Tired||h.stamina<h.balance.跳跃消耗?gold:mint;
            Write("life",$"生命　{Mathf.CeilToInt(h.health):000}");Bar("lifeBar",h.health/h.balance.生命上限);
            Write("field",!polarity?"":h.Broken?"护盾瘫痪":h.guard?"护盾已展开":new[]{"红色高能护盾","蓝色高能护盾","中立战术力场"}[h.slot]);
            Write("weapon",h.WeaponName);Write("rounds",h.Equipping?"切换装备中":h.slot==2&&!h.Classic?"左键近身挥刀":h.AmmoReadout);
            Show(root.Q("reloadTrack"),h.ReloadFraction>=0);Bar("reloadBar",h.ReloadFraction);
            Show(labels["spent"],polarity);Write("spent",h.AmmoReport);
            Write("bindings",polarity?"1 红枪　2 蓝枪　3 刀　右键护罩　R 换弹　B 背包":h.arena.mode==Arena.Mode.经典靶场?"1 AK　2 USP　3 M9　R 换弹":h.arena.mode==Arena.Mode.射击?"左键开火　R 换弹　E 拾取":"WASD 移动　Shift 奔跑");
            Write("shortcuts",polarity?"按住 Tab 道具轮盘　 I 调优　 P 重新挑战":"I 设置　 P 重新挑战");
            Write("outcome",Time.time-h.feedbackTime<.62f?h.feedback:"");labels["outcome"].style.color=h.feedbackColor;
            var prop=h.arena.Nearby(h);
            Write("nearby",prop?prop.Prompt:"");Write("notice",h.Healing?$"正在急救　{h.HealFraction:0%}":Time.time<h.messageEnd?h.message:"");
            Show(root.Q("healTrack"),h.Healing);Bar("healBar",h.HealFraction);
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
            Show(root.Q("encounter"),classic);Show(root.Q("condition"),false);Show(root.Q("hints"),classic);
            if(classic){
                Write("title",$"击倒靶标　／　{h.targetsCleared:00}");Write("scenario","");
                Write("weapon",new[]{"AK-47",h.Suppressed?"USP-S":"USP","M9 BAYONET"}[h.slot]);
                labels["rounds"].style.color=gold;Write("bindings","1　AK-47　　 2　USP-S　　 3　M9");
                Write("shortcuts",h.slot==2?"左键挥刀　右键刺击　F 检视":h.slot==1?"左键开火　右键消音器　R 换弹　F 检视":"左键开火　R 换弹　F 检视");
            }
            if(shooter||horror){Bar("sampleMeter",shooter?h.health/h.balance.生命上限:h.stamina/h.balance.体力上限);
                if(horror){float energy=h.stamina/h.balance.体力上限;root.Q("sampleStrip").style.translate=new Translate(0,energy<.18f?Mathf.Sin(Time.time*19)*3:0);}}
            if(shooter)Write("sampleScore",$"{(h.arena.localMatch?.scores[0]??0)+h.arena.teamKills:00}　／　{h.arena.localMatch?.scores[1]??0:00}");
        }
        static float Rate(int count,int total)=>total==0?0:100f*count/total;
        void UpdateEnemyLabels()
        {
            int index=0;var size=ink.contentRect.size;
            if(h.arena.IsPolarity)foreach(var m in h.arena.Monsters){
                if(!m||m.Major||!m.data||m.health<=0)continue;
                var pos=m.transform.position+Vector3.up*.9f;var v=h.eye.WorldToViewportPoint(pos);
                if(v.z<=0||v.z>65||v.x<.03f||v.x>.97f||v.y<.16f||v.y>.87f)continue;
                if(Physics.Linecast(h.eye.transform.position,pos,out var obstacle,-1,QueryTriggerInteraction.Ignore)&&!obstacle.transform.IsChildOf(m.transform))continue;
                if(index>=enemies.Count){var e=new Label();e.AddToClassList("enemy");e.pickingMode=PickingMode.Ignore;battle.Add(e);enemies.Add(e);}
                var label=enemies[index++];Show(label,true);label.text=(m.polarity==0?"△ ":m.polarity==1?"○ ":"◇ ")+m.data.名称+"　"+Mathf.CeilToInt(100*m.health/m.MaxLife)+"%"+(m.Signal==""?"":"\n"+m.Signal);
                label.style.color=Effects.Polar(m.Signal=="中间态 · 免疫"?2:m.polarity);label.style.left=v.x*size.x-72;label.style.top=(1-v.y)*size.y-22;
            }
            for(;index<enemies.Count;index++)Show(enemies[index],false);
        }
    }
}

namespace DarkWoods {
    public static class ArenaNames{
        public static string Display(string s){switch(s){case "Gym_FlatGround":return "开阔平地";case "Gym_Columns":return "立柱掩体";case "Gym_Verticality":return "垂直高台";case "Boss_LamentTower_Resonance":return "叹息之塔 · 共鸣井";case "Boss_LamentTower":return "浮台井 · 原地图";case "Trial_LamentStone":return "叹息之石 · 试炼场";case "Boss_PillarOfLament":return "叹息之柱 · 首领关";case "Boss_QueenBee":return "蜂王 · 育巢室";case "Lvl_ClassicRange":return "经典靶场";case "Lvl_PolarityWhitebox":return "极性白盒";case "Lvl_FirstPerson":return "第一人称";case "Lvl_Horror":return "恐怖场景";case "Lvl_Shooter":return "射击场景";default:return s;}}
    }
}

