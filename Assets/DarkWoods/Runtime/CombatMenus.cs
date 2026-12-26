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
        int dragPointer=-1;
        int dragStartCell=-1;
        LootContainer shownBox;
        int shownCells=-1;
        sealed class PackCell
        {
            public FieldPack owner;
            public int cell;
        }

        void SetupPack()
        {
            dragLabel=labels["drag"];dragLabel.pickingMode=PickingMode.Ignore;Show(dragLabel,false);
            bag.RegisterCallback<PointerMoveEvent>(evt=>{
                if(dragging==null)return;
                var at=bag.WorldToLocal(evt.position);
                dragLabel.style.left=at.x+12;dragLabel.style.top=at.y+10;
            });
            bag.RegisterCallback<PointerUpEvent>(evt=>{
                if(dragging==null || evt.button!=0)return;
                var element=bag.panel.Pick(evt.position);
                while(element!=null && !(element.userData is PackCell))element=element.parent;
                var target=element?.userData as PackCell;
                if(target==null || (target.owner==dragOwner && (target.cell==dragStartCell || target.cell==dragging.cell))){if(target==null)lastClicked=null;EndDrag();return;}
                int limit=target.owner==h.pack?int.MaxValue:(h.Searching?h.Searching.Revealed:0);
                bool moved;
                if(target.owner==dragOwner)
                {
                    var probe=new Stack{kind=dragging.kind,vertical=dragging.vertical,cell=target.cell};
                    moved=(target.owner==h.pack || target.owner.Visible(probe,limit)) && target.owner.Move(dragging,target.cell);
                }
                else moved=dragOwner.Transfer(dragging,target.owner,target.cell,limit);
                packNotice=moved?"已移动":"空间不足、尚未搜索或槽位不符";
                lastClicked=null;EndDrag();RefreshPack();
            });
            bag.RegisterCallback<PointerCaptureOutEvent>(evt=>{if(evt.pointerId==dragPointer)EndDrag();});
        }
        void EndDrag()
        {
            int id=dragPointer;dragPointer=-1;dragStartCell=-1;dragging=null;dragOwner=null;
            if(id>=0 && bag.HasPointerCapture(id))bag.ReleasePointer(id);
            if(dragLabel!=null)Show(dragLabel,false);
        }
        void UpdateSearch()
        {
            if(!h.bag || !h.Searching){shownBox=null;shownCells=-1;return;}
            var box=h.Searching;
            box.SearchFor(Time.deltaTime);
            if(dragging==null && (shownBox!=box || shownCells!=box.Revealed))
            {
                shownBox=box;shownCells=box.Revealed;RefreshPack();
            }
        }
        void RefreshPack()
        {
            var grids=root.Q("grids");grids.Clear();h.SyncGuns();
            var left=new VisualElement();left.style.flexDirection=FlexDirection.Row;grids.Add(left);
            PackGrid(left,"01    /    武器",h.pack,h.pack.GearStart,1,7,true);
            PackGrid(left,"02    /    装备区",h.pack,0,h.pack.tactical.x,h.pack.tactical.y,false);
            PackGrid(left,"03    /    背包仓储",h.pack,h.pack.StorageStart,h.pack.storage.x,h.pack.storage.y,false);
            if(h.Searching)
            {
                var box=h.Searching;var inv=box.Inventory;
                string caption=box.Revealed==inv.GearStart?"容器 · 搜索完毕":$"搜索中　{box.Revealed}/{inv.GearStart}";
                PackGrid(grids,caption,inv,0,inv.storage.x,inv.storage.y,false);
            }
            string Stock(int i){
                var kind=(Item)i;int stored=h.pack.items.Where(s=>s.kind==kind&&s.cell>=h.pack.StorageStart&&s.cell<h.pack.GearStart).Sum(s=>s.count);
                return $"{h.magazine[i]} / {h.pack.Count(kind)} / {stored}";
            }
            Write("stock",$"弹匣 / 装备区备弹 / 背包备弹　　 红　{Stock(0)}　　 蓝　{Stock(1)}");
            Write("packNotice",packNotice??"");
        }

        void PackGrid(VisualElement parent,string title,FieldPack owner,int start,int width,int height,bool gear)
        {
            var col=new VisualElement();col.AddToClassList("column");col.Add(new Label(title));parent.Add(col);
            bool chest=owner!=h.pack;
            int revealed=chest?h.Searching.Revealed:int.MaxValue;
            for(int y=0;y<height;y++)
            {
                var row=new VisualElement();row.AddToClassList("row");col.Add(row);
                for(int x=0;x<width;x++)
                {
                    int n=gear?start+new[]{0,3,5,1,4,6,2}[y]:start+y*width+x;var stack=owner.At(n);
                    bool hidden=chest && (n>=revealed || (stack!=null && !owner.Visible(stack,revealed)));
                    string caption=hidden?(n==revealed?"搜索…":"·"):stack==null?(gear?(y<3?"红色枪位":y<6?"蓝色枪位":"刀位"):""):stack.cell!=n?"▪":stack.kind.Label()+((int)stack.kind<2?" ×"+stack.count:"");
                    var cell=new Label(caption);cell.AddToClassList("cell");if(gear)cell.AddToClassList("equipped");
                    float cellW=gear?158:Mathf.Min(59,(chest?192f:h.Searching?456f:505f)/width);
                    float hMax=Mathf.Clamp(root.layout.height-295f,245,410);
                    float cellH=gear?hMax/7-2:Mathf.Min(52,hMax/height-2);
                    cell.style.width=cellW;
                    cell.style.height=cellH;
                    if(!gear && stack!=null)
                    {
                        cell.style.fontSize=cellW<34?8:(caption.Length>=7 && (cellW<52 || cellH<36))?9:11;
                        cell.tooltip=caption;
                    }
                    if(gear)
                    {
                        cell.style.borderLeftWidth=4;
                        cell.style.borderLeftColor=y==6?mint:Effects.Polar(y<3?0:1);
                        if(stack!=null && stack==owner.Equipped(stack.kind.Slot()))cell.text="◆   "+caption;
                    }
                    row.Add(cell);
                    if(hidden){cell.style.opacity=.5f;continue;}
                    if(stack!=null && TokenAccess.Kind(stack.kind)!=BossTokens.无)
                    {
                        cell.text=TokenAccess.Kind(stack.kind).ToString();
                        cell.tooltip=stack.kind.Label()+" · 靠近门按 F 提交，装备区和仓储均可使用";
                        cell.style.color=mint;
                    }
                    if(stack?.kind==Item.无限弹药装置)
                    {
                        cell.tooltip="装备区生效 · 无限备弹，仍需换弹";
                        if(!chest && h.pack.Tactical(stack))cell.style.color=mint;
                    }
                    if(stack!=null && stack.kind==Item.跳跃型装置)
                    {
                        cell.tooltip=$"放在装备区，跳高 ×{FieldGear.Current.跳高倍率:0.##}，无需消耗";
                        if(!chest && h.pack.Tactical(stack))cell.style.color=mint;
                    }
                    cell.userData=new PackCell{owner=owner,cell=n};
                    if(stack==null)continue;
                    cell.style.borderBottomColor=stack.kind==Item.红弹||stack.kind.Slot()==0?Effects.Polar(0):stack.kind==Item.蓝弹||stack.kind.Slot()==1?Effects.Polar(1):mint;
                    cell.RegisterCallback<PointerDownEvent>(evt=>{
                        if(evt.button==1)
                        {
                            var rotated=new Stack{kind=stack.kind,cell=stack.cell,vertical=!stack.vertical};
                            packNotice=(!chest || owner.Visible(rotated,revealed)) && owner.Rotate(stack)?"已旋转":"无法旋转";
                            lastClicked=null;RefreshPack();return;
                        }
                        if(evt.button!=0)return;
                        if(lastClicked==stack && Time.unscaledTime-lastClickTime<.35f)
                        {
                            bool moved;
                            if(h.Searching)
                            {
                                var dest=chest?h.pack:h.Searching.Inventory;
                                moved=owner.Transfer(stack,dest,-1,chest?int.MaxValue:h.Searching.Revealed);
                            }
                            else if(!chest)
                            {
                                moved=h.pack.QuickMoveZone(stack);
                            }
                            else moved=false;
                            packNotice=moved?"已快速移动":"没有可用空间或槽位不符";
                            lastClicked=null;EndDrag();RefreshPack();return;
                        }
                        lastClicked=stack;lastClickTime=Time.unscaledTime;
                        dragging=stack;dragOwner=owner;dragStartCell=n;dragPointer=evt.pointerId;bag.CapturePointer(dragPointer);
                        dragLabel.text=stack.kind.Label();var at=bag.WorldToLocal(evt.position);
                        dragLabel.style.left=at.x+12;dragLabel.style.top=at.y+10;Show(dragLabel,true);
                    });
                }
            }
        }
        Stack lastClicked;
        float lastClickTime;
        void SetupSettings()
        {
            root.Q<Button>("traces").clicked+=()=>{h.showTraces=!h.showTraces;BuildOptions();};
            root.Q<Button>("hitboxes").clicked+=()=>{h.showHitboxes=!h.showHitboxes;BuildOptions();};
            root.Q<Button>("resetLab").clicked+=()=>h.ReloadCurrentScene();
            string[] pages={"极性与护盾","玩家与枪感","巡逻机器人与弹幕","关卡与刷怪"};
            
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            pages=pages.Concat(new[]{"极性与 Boss 调试","关卡调试器"}).ToArray();
            tab=5;
#endif
            for(int i=0;i<pages.Length;i++){int page=i;root.Q("tabs").Add(new Button(()=>{tab=page;BuildOptions();root.Q<ScrollView>("options").scrollOffset=Vector2.zero;}){text=pages[i],focusable=false});}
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
            var area=root.Q<ScrollView>("options");area.Clear();
            var sidebar = root.Q("tabs")?.parent;
            Show(sidebar, !h.PrologueSafeSettings);
            void Number(string name,float lo,float hi,float current,Action<float> set){
                var s=new Slider(lo,hi){value=current,label=$"{name}　{current:0.##}"};s.RegisterValueChangedCallback(e=>{set(e.newValue);s.label=$"{name}　{e.newValue:0.##}";});area.Add(s);
            }
            void ActionButton(string name,Action act)=>area.Add(new Button(act){text=name,focusable=false});
            if (h.PrologueSafeSettings)
            {
                area.Add(new Label("基础偏好设置"));
                Number("视角灵敏度", .1f, 4, h.sensitivity, v => { h.sensitivity = v; PlayerPrefs.SetFloat("DarkWoods.Mouse", v); PlayerPrefs.Save(); });
                ActionButton("视角模式（快捷键 C）：" + (h.ThirdPersonPreview ? "第三人称预览" : "第一人称"), () => { h.SetThirdPersonPreview(!h.ThirdPersonPreview); BuildOptions(); });
                var tip = new Label("序章期间仅显示基础偏好设置。");
                tip.AddToClassList("muted");
                tip.style.whiteSpace = WhiteSpace.Normal;
                tip.style.marginTop = 14;
                area.Add(tip);
                return;
            }
            root.Q<Button>("traces").text="弹道显示　"+(h.showTraces?"开":"关");root.Q<Button>("hitboxes").text="碰撞框　"+(h.showHitboxes?"开":"关");
            for(int i=0;i<root.Q("tabs").childCount;i++)root.Q("tabs")[i].EnableInClassList("selected",i==tab);
            if (tab == 1 && h.CanOpenFraming)
                ActionButton(h.HasOrchidView ? "第一人称取景　·　调整手模与角度　  U" : "战斗刀　·　手模与动画方案　  U", h.OpenFraming);
            
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(h.dev)h.dev.BuildPage(tab,area,BuildOptions);
            if(tab>=4)return;
#endif
            var b=h.balance;
            if(tab==0){
                Number("正面防护角度",30,180,b.正面防护角度,v=>b.正面防护角度=v);
                Number("举盾移速系数",.1f,1,b.举盾移速系数,v=>b.举盾移速系数=v);
                Number("直线弹体力消耗",0,100,b.直线弹消耗,v=>b.直线弹消耗=v);
                Number("追踪弹体力消耗",0,100,b.追踪弹消耗,v=>b.追踪弹消耗=v);
                Number("破盾停用（秒）",0,3,b.破盾时长,v=>b.破盾时长=v);
            }else if(tab==1){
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
                ActionButton("视角模式（快捷键 C）：" + (h.ThirdPersonPreview ? "第三人称预览" : "第一人称"), () => { h.SetThirdPersonPreview(!h.ThirdPersonPreview); BuildOptions(); });
                Number("视角灵敏度",.1f,4,h.sensitivity,v=>{h.sensitivity=v;PlayerPrefs.SetFloat("DarkWoods.Mouse",v);PlayerPrefs.Save();});
                Number("玩家生命上限",50,500,b.生命上限,v=>{b.生命上限=v;h.health=Mathf.Min(h.health,v);});
                Number("共享体力上限",50,500,b.体力上限,v=>{b.体力上限=v;h.stamina=Mathf.Min(h.stamina,v);});
                Number("当前武器切入（秒）",.05f,2,h.Weapon.draw,v=>h.Weapon.draw=v);
                Number("基础伤害",1,200,h.Weapon.damage,v=>h.Weapon.damage=v);
                Number("爆头倍率",1,8,h.Weapon.headshot,v=>h.Weapon.headshot=v);
                Number("战术换弹（秒）",.1f,4,h.Weapon.reload,v=>h.Weapon.reload=v);
                Number("空仓换弹（秒）",.1f,5,h.Weapon.emptyReload,v=>h.Weapon.emptyReload=v);
                Number("射速（发/分）",40,1200,h.Weapon.rpm,v=>h.Weapon.rpm=v);
            }else if(tab==2){
                var drone=h.arena.Monsters.FirstOrDefault(e=>e&&e.data&&e.data.种类==Family.工蜂);
                if(!drone){area.Add(new Label("场上暂无巡逻机器人"));return;}
                var m=drone.data;
                area.Add(new Label("当前巡逻机器人　"+m.名称));
                Number("移动速度（米/秒）",1,8,m.移速,v=>m.移速=v);Number("弹丸初速（米/秒）",3,30,m.弹速,v=>m.弹速=v);
                Number("开火预警（秒）",.2f,2,m.预警,v=>m.预警=v);Number("变色间隔（秒）",1,10,m.换色间隔,v=>m.换色间隔=v);
                Number("攻击间隔（秒）",.2f,10,m.开火间隔,v=>m.开火间隔=v);Number("连发数量",1,5,m.连发,v=>m.连发=Mathf.RoundToInt(v));Number("连发间隔（秒）",.1f,.5f,m.连发间隔,v=>m.连发间隔=v);
            }else{
                if(h.arena.IsPolarity && !h.arena.UsesMonsterGates && !h.InHarbour && !h.InNexus){ActionButton("进入下一波",h.arena.NextWave);if(h.arena.mode==Arena.Mode.极性战斗){ActionButton("波次模式",()=>h.arena.SetMode(0));ActionButton("无限补怪",()=>h.arena.SetMode(1));ActionButton("静止木桩",()=>h.arena.SetMode(2));}}
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
                if(h.Prologue && PlayerPrefs.GetInt(PortUnlocked)==0)return;
#endif
                Number("背景音乐",0,1,BattleScore.Volume,v=>BattleScore.Volume=v);
                var credits=new Label(BattleScore.Credit);
                credits.style.whiteSpace=WhiteSpace.Normal;
                area.Add(credits);
                foreach(var s in h.arena.library.关卡)ActionButton(ArenaNames.Display(s),()=>SceneManager.LoadScene(s));
                foreach(var path in h.arena.library.自建关卡路径)
                    ActionButton(System.IO.Path.GetFileNameWithoutExtension(path), () => SceneManager.LoadScene(path));
            }
        }
    }
}

