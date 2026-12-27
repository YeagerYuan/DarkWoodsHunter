using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    [CustomEditor(typeof(EncounterSpawnPoint))]
    public class EncounterSpawnPointEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var point=(EncounterSpawnPoint)target;
            EditorGUILayout.HelpBox("此物体只标记位置和朝向。请在主门的怪物清单中指定出生位置。",MessageType.Info);
            foreach(var gate in Object.FindObjectsByType<MonsterGate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if(!gate.IsPrimary || gate.gameObject.scene!=point.gameObject.scene)continue;
                if(!gate.绑定的出生点.Contains(point) && !gate.波次.Any(w=>w.怪物清单.Any(g=>g.出生位置==point.transform)))continue;
                if(GUILayout.Button("选中主门 · "+gate.name))Selection.activeGameObject=gate.gameObject;
            }
        }
    }

    [CustomEditor(typeof(MonsterGate))]
    public class MonsterGateEditor : Editor
    {
        internal static void Fields(SerializedObject so, params string[] fields)
        {
            so.Update();
            foreach (var name in fields)
                EditorGUILayout.PropertyField(so.FindProperty(name), true);
            so.ApplyModifiedProperties();
        }

        void DrawMain(MonsterGate gate)
        {
            // 嵌套的波次和怪物清单需要跨事件复用同一份序列化对象，避免重绘时重复生成输入控件。
            var so = serializedObject;
            so.Update();
            var condition = so.FindProperty("遭遇启动条件");
            var kind = condition.FindPropertyRelative("条件");
            EditorGUILayout.PropertyField(kind, new GUIContent("遭遇启动条件"));
            switch ((EncounterSignal)kind.enumValueIndex)
            {
                case EncounterSignal.普通门或怪物门全开:
                case EncounterSignal.普通门或怪物门关闭:
                    EditorGUILayout.PropertyField(condition.FindPropertyRelative("双扇门")); break;
                case EncounterSignal.进入位置区域:
                    EditorGUILayout.PropertyField(condition.FindPropertyRelative("位置触发点")); break;
                case EncounterSignal.颜色门全开:
                    EditorGUILayout.PropertyField(condition.FindPropertyRelative("颜色门")); break;
            }
            so.ApplyModifiedProperties();
            Fields(so, "通关自动开门", "等待外部达成", "战区中心", "同点让位距离", "同点最长等待", "波次", "骷髅标志");

            if (gate.等待外部达成)
                EditorGUILayout.HelpBox("末波清空后还需等待训练达成。空波也会等待。", MessageType.Info);
            if (gate.波次.Any(w => w.开始条件.条件 == EncounterSignal.外部调用))
                EditorGUILayout.HelpBox("外部调用只用于启动遭遇，请给波次选择自动或门、区域条件。", MessageType.Error);
            var reward = gate.Reward;
            if (!reward)
            {
                if (GUILayout.Button("添加通关宝箱")) Undo.AddComponent<EncounterReward>(gate.gameObject);
            }
            else
            {
                EditorGUILayout.LabelField("通关宝箱", EditorStyles.boldLabel);
                Fields(new SerializedObject(reward), "宝箱预制体", "奖励点", "掉落物");
                string error = reward.ConfigurationError();
                if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
                if (!reward.奖励点 && GUILayout.Button("在视野中心放置奖励点"))
                {
                    var anchor = new GameObject("奖励点");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(anchor, gate.gameObject.scene);
                    LevelKitEditor.PlaceAtSceneCenter(anchor);
                    Undo.RecordObject(reward, "绑定奖励点");
                    reward.奖励点 = anchor.transform;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(reward);
                }
            }
        }

        public override void OnInspectorGUI()
        {
            var gate = (MonsterGate)target;
            GateDebugLaunch.Draw(gate);
            Fields(serializedObject, "角色");
            if(gate.IsPrimary)Fields(serializedObject,"调试落点");
            if (!gate.IsPrimary) Fields(serializedObject, "主门");
            string error = gate.BindingError();
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            var door = gate.GetComponent<PassageDoor>();
            if (door) Fields(new SerializedObject(door), "左扇", "右扇", "单扇行程", "开关用时", "上滑闸", "下沉闸");
            if (!gate.IsPrimary)
            {
                if (gate.绑定的出生点.Count > 0 || gate.波次.Count > 0 || gate.GetComponent<EncounterReward>())
                    EditorGUILayout.HelpBox("次门不控制战斗和奖励。请在主门配置怪物清单。", MessageType.Warning);
                if (gate.Primary && GUILayout.Button("选中主门")) Selection.activeGameObject = gate.Primary.gameObject;
                return;
            }
            DrawMain(gate);
            if(gate.HasLegacyRoster && !gate.波次.Any(w=>w.怪物清单.Count>0))
            {
                EditorGUILayout.HelpBox("检测到旧出生点清单。导入后在本门统一配置，导入操作可撤销。",MessageType.Warning);
                if(GUILayout.Button("将旧清单迁入主门"))
                {
                    Undo.RecordObject(gate,"迁入主门波次");
                    gate.ImportLegacyRoster();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(gate);
                    GUIUtility.ExitGUI();
                }
            }
            if(GUILayout.Button("放置出生位置标记"))
            {
                var obj=new GameObject("出生位置");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(obj,gate.gameObject.scene);
                obj.AddComponent<EncounterSpawnPoint>();
                LevelKitEditor.PlaceAtSceneCenter(obj);
                Selection.activeGameObject=gate.gameObject;
                EditorGUIUtility.PingObject(obj);
            }
            if (gate.TryGetComponent<RoadTraining>(out var road) && road.主门 == gate && road.波次 != null)
            {
                EditorGUILayout.LabelField($"道路训练共 {road.波次.Length} 波",EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("车辆、出场顺序和间歇在同一物体的「道路训练」中设置。主门只接收整段训练完成信号。",MessageType.Info);
                return;
            }
            EditorGUILayout.LabelField($"共 {gate.TotalWaves} 波",EditorStyles.boldLabel);
            for(int i=0;i<gate.TotalWaves;i++)
            {
                var wave=gate.波次[i];
                int count=wave.怪物清单.Where(g=>g.怪物).Sum(g=>g.数量);
                EditorGUILayout.LabelField($"第 {i+1} 波 · {wave.名称}    {count} 只");
                if(wave.怪物清单.Any(g=>!g.怪物))
                    EditorGUILayout.HelpBox("未指定原型的项目不会生成怪物。",MessageType.Warning);
            }
        }
    }
}
