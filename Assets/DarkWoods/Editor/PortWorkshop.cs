using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    public partial class DarkWoodsWorkshop
    {
        [SerializeField] int sector, wave=1, anchor;
        [SerializeField] MonsterData reinforcement;
        [SerializeField] bool showWaves=true;

        static void CommitPoint(EncounterSpawnPoint p)
        {
            if(PrefabUtility.IsPartOfPrefabInstance(p))PrefabUtility.RecordPrefabInstancePropertyModifications(p);
            EditorUtility.SetDirty(p);
            EditorSceneManager.MarkSceneDirty(p.gameObject.scene);
        }
        static EncounterMonster Duplicate(EncounterMonster src) =>
            JsonUtility.FromJson<EncounterMonster>(JsonUtility.ToJson(src));

        internal static void ResizeGroup(EncounterSpawnPoint point,int number,MonsterData type,int wanted)
        {
            if(!point||!type||wanted<0)return;
            var entries=point.怪物清单;
            var existing=entries.Where(e=>e.所属波次==number && e.怪物类型==type).ToList();
            if(existing.Count==wanted)return;
            Undo.RecordObject(point,"调整街区编队");
            for(int i=existing.Count-1;i>=wanted;i--)entries.Remove(existing[i]);
            for(int i=existing.Count;i<wanted;i++){
                var next=existing.Count>0 ? Duplicate(existing[0]) : new EncounterMonster{所属波次=number,怪物类型=type};
                var start=next.局部偏移;
                for(int j=1;entries.Any(e=>e.所属波次==number && (e.局部偏移-next.局部偏移).sqrMagnitude<1.44f);j++)
                    next.局部偏移=start+new Vector3((j%3-1)*1.65f,0,((j+1)/3)*1.65f);
                entries.Add(next);
            }
            CommitPoint(point);
        }
        internal static void ChangeWave(MonsterGate gate,int number,bool copy)
        {
            if(!gate || !gate.IsPrimary || number<1 || number>gate.TotalWaves)return;
            int end=gate.TotalWaves+1;
            if(gate.波次.Count>0){
                Undo.RecordObject(gate,copy?"复制波次条件":"删除波次条件");
                if(copy && number<=gate.波次.Count){
                    while(gate.波次.Count<gate.TotalWaves) gate.波次.Add(new GateWave());
                    var clone=JsonUtility.FromJson<GateWave>(JsonUtility.ToJson(gate.波次[number-1]));
                    clone.名称="第 "+(gate.TotalWaves+1)+" 波";
                    gate.波次.Add(clone);
                }
                if(!copy && number<=gate.波次.Count)gate.波次.RemoveAt(number-1);
                PrefabUtility.RecordPrefabInstancePropertyModifications(gate);
                EditorSceneManager.MarkSceneDirty(gate.gameObject.scene);
            }
            foreach(var point in gate.绑定的出生点.Where(p=>p).Distinct()){
                Undo.RecordObject(point,copy?"复制街区波次":"删除街区波次");
                if(copy){
                    foreach(var e in point.怪物清单.Where(e=>e.所属波次==number).ToArray()){
                        var entry=Duplicate(e);entry.所属波次=end;point.怪物清单.Add(entry);
                    }
                }else{
                    point.怪物清单.RemoveAll(e=>e.所属波次==number);
                    foreach(var e in point.怪物清单)if(e.所属波次>number)e.所属波次--;
                }
                CommitPoint(point);
            }
        }
        void PortPanel(HypnosPort port)
        {
            if(port.遭遇==null||port.遭遇.Length==0)return;
            showWaves=EditorGUILayout.BeginFoldoutHeaderGroup(showWaves,"修普诺斯港  /  分区波次");
            EditorGUILayout.EndFoldoutHeaderGroup();
            if(!showWaves)return;
            var rooms=port.遭遇.Where(r=>r!=null && r.波次 && r.波次.Primary)
                .GroupBy(r=>r.波次.Primary).Select(g=>g.FirstOrDefault(r=>r.波次.IsPrimary) ?? g.First()).ToArray();
            if(rooms.Length==0){EditorGUILayout.HelpBox("请先绑定有效主门。",MessageType.Warning);return;}
            int cell=GUILayout.SelectionGrid(Mathf.Clamp(sector,0,rooms.Length-1),rooms.Select(r=>r.编号+"  "+(r.标题??"").Split('　')[0]).ToArray(),position.width>560?4:2);
            if(cell!=sector){sector=cell;wave=1;anchor=0;}
            var room=rooms[sector];var gate=room.波次.Primary;
            if(!gate){EditorGUILayout.HelpBox("请先指定怪物门。",MessageType.Warning);return;}
            if(GUILayout.Button("选中主门  ·  "+gate.name))Selection.activeGameObject=gate.gameObject;
            MonsterGateEditor.DrawMain(gate);
            if(GUILayout.Button("保存修普诺斯港场景"))EditorSceneManager.SaveScene(port.gameObject.scene);
            string error=gate.BindingError();
            if(error!=null){EditorGUILayout.HelpBox(error,MessageType.Error);return;}
            var points=gate.绑定的出生点.Where(p=>p).Distinct().ToArray();
            if(points.Length==0 || gate.波次.Any(w=>w.怪物清单.Count>0)){
                EditorGUILayout.HelpBox("旧清单请在上方波次内编辑。分组增删需要绑定出生点且不混用旧清单。",MessageType.Info);
                return;
            }
            if(GUILayout.Button("定位区域    前提  "+(string.IsNullOrEmpty(room.前提)?"无":room.前提)+"    共 "+gate.TotalWaves+" 波"))FocusPort(room.触发区?.中心);
            wave=EditorGUILayout.IntSlider("当前波次",Mathf.Clamp(wave,1,Mathf.Max(1,gate.TotalWaves)),1,Mathf.Max(1,gate.TotalWaves));
            int total=0;
            foreach(var p in points){
                var groups=p.怪物清单.Where(e=>e.所属波次==wave && e.怪物类型).GroupBy(e=>e.怪物类型).ToArray();
                if(groups.Length==0)continue;
                if(GUILayout.Button(p.name+"   ·   定位并调节个体属性",EditorStyles.linkLabel))FocusPort(p.transform);
                MonsterGateEditor.Fields(new SerializedObject(p),"怪物清单");
                foreach(var group in groups){
                    using(new EditorGUILayout.HorizontalScope()){
                        int n=group.Count();total+=n;
                        var type=(MonsterData)EditorGUILayout.ObjectField(group.Key,typeof(MonsterData),false);
                        int changed=Mathf.Clamp(EditorGUILayout.DelayedIntField(n,GUILayout.Width(46)),0,Mathf.Max(64,n));
                        if(GUILayout.Button("移除",GUILayout.Width(45)))changed=0;
                        if(changed!=n){ResizeGroup(p,wave,group.Key,changed);GUIUtility.ExitGUI();}
                        if(type&&type!=group.Key){
                            Undo.RecordObject(p,"更换街区敌人");foreach(var e in group)e.怪物类型=type;
                            CommitPoint(p);GUIUtility.ExitGUI();
                        }
                    }
                    EditorGUILayout.LabelField(group.Key.名称,EditorStyles.miniLabel);
                }
            }
            if(total==0)EditorGUILayout.HelpBox(gate.等待外部达成?"本波无敌人，通关需等待外部达成。":"本波没有敌人。",MessageType.Warning);
            else EditorGUILayout.LabelField("本波共 "+total+" 名敌人。增加数量后请检查站位与门宽。");
            anchor=EditorGUILayout.Popup("添加到",Mathf.Clamp(anchor,0,points.Length-1),points.Select(p=>p.name).ToArray());
            var types=db.怪物.Where(m=>m).Distinct().ToArray();
            if(types.Length>0){
                var index=System.Array.IndexOf(types,reinforcement);
                var picked=EditorGUILayout.Popup("小怪或首领",index,types.Select(m=>m.名称+"  /  "+m.name).ToArray());
                if(picked>=0&&picked!=index)reinforcement=types[picked];
            }
            reinforcement=(MonsterData)EditorGUILayout.ObjectField("或拖入怪物原型",reinforcement,typeof(MonsterData),false);
            using(new EditorGUILayout.HorizontalScope()){
                using(new EditorGUI.DisabledScope(!reinforcement)){
                    void Add(int id){
                        var pt=points[anchor];
                        ResizeGroup(pt,id,reinforcement,1+pt.怪物清单.Count(e=>e.所属波次==id && e.怪物类型==reinforcement));
                        wave=id;GUIUtility.ExitGUI();
                    }
                    if(GUILayout.Button("加入本波"))Add(wave);
                    if(GUILayout.Button("新建下一波"))Add(gate.TotalWaves+1);
                }
                using(new EditorGUI.DisabledScope(total==0))
                    if(GUILayout.Button("复制到末尾")){ChangeWave(gate,wave,true);wave=gate.TotalWaves;GUIUtility.ExitGUI();}
                using(new EditorGUI.DisabledScope(gate.TotalWaves<=1))
                    if(GUILayout.Button("删除本波")&&EditorUtility.DisplayDialog("删除本波","删除 "+room.编号+" 第 "+wave+" 波及其 "+total+" 名敌人？后续波次将顺移。","删除","取消")){
                        ChangeWave(gate,wave,false);GUIUtility.ExitGUI();
                    }
            }
            EditorGUILayout.HelpBox("直接编辑场景出生点，支持撤销。大型首领需要足够净空，铸造井和交通中枢的专属机关仍由原战场控制。",MessageType.Info);
            EditorGUILayout.Space();
        }
        static void FocusPort(Transform t){
            if(!t)return;
            Selection.activeGameObject=t.gameObject;
            if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.Frame(new Bounds(t.position,Vector3.one*10f),false);
        }
    }
}
