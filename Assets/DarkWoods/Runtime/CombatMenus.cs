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
        void SetupPack()
        {
            dragLabel=labels["drag"];dragLabel.pickingMode=PickingMode.Ignore;Show(dragLabel,false);
            bag.RegisterCallback<PointerMoveEvent>(evt=>{if(dragging!=null){dragLabel.style.left=evt.localPosition.x+12;dragLabel.style.top=evt.localPosition.y+10;}});
            bag.RegisterCallback<PointerUpEvent>(evt=>{
                if(dragging==null||evt.button!=0)return;
                var cell=bag.panel.Pick(evt.position);
                while(cell!=null&&!(cell.userData is int))cell=cell.parent;
                if(cell?.userData is int target)packNotice=h.pack.Move(dragging,target)?"已整理":"格子被占用、空间不足或类型不符";
                EndDrag();RefreshPack();
            });
        }
        void EndDrag(){dragging=null;if(dragLabel!=null)Show(dragLabel,false);}
        void RefreshPack()
        {
            var grids=root.Q("grids");grids.Clear();
            PackGrid(grids,"装备　1 / 2 / 3",h.pack.GearStart,1,3,true);
            PackGrid(grids,"装备区 · 换弹 / 道具栏",0,h.pack.tactical.x,h.pack.tactical.y,false);
            PackGrid(grids,"背包 · 需先移至装备区",h.pack.StorageStart,h.pack.storage.x,h.pack.storage.y,false);
            string Stock(int i){
                var kind=(Item)i;int stored=h.pack.items.Where(s=>s.kind==kind&&s.cell>=h.pack.StorageStart&&s.cell<h.pack.GearStart).Sum(s=>s.count);
                return $"{h.magazine[i]} / {h.pack.Count(kind)} / {stored}";
            }
            Write("stock",$"弹匣 / 装备区备弹 / 背包备弹　　 红　{Stock(0)}　　 蓝　{Stock(1)}");Write("packNotice",packNotice??"");
        }
        void PackGrid(VisualElement parent,string title,int start,int width,int height,bool gear)
        {
            var col=new VisualElement();col.AddToClassList("column");col.Add(new Label(title));parent.Add(col);
            for(int y=0;y<height;y++){
                var row=new VisualElement();row.AddToClassList("row");col.Add(row);
                for(int x=0;x<width;x++){
                    int n=start+y*width+x;var s=h.pack.At(n);
                    string caption=s==null?(gear?"空武器槽":""):s.cell!=n?"▪":names[(int)s.kind]+((int)s.kind<2?" ×"+s.count:"");
                    var cell=new Label(caption){userData=n};cell.AddToClassList("cell");if(gear)cell.AddToClassList("equipped");
                    if(!gear)cell.style.width=Mathf.Min(57,260f/width);cell.style.height=Mathf.Min(47,250f/height);
                    if(s!=null)cell.style.borderBottomColor=s.kind==Item.红弹||s.kind==Item.红枪?Effects.Polar(0):s.kind==Item.蓝弹||s.kind==Item.蓝枪?Effects.Polar(1):mint;
                    row.Add(cell);
                    cell.RegisterCallback<PointerDownEvent>(evt=>{
                        if(s==null)return;
                        if(evt.button==1){packNotice=h.pack.Rotate(s)?"已旋转":"无法旋转";RefreshPack();return;}
                        if(evt.button!=0)return;dragging=s;dragLabel.text=names[(int)s.kind];var at=bag.WorldToLocal(evt.position);dragLabel.style.left=at.x+12;dragLabel.style.top=at.y+10;Show(dragLabel,true);
                    });
                }
            }
        }
        void SetupSettings()
        {
            root.Q<Button>("traces").clicked+=()=>{h.showTraces=!h.showTraces;BuildOptions();};
            root.Q<Button>("hitboxes").clicked+=()=>{h.showHitboxes=!h.showHitboxes;BuildOptions();};
            root.Q<Button>("resetLab").clicked+=()=>SceneManager.LoadScene(gameObject.scene.path);
            string[] pages={"极性与护盾","玩家与枪感","工蜂与弹幕","关卡与刷怪"};
            
#if UNITY_EDITOR || DEVELOPMENT_BUILD
pages=pages.Concat(new[]{"极性与 Boss 调试"}).ToArray();
#endif
            for(int i=0;i<pages.Length;i++){int page=i;root.Q("tabs").Add(new Button(()=>{tab=page;BuildOptions();}){text=pages[i]});}
        }
        void BuildOptions()
        {
            var area=root.Q<ScrollView>("options");area.Clear();
            root.Q<Button>("traces").text="弹道显示　"+(h.showTraces?"开":"关");root.Q<Button>("hitboxes").text="碰撞框　"+(h.showHitboxes?"开":"关");
            for(int i=0;i<root.Q("tabs").childCount;i++)root.Q("tabs")[i].EnableInClassList("selected",i==tab);
            void Number(string name,float lo,float hi,float current,Action<float> set){
                var s=new Slider(lo,hi){value=current,label=$"{name}　{current:0.##}"};s.RegisterValueChangedCallback(e=>{set(e.newValue);s.label=$"{name}　{e.newValue:0.##}";});area.Add(s);
            }
            void ActionButton(string name,Action act)=>area.Add(new Button(act){text=name});
            
#if UNITY_EDITOR || DEVELOPMENT_BUILD
if(h.dev)h.dev.BuildPage(tab,area,BuildOptions);if(tab==4)return;
#endif
            var b=h.balance;
            if(tab==0){
                Number("正面防护角度",30,180,b.正面防护角度,v=>b.正面防护角度=v);
                Number("举盾移速系数",.1f,1,b.举盾移速系数,v=>b.举盾移速系数=v);
                Number("直线弹体力消耗",0,100,b.直线弹消耗,v=>b.直线弹消耗=v);
                Number("追踪弹体力消耗",0,100,b.追踪弹消耗,v=>b.追踪弹消耗=v);
                Number("破盾停用（秒）",0,3,b.破盾时长,v=>b.破盾时长=v);
            }else if(tab==1){
                Number("视角灵敏度",.1f,4,h.sensitivity,v=>{h.sensitivity=v;PlayerPrefs.SetFloat("DarkWoods.Mouse",v);PlayerPrefs.Save();});
                Number("玩家生命上限",50,500,b.生命上限,v=>{b.生命上限=v;h.health=Mathf.Min(h.health,v);});
                Number("共享体力上限",50,500,b.体力上限,v=>{b.体力上限=v;h.stamina=Mathf.Min(h.stamina,v);});
                Number("当前武器切入（秒）",.05f,2,h.Weapon.draw,v=>h.Weapon.draw=v);
                Number("基础伤害",1,200,h.Weapon.damage,v=>h.Weapon.damage=v);
                Number("爆头倍率",1,8,h.Weapon.headshot,v=>h.Weapon.headshot=v);
                Number("战术换弹（秒）",.1f,4,h.Weapon.reload,v=>h.Weapon.reload=v);
                Number("空仓换弹（秒）",.1f,5,h.Weapon.emptyReload,v=>h.Weapon.emptyReload=v);
                Number("射速（发/分）",40,900,h.Weapon.rpm,v=>h.Weapon.rpm=v);
            }else if(tab==2){
                var drone=h.arena.Monsters.FirstOrDefault(e=>e&&e.data&&e.data.种类==Family.工蜂);
                if(!drone){area.Add(new Label("场上暂无工蜂"));return;}
                var m=drone.data;
                area.Add(new Label("当前工蜂　"+m.名称));
                Number("移动速度（米/秒）",1,8,m.移速,v=>m.移速=v);Number("弹丸初速（米/秒）",3,30,m.弹速,v=>m.弹速=v);
                Number("开火预警（秒）",.2f,2,m.预警,v=>m.预警=v);Number("变色间隔（秒）",1,10,m.换色间隔,v=>m.换色间隔=v);
                Number("攻击间隔（秒）",.2f,10,m.开火间隔,v=>m.开火间隔=v);Number("连发数量",1,5,m.连发,v=>m.连发=Mathf.RoundToInt(v));Number("连发间隔（秒）",.1f,.5f,m.连发间隔,v=>m.连发间隔=v);
            }else{
                if(h.arena.IsPolarity){ActionButton("进入下一波",h.arena.NextWave);if(h.arena.mode==Arena.Mode.极性战斗){ActionButton("波次模式",()=>h.arena.SetMode(0));ActionButton("无限补怪",()=>h.arena.SetMode(1));ActionButton("静止木桩",()=>h.arena.SetMode(2));}}
                foreach(var s in h.arena.library.关卡)ActionButton(ArenaNames.Display(s),()=>SceneManager.LoadScene(s));
                foreach(var path in h.arena.library.自建关卡路径)ActionButton(System.IO.Path.GetFileNameWithoutExtension(path),()=>SceneManager.LoadScene(path.Substring(0,path.Length-6)));
            }
        }
    }
}

