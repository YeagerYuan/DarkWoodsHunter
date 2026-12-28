using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    [CustomEditor(typeof(MonsterData))]
    public sealed class BabbageEditor : Editor
    {
        int editing=-1;
        static BabbageEditor active;
        static GameLibrary library;

        internal void StopEditing(){if(active==this)Edit(-1);}

        void Edit(int index)
        {
            if(active && active!=this)active.Edit(-1);
            editing=index;
            SceneView.duringSceneGui-=DrawHandles;
            if(index>=0)
            {
                active=this;
                SceneView.duringSceneGui+=DrawHandles;
            }
            else if(active==this)active=null;
            SceneView.RepaintAll();
            Repaint();
        }
        void OnDisable()=>StopEditing();

        internal static Monster FindFurnace(Scene scene)
        {
            foreach(var root in scene.GetRootGameObjects())
            {
                var boss=root.GetComponentInChildren<Monster>(true);
                if(boss && boss.data && boss.data.种类==Family.叹息之柱)return boss;
            }
            return null;
        }

        // Point offsets use the same stationary anchor as the live furnace.
        internal static bool TryFrame(out Matrix4x4 basis)
        {
            basis=Matrix4x4.identity;
            var scene=SceneManager.GetActiveScene();
            if(scene.name=="Boss_PillarOfLament")
            {
                var boss=FindFurnace(scene);
                if(!boss)return false;
                basis=Matrix4x4.TRS(boss.transform.position,boss.transform.rotation,Vector3.one);
                return true;
            }
            foreach(var root in scene.GetRootGameObjects())
            {
                var district=root.GetComponentInChildren<PortDistrict>(true);
                if(!district || !district.炉心位置)continue;
                basis=district.炉心位置.localToWorldMatrix;
                if(scene.name=="修普诺斯港" && district.铸造场副本 && P15RoomTemplate.Load() is P15RoomTemplate room)
                {
                    float gate=district.铸造场副本.内闸.transform.localPosition.x;
                    basis*=Matrix4x4.TRS(Vector3.right*room.Offset(gate)+room.bossPosition,room.bossRotation,Vector3.one);
                }
                return true;
            }
            return false;
        }

        void DrawHandles(SceneView view)
        {
            if(Application.isPlaying || !target || !TryFrame(out var basis))return;
            var data=(MonsterData)target;
            if(editing<0 || editing>=data.阶段.Length)return;
            var points=data.阶段[editing].召唤点;
            if(points==null)return;
            using(new Handles.DrawingScope(new Color(1,.72f,.14f)))
            for(int i=0;i<points.Length;i++)
            {
                var p=basis.MultiplyPoint3x4(points[i]);
                Handles.Label(p+Vector3.up*.7f,$"阶段 {editing+1} · 召唤点 {i+1}",EditorStyles.whiteBoldLabel);
                Handles.DrawWireDisc(p,Vector3.up,.55f);
                EditorGUI.BeginChangeCheck();
                var moved=Handles.PositionHandle(p,basis.rotation);
                if(!EditorGUI.EndChangeCheck())continue;
                Undo.RecordObject(data,"移动巴贝奇召唤点");
                points[i]=basis.inverse.MultiplyPoint3x4(moved);
                EditorUtility.SetDirty(data);
                Repaint();
            }
        }

        internal static void SetGuard(SerializedProperty group,MonsterData unit)
        {
            group.FindPropertyRelative("怪物").objectReferenceValue=unit;
            var count=group.FindPropertyRelative("数量");
            if(unit && count.intValue<1)count.intValue=1;
        }

        internal static List<MonsterData> GuardChoices(SerializedProperty groups,out string[] names)
        {
            if(!library)library=AssetDatabase.LoadAssetAtPath<GameLibrary>("Assets/DarkWoods/Game/游戏资源.asset");
            var choices=new List<MonsterData>{null};
            var labels=new List<string>{"未选择（跳过）"};
            void AddChoice(MonsterData unit)
            {
                if(!Phase.CanSummon(unit) || choices.Contains(unit))return;
                choices.Add(unit);
                labels.Add(string.IsNullOrEmpty(unit.名称)?unit.name:unit.名称);
            }
            if(library && library.怪物!=null)
                foreach(var unit in library.怪物)
                    if(unit && !unit.name.Contains("Dummy"))AddChoice(unit);
            // 通过对象栏拖入、尚未登记到游戏资源里的自建原型也要显示原名。
            if(groups.isArray)
                for(int i=0;i<groups.arraySize;i++)
                    AddChoice(groups.GetArrayElementAtIndex(i).FindPropertyRelative("怪物").objectReferenceValue as MonsterData);
            else AddChoice(groups.FindPropertyRelative("怪物").objectReferenceValue as MonsterData);
            names=labels.ToArray();
            return choices;
        }

        internal static void DrawGuards(SerializedProperty groups)
        {
            var choices=GuardChoices(groups,out var names);
            int remove=-1;
            for(int i=0;i<groups.arraySize;i++)
            {
                var group=groups.GetArrayElementAtIndex(i);
                var reference=group.FindPropertyRelative("怪物");
                var count=group.FindPropertyRelative("数量");
                using(new EditorGUILayout.HorizontalScope())
                {
                    var fold=EditorGUILayout.GetControlRect(false,EditorGUIUtility.singleLineHeight,GUILayout.Width(58));
                    group.isExpanded=EditorGUI.Foldout(fold,group.isExpanded,$"第 {i+1} 组",true);
                    int current=choices.IndexOf(reference.objectReferenceValue as MonsterData);
                    int picked=EditorGUILayout.Popup(current,names,GUILayout.MinWidth(105));
                    if(picked!=current && picked>=0)SetGuard(group,choices[picked]);
                    GUILayout.Label("数量",GUILayout.Width(30));
                    EditorGUI.BeginChangeCheck();
                    int n=EditorGUILayout.IntField(count.intValue,GUILayout.Width(42));
                    if(EditorGUI.EndChangeCheck())count.intValue=Mathf.Max(1,n);
                    if(GUILayout.Button("删除",GUILayout.Width(44)))remove=i;
                }
                if(group.isExpanded)
                {
                    EditorGUI.BeginChangeCheck();
                    EditorGUILayout.PropertyField(reference,new GUIContent("怪物原型"));
                    if(EditorGUI.EndChangeCheck())SetGuard(group,reference.objectReferenceValue as MonsterData);
                }
                if(reference.objectReferenceValue && !Phase.CanSummon(reference.objectReferenceValue as MonsterData))
                    EditorGUILayout.HelpBox("这个原型无法召唤，请改选小怪。",MessageType.Warning);
            }
            if(remove>=0)groups.DeleteArrayElementAtIndex(remove);
            if(GUILayout.Button("添加机器人守卫"))
            {
                int i=groups.arraySize++;
                var group=groups.GetArrayElementAtIndex(i);
                group.FindPropertyRelative("数量").intValue=1;
                SetGuard(group,choices.Find(m=>m && m.种类==Family.工蜂));
            }
        }

        public override void OnInspectorGUI()
        {
            if(((MonsterData)target).飞行蝠鲼)
            {
                serializedObject.Update();
                EditorGUILayout.LabelField("机械蝠鲼 · 飞行与巡逻",EditorStyles.boldLabel);
                foreach(var key in new[]{"名称","外观","力场位移","出生僵直时间","飞行高度","升降速度","浮动幅度","环绕距离","固定极性","生命","移速","弹速","伤害","开火间隔","预警","连发间隔","换色间隔","连发","核心挂点"})
                    EditorGUILayout.PropertyField(serializedObject.FindProperty(key),true);
                var shots=serializedObject.FindProperty("弹种");
                for(int i=0;i<Mathf.Min(2,shots.arraySize);i++)
                    EditorGUILayout.PropertyField(shots.GetArrayElementAtIndex(i),new GUIContent(i==0?"直线弹":"空中追踪弹"),true);
                EditorGUILayout.HelpBox("从浮标位置起飞。飞行高度相对甲板计算，飞行中不发射机械鼠。",MessageType.Info);
                serializedObject.ApplyModifiedProperties();
                return;
            }
            if (((MonsterData)target).种类==Family.工蜂)
            {
                serializedObject.Update();
                var melee=serializedObject.FindProperty("近战追踪");
                EditorGUILayout.PropertyField(melee);
                if(melee.boolValue)
                {
                    var color=serializedObject.FindProperty("固定极性");
                    color.intValue=EditorGUILayout.Popup("固定极性与涂装",color.intValue==1?1:0,new[]{"红","蓝"});
                }
                else EditorGUILayout.PropertyField(serializedObject.FindProperty("巡逻涂装"));
                serializedObject.ApplyModifiedProperties();
            }
            if(((MonsterData)target).近战追踪)
            {
                serializedObject.Update();
                DrawPropertiesExcluding(serializedObject,"m_Script","固定极性","换色间隔","弹种","开火间隔","弹速","连发","预警","连发间隔");
                serializedObject.ApplyModifiedProperties();
                return;
            }
            if(((MonsterData)target).种类!=Family.叹息之柱){DrawDefaultInspector();return;}
            serializedObject.Update();
            using(new EditorGUI.DisabledScope(Application.isPlaying))
            {
                EditorGUILayout.LabelField("巴贝奇 · 铸造场战斗",EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("每轮随机执行 1～4 组完整弹幕，随后从即将暴露的眼睛释放同色逻辑强力场。亮眼强度同时调整镜片和灯光，1 为原亮度。",MessageType.Info);
                var phases=serializedObject.FindProperty("阶段");
                int size=Mathf.Max(1,EditorGUILayout.DelayedIntField("常规阶段数（不含终结）",phases.arraySize));
                if(size!=phases.arraySize)
                {
                    StopEditing();
                    int previous=phases.arraySize;
                    phases.arraySize=size;
                    // Unity duplicates the last element when extending a serialized array.
                    for(int i=previous;i<size;i++)
                    {
                        var added=phases.GetArrayElementAtIndex(i);
                        added.FindPropertyRelative("阶段名").stringValue="阶段 "+(i+1);
                        added.FindPropertyRelative("开场召唤").ClearArray();
                        added.FindPropertyRelative("召唤点").ClearArray();
                    }
                }
                bool canPlace=TryFrame(out var basis);
                for(int i=0;i<phases.arraySize;i++)
                {
                    var phase=phases.GetArrayElementAtIndex(i);
                    using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        var title=phase.FindPropertyRelative("阶段名").stringValue;
                        phase.isExpanded=EditorGUILayout.Foldout(phase.isExpanded,$"{i+1}   {title}",true);
                        if(!phase.isExpanded){if(editing==i)StopEditing();continue;}
                        foreach(string field in new[]{"阶段名","阶段生命","亮眼强度","预备","休息","暴露","预警"})
                            EditorGUILayout.PropertyField(phase.FindPropertyRelative(field),true);
                        EditorGUILayout.PropertyField(phase.FindPropertyRelative("大招扩散速度"),new GUIContent("大招扩散速度（米/秒）"));
                        var sequence=phase.FindPropertyRelative("序列");
                        EditorGUILayout.PropertyField(sequence,true);
                        if(GUILayout.Button("添加召唤敌人步骤"))
                        {
                            int index=sequence.arraySize++;
                            var step=sequence.GetArrayElementAtIndex(index);
                            step.FindPropertyRelative("召唤敌人").boolValue=true;
                            step.FindPropertyRelative("发射器").stringValue="";
                            step.FindPropertyRelative("并行").boolValue=false;
                            step.FindPropertyRelative("延迟").floatValue=0;
                            step.FindPropertyRelative("倍速").floatValue=1;
                            step.FindPropertyRelative("数量").intValue=1;
                            SetGuard(step,GuardChoices(step,out _).Find(m=>m && m.种类==Family.工蜂));
                            sequence.isExpanded=step.isExpanded=true;
                        }
                        EditorGUILayout.HelpBox("序列召唤按延迟和并行设置执行，最多同时存活 2 只，超出部分跳过。只限制战中召唤，不限制开场护卫。首领继续攻击，转阶段时清场。",MessageType.None);
                        EditorGUILayout.LabelField("阶段开场技能 · 召唤护卫",EditorStyles.boldLabel);
                        EditorGUILayout.HelpBox("清单留空即关闭。每阶段只召唤一次，清完护卫后恢复转动与攻击。按点位顺序分配，多出的怪物在各点附近分散。无点位时沿炉体周围布置。",MessageType.None);
                        DrawGuards(phase.FindPropertyRelative("开场召唤"));
                        var points=phase.FindPropertyRelative("召唤点");
                        EditorGUILayout.PropertyField(points,new GUIContent("召唤点（相对炉心）"),true);
                        for(int j=0;j<points.arraySize;j++)
                            if(points.GetArrayElementAtIndex(j).vector3Value==Vector3.zero)
                                EditorGUILayout.HelpBox($"召唤点 {j+1} 与炉心重合，运行时跳过。可拖到空地或删除。",MessageType.Warning);
                        if(!canPlace)
                        {
                            EditorGUILayout.HelpBox("打开「叹息之柱」独立关卡或修普诺斯港后可在场景中拖动点位。",MessageType.Info);
                            continue;
                        }
                        using(new EditorGUILayout.HorizontalScope())
                        {
                            if(GUILayout.Button("在视野中心添加召唤点"))
                            {
                                var pos=LevelKitEditor.SceneCenterPosition(out bool snapped);
                                if(snapped)
                                {
                                    int n=points.arraySize++;
                                    points.GetArrayElementAtIndex(n).vector3Value=basis.inverse.MultiplyPoint3x4(pos);
                                    points.isExpanded=true;
                                    Edit(i);
                                }
                                else EditorUtility.DisplayDialog("添加召唤点","请让场景视图中心对准可站立的地面。","知道了");
                            }
                            if(GUILayout.Button(editing==i?"结束拖动":"在场景拖动"))Edit(editing==i?-1:i);
                        }
                    }
                }
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField($"{phases.arraySize+1}   终结阶段 · 炉顶核心",EditorStyles.boldLabel);
                    EditorGUILayout.HelpBox("仅从炉顶释放随机红蓝力场。进入阶段和每次扩散结束后，在下方间隔范围内随机等待，再开始预警。",MessageType.None);
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("炉顶大招扩散速度"),new GUIContent("大招扩散速度（米/秒）"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("炉顶大招预警"),new GUIContent("大招预警（秒）"));
                    var min=serializedObject.FindProperty("炉顶大招最短间隔");
                    var max=serializedObject.FindProperty("炉顶大招最长间隔");
                    EditorGUILayout.PropertyField(min,new GUIContent("最短间隔（秒）"));
                    EditorGUILayout.PropertyField(max,new GUIContent("最长间隔（秒）"));
                    if(min.floatValue>max.floatValue)
                        EditorGUILayout.HelpBox("最短间隔大于最长间隔，运行时按较小值到较大值随机。",MessageType.Warning);
                }
                EditorGUILayout.Space();
                DrawPropertiesExcluding(serializedObject,"阶段","蜂群数量","共鸣次数","共鸣预警","蜂王暴露","共鸣半宽","共鸣速度","共鸣伤害");
            }
            serializedObject.ApplyModifiedProperties();
        }
    }

    [CustomPropertyDrawer(typeof(Step))]
    public sealed class BabbageStepDrawer : PropertyDrawer
    {
        static readonly string[] Actions={"发射弹幕","召唤敌人"};
        static bool IsBabbage(SerializedProperty step)=>
            step.serializedObject.targetObject is MonsterData data && data.种类==Family.叹息之柱;

        public override float GetPropertyHeight(SerializedProperty step,GUIContent label)
        {
            if(!IsBabbage(step))return EditorGUI.GetPropertyHeight(step,label,true);
            int rows=step.isExpanded?7:1;
            return rows*EditorGUIUtility.singleLineHeight+(rows-1)*EditorGUIUtility.standardVerticalSpacing;
        }

        public override void OnGUI(Rect rect,SerializedProperty step,GUIContent label)
        {
            if(!IsBabbage(step)){EditorGUI.PropertyField(rect,step,label,true);return;}
            var action=step.FindPropertyRelative("召唤敌人");
            var emitter=step.FindPropertyRelative("发射器");
            var unit=step.FindPropertyRelative("怪物");
            var count=step.FindPropertyRelative("数量");
            var type=unit.objectReferenceValue as MonsterData;
            string name=action.boolValue ? Phase.CanSummon(type) && count.intValue>0
                ? $"召唤敌人 · {type.name} × {count.intValue}" : "召唤敌人 · 无有效配置，跳过"
                : string.IsNullOrEmpty(emitter.stringValue)?"发射弹幕":emitter.stringValue;

            var line=new Rect(rect.x,rect.y,rect.width,EditorGUIUtility.singleLineHeight);
            Rect Next(){line.y+=line.height+EditorGUIUtility.standardVerticalSpacing;return line;}
            EditorGUI.BeginProperty(rect,label,step);
            step.isExpanded=EditorGUI.Foldout(line,step.isExpanded,name,true);
            if(step.isExpanded)
            {
                using(new EditorGUI.IndentLevelScope())
                {
                    bool summon=EditorGUI.Popup(Next(),"动作",action.boolValue?1:0,Actions)==1;
                    if(summon!=action.boolValue)
                    {
                        action.boolValue=summon;
                        count.intValue=summon?1:0;
                    }
                    if(summon)
                    {
                        var choices=BabbageEditor.GuardChoices(step,out var names);
                        int current=choices.IndexOf(type);
                        int picked=EditorGUI.Popup(Next(),"怪物",current,names);
                        if(picked>=0 && picked!=current)BabbageEditor.SetGuard(step,choices[picked]);
                        EditorGUI.PropertyField(Next(),unit,new GUIContent("怪物原型"));
                        EditorGUI.BeginChangeCheck();
                        int n=EditorGUI.IntField(Next(),"数量",count.intValue);
                        if(EditorGUI.EndChangeCheck())count.intValue=Mathf.Max(1,n);
                    }
                    else
                    {
                        EditorGUI.PropertyField(Next(),emitter);
                        EditorGUI.PropertyField(Next(),step.FindPropertyRelative("倍速"));
                        EditorGUI.PropertyField(Next(),count,new GUIContent("数量（0 沿用发射器）"));
                    }
                    EditorGUI.PropertyField(Next(),step.FindPropertyRelative("并行"));
                    EditorGUI.PropertyField(Next(),step.FindPropertyRelative("延迟"));
                }
            }
            EditorGUI.EndProperty();
        }
    }
}
