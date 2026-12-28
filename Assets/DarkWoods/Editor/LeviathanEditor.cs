using UnityEditor;
using UnityEngine;
using System.Collections.Generic;

namespace DarkWoods.EditorTools
{
    [CustomEditor(typeof(LeviathanSettings))]
    public sealed class LeviathanEditor : Editor
    {
        internal static LeviathanSettings Shared => AssetDatabase.LoadAssetAtPath<GameLibrary>(
            "Assets/DarkWoods/Game/游戏资源.asset")?.港区利维坦;
        GameLibrary library;
        int selected;
        void OnEnable()=>SceneView.duringSceneGui+=HandlesForDeck;
        void OnDisable()=>SceneView.duringSceneGui-=HandlesForDeck;

        Transform Deck()
        {
            var whale=Object.FindFirstObjectByType<Leviathan>();
            return whale && whale.配置==target ? whale.transform : null;
        }
        void HandlesForDeck(SceneView view)
        {
            var deck=Deck();
            var asset=(LeviathanSettings)target;
            if(!deck || selected>=asset.Count)return;
            var points=asset.阶段[selected].召唤点;
            for(int i=0;i<points.Length;i++)
            {
                var pos=deck.TransformPoint(points[i]);
                Handles.Label(pos+Vector3.up,$"利维坦 第 {selected+1} 阶段 · {i+1}");
                EditorGUI.BeginChangeCheck();
                var world=Handles.PositionHandle(pos,deck.rotation);
                if(!EditorGUI.EndChangeCheck())continue;
                Undo.RecordObject(asset,"移动甲板召唤点");
                points[i]=deck.InverseTransformPoint(world);
                EditorUtility.SetDirty(asset);
            }
        }
        void HatchChoice(SerializedProperty entry)
        {
            if(!library)library=AssetDatabase.LoadAssetAtPath<GameLibrary>("Assets/DarkWoods/Game/游戏资源.asset");
            var options=new List<MonsterData>{null};
            var labels=new List<string>{"不孵化"};
            void Add(MonsterData unit)
            {
                if(!Phase.CanSummon(unit) || unit.name.Contains("Dummy") || options.Contains(unit))return;
                options.Add(unit);
                labels.Add(string.IsNullOrEmpty(unit.名称)?unit.name:unit.名称);
            }
            if(library)foreach(var unit in library.怪物)Add(unit);
            var current=entry.objectReferenceValue as MonsterData;
            Add(current);
            int index=options.IndexOf(current);
            EditorGUI.BeginChangeCheck();
            int picked=EditorGUILayout.Popup("孵化仓怪物",index,labels.ToArray());
            if(EditorGUI.EndChangeCheck() && picked>=0)entry.objectReferenceValue=options[picked];
            EditorGUILayout.PropertyField(entry,new GUIContent("自定义小怪原型"));
            if(index<0)EditorGUILayout.HelpBox("此原型不可孵化，请选择小怪。",MessageType.Warning);
            else EditorGUILayout.HelpBox("未击破的蓝仓及被任意枪击中的白仓各孵化一只，鲸鱼继续出招。飞行蝠鲼从球位起飞，其余原型落在同侧甲板。激光结束或破盾时，小怪停火并返回海里。",MessageType.Info);
        }
        // 只保存激光持续时间。旧配置、复制阶段、撤销和跨船飞行都沿用同一套计时。
        internal static float SweepSpeed(SerializedProperty phase) =>
            2 * phase.FindPropertyRelative("扫射半程").floatValue /
            Mathf.Max(.1f, phase.FindPropertyRelative("激光持续").floatValue);

        internal static void SetSweepSpeed(SerializedProperty phase, float speed)
        {
            if (!float.IsFinite(speed) || speed <= 0) return;
            float seconds = 2 * phase.FindPropertyRelative("扫射半程").floatValue / speed;
            if (float.IsFinite(seconds)) phase.FindPropertyRelative("激光持续").floatValue = Mathf.Max(.1f, seconds);
        }

        static void DrawSweep(SerializedProperty phase, SerializedProperty half)
        {
            float speed = SweepSpeed(phase);
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(half);
            if (EditorGUI.EndChangeCheck()) SetSweepSpeed(phase, speed);

            EditorGUI.BeginChangeCheck();
            float value = EditorGUILayout.DelayedFloatField(new GUIContent("激光移动速度（米/秒）",
                "接光圆阵沿甲板移动的速度。请输入正数。修改扫射半程会保持速度，修改持续时间会重新计算速度。"), SweepSpeed(phase));
            if (EditorGUI.EndChangeCheck()) SetSweepSpeed(phase, value);
            EditorGUILayout.PropertyField(phase.FindPropertyRelative("激光持续"), new GUIContent("激光持续（秒）"));
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            if(AssetDatabase.GetAssetPath(target)=="Assets/DarkWoods/Game/Data/利维坦.asset" && target!=Shared)
            {
                EditorGUILayout.HelpBox("此文件是旧港区备份。独立关和修普诺斯港现已共用独立关配置。",MessageType.Info);
                if(GUILayout.Button("打开共用配置"))Selection.activeObject=Shared;
                return;
            }
            EditorGUILayout.HelpBox("独立关和修普诺斯港共用数值。保存独立关场景可同步甲板。水柱覆盖率按露天主甲板去重，0 跳过水柱。反射时体力必须高于门槛。",MessageType.Info);
            DrawPropertiesExcluding(serializedObject,"m_Script","阶段");
            var phases=serializedObject.FindProperty("阶段");
            int size=Mathf.Max(1,EditorGUILayout.DelayedIntField("阶段数量",phases.arraySize));
            if(GUILayout.Button("复制末段参数并添加阶段"))size++;
            int old=phases.arraySize;
            if(size!=old)
            {
                phases.arraySize=size;
                selected=size-1;
                for(int i=old;i<size;i++)
                {
                    var next=phases.GetArrayElementAtIndex(i);
                    next.FindPropertyRelative("阶段名").stringValue=$"第 {i+1} 阶段";
                    next.FindPropertyRelative("开场召唤").ClearArray();
                    next.FindPropertyRelative("召唤点").ClearArray();
                }
            }
            selected=Mathf.Clamp(selected,0,size-1);
            var names=new string[size];
            for(int i=0;i<size;i++)names[i]=$"{i+1}　{phases.GetArrayElementAtIndex(i).FindPropertyRelative("阶段名").stringValue}";
            selected=EditorGUILayout.Popup("当前编辑",selected,names);
            var phase=phases.GetArrayElementAtIndex(selected);
            EditorGUILayout.PropertyField(phase.FindPropertyRelative("阶段名"));
            EditorGUILayout.LabelField("开场召唤 · 全部击破后出招",EditorStyles.boldLabel);
            BabbageEditor.DrawGuards(phase.FindPropertyRelative("开场召唤"));
            var points=phase.FindPropertyRelative("召唤点");
            EditorGUILayout.PropertyField(points,new GUIContent("召唤点（相对甲板中心）"),true);
            EditorGUILayout.HelpBox("留空时自动布置护卫。打开利维坦白盒后，可对准甲板添加召唤点，在场景中拖动。浮标高度为随机上限。",MessageType.Info);
            var deck=Deck();
            using(new EditorGUI.DisabledScope(!deck))
            if(GUILayout.Button("在视野中心添加召唤点"))
            {
                var view=SceneView.lastActiveSceneView;
                if(view && Physics.Raycast(view.camera.ViewportPointToRay(new(.5f,.5f,0)),out var hit,500,-1,QueryTriggerInteraction.Ignore)
                    && deck.InverseTransformPoint(hit.point) is Vector3 p && Mathf.Abs(p.x)<=13 && Mathf.Abs(p.z)<=20)
                    points.GetArrayElementAtIndex(points.arraySize++).vector3Value=p;
                else EditorUtility.DisplayDialog("召唤点","请将场景视野中心对准甲板战斗区域。","知道了");
            }
            var iter=phase.Copy();
            var end=phase.GetEndProperty();
            if(iter.NextVisible(true))
                do
                {
                    if(SerializedProperty.EqualContents(iter,end))break;
                    if(iter.name is "阶段名" or "开场召唤" or "召唤点")continue;
                    bool sweep=phase.FindPropertyRelative("跃起扫射").boolValue;
                    if(iter.name=="孵化怪物"){HatchChoice(iter);continue;}
                    if(iter.name=="孵化仓移动速度")
                    {
                        EditorGUILayout.PropertyField(iter,new GUIContent("孵化仓移动速度（米/秒）",iter.tooltip));
                        iter.floatValue=Mathf.Max(0,iter.floatValue);
                        continue;
                    }
                    if(iter.name is "水柱覆盖率" or "反射体力门槛")
                    {
                        EditorGUILayout.PropertyField(iter,new GUIContent(iter.displayName+"（%）",iter.tooltip));
                        continue;
                    }
                    bool crossing=sweep && phase.FindPropertyRelative("跨船跃击").boolValue;
                    if(!crossing && iter.name=="跨船纵向偏移" || crossing && iter.name=="鲸体游动半程")continue;
                    if(!sweep && iter.name is ("跨船跃击" or "扫射半程" or "跃起高度" or "鲸体游动半程" or "落点半径"))continue;
                    if(sweep && iter.name is ("预警线最大纵向偏移" or "激光持续"))continue;
                    if(sweep && iter.name=="扫射半程"){DrawSweep(phase,iter);continue;}
                    if(sweep && iter.name=="破盾僵直")
                        EditorGUILayout.PropertyField(iter,new GUIContent("核心暴露时间","破盾后沿原轨迹走完剩余行程，期间可以用红枪击中独眼。"));
                    else EditorGUILayout.PropertyField(iter,true);
                }while(iter.NextVisible(false));
            EditorGUILayout.HelpBox("激光预警设置标识提前出现的秒数。预警和上浮同步倒计时，鲸鱼出水就开火。",MessageType.Info);
            if(phase.FindPropertyRelative("跃起扫射").boolValue)
            {
                if(phase.FindPropertyRelative("跨船跃击").boolValue)
                    EditorGUILayout.HelpBox("跨船时独眼持续对准圆阵，鲸首离中线控制起落距离，跃起高度控制抛物线顶点。破盾后沿原轨迹飞向对侧入海。",MessageType.Info);
                float seconds=phase.FindPropertyRelative("激光持续").floatValue;
                float distance=2*phase.FindPropertyRelative("扫射半程").floatValue;
                float speed=SweepSpeed(phase);
                float radius=phase.FindPropertyRelative("落点半径").floatValue;
                float stationary=Mathf.Min(seconds,2*radius/speed);
                var player=library ? library.玩家 : null;
                string reference=player ? $"全局持枪举盾步速 {player.持枪走跑蹲.x*player.举盾移速系数:0.###} 米/秒。" : "";
                EditorGUILayout.HelpBox($"{reference}圆阵每轮随机选方向，沿甲板移动 {distance:0.##} 米。原地接光每轮最多约 {stationary:0.##} 秒。落点半径决定接光范围，激光宽度决定光束粗细。",MessageType.Info);
            }
            serializedObject.ApplyModifiedProperties();
        }
    }
}
