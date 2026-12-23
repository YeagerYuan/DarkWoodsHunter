using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    [CustomEditor(typeof(EncounterSpawnPoint))]
    public class EncounterSpawnPointEditor : Editor
    {
        MonsterGate FindOwnerGate(EncounterSpawnPoint point)
        {
            if (!point) return null;
            return Object.FindObjectsByType<MonsterGate>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(g => g && g.IsPrimary && g.gameObject.scene == point.gameObject.scene && g.绑定的出生点 != null && g.绑定的出生点.Contains(point));
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var point = (EncounterSpawnPoint)target;
            var owner = FindOwnerGate(point);
            if (owner)
            {
                EditorGUILayout.HelpBox($"已绑定至怪物门「{owner.name}」。由该门控制各波触发条件，本出生点按每项的「所属波次」刷怪。", MessageType.Info);
                if (GUILayout.Button("选中所属怪物门")) Selection.activeGameObject = owner.gameObject;
            }
            else
            {
                var trigger = serializedObject.FindProperty("生成时机");
                EditorGUILayout.PropertyField(trigger);
                if (trigger.enumValueIndex != 0)
                {
                    string name = trigger.enumValueIndex == (int)EncounterSpawnPoint.Trigger.颜色门全开 ? "颜色门" : "区域验证门";
                    var gate = serializedObject.FindProperty(name);
                    EditorGUILayout.PropertyField(gate);
                    if (!gate.objectReferenceValue) EditorGUILayout.HelpBox("请从当前关卡拖入要监听的门。", MessageType.Warning);
                }
            }
            EditorGUILayout.PropertyField(serializedObject.FindProperty("怪物清单"), true);
            EditorGUILayout.HelpBox("每项生成一只怪物，可单独配置所属波次、颜色、局部偏移、倍率与出生僵直。", MessageType.None);
            serializedObject.ApplyModifiedProperties();
        }

        void OnSceneGUI()
        {
            var point = (EncounterSpawnPoint)target;
            if (!point || point.怪物清单 == null) return;
            foreach (var entry in point.怪物清单)
            {
                if (entry == null) continue;
                Vector3 p = point.transform.position + point.transform.rotation * entry.局部偏移 + Vector3.up * 0.5f;
                string mobName = entry.怪物类型 ? entry.怪物类型.名称 : "未指定";
                Handles.Label(p, $"第{Mathf.Max(1, entry.所属波次)}波 · {mobName}");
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

        internal static void DrawMain(MonsterGate gate)
        {
            var so = new SerializedObject(gate);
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
            Fields(so, "通关自动开门", "等待外部达成", "战区中心", "绑定的出生点", "波次", "骷髅标志");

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
            Fields(serializedObject, "角色");
            if (!gate.IsPrimary) Fields(serializedObject, "主门");
            string error = gate.BindingError();
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            var door = gate.GetComponent<PassageDoor>();
            if (door) Fields(new SerializedObject(door), "左扇", "右扇", "单扇行程", "开关用时", "上滑闸", "下沉闸");
            if (!gate.IsPrimary)
            {
                if (gate.绑定的出生点.Count > 0 || gate.波次.Count > 0 || gate.GetComponent<EncounterReward>())
                    EditorGUILayout.HelpBox("次门忽略原有战斗和奖励数据。切换角色前请将出生点交给主门。", MessageType.Warning);
                if (gate.Primary && GUILayout.Button("选中主门")) Selection.activeGameObject = gate.Primary.gameObject;
                return;
            }
            DrawMain(gate);
            int maxBound = gate.绑定的出生点.Where(p => p).Select(p => p.MaxWave).DefaultIfEmpty().Max();
            if (GUILayout.Button("添加并绑定新怪物出生点"))
            {
                var obj = new GameObject("怪物出生点");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(obj, gate.gameObject.scene);
                var sp = obj.AddComponent<EncounterSpawnPoint>();
                var db = AssetDatabase.LoadAssetAtPath<GameLibrary>("Assets/DarkWoods/Game/游戏资源.asset");
                if (db) sp.怪物清单[0].怪物类型 = db.Get("DA_Drone_Standard");
                sp.怪物清单[0].所属波次 = Mathf.Max(1, gate.TotalWaves);
                LevelKitEditor.PlaceAtSceneCenter(obj);
                Undo.RecordObject(gate, "绑定怪物出生点");
                gate.绑定的出生点.Add(sp);
                PrefabUtility.RecordPrefabInstancePropertyModifications(gate);
            }
            if (maxBound > gate.波次.Count && GUILayout.Button($"同步波次至 {maxBound} 波"))
            {
                Undo.RecordObject(gate, "同步波次数量");
                while (gate.波次.Count < maxBound)
                    gate.波次.Add(new GateWave { 名称 = $"第 {gate.波次.Count + 1} 波" });
                PrefabUtility.RecordPrefabInstancePropertyModifications(gate);
            }
            EditorGUILayout.LabelField($"共 {gate.TotalWaves} 波 · 按出生点配置", EditorStyles.boldLabel);
            foreach (var point in gate.绑定的出生点.Where(p => p).Distinct())
            {
                EditorGUILayout.LabelField(point.name, EditorStyles.boldLabel);
                foreach (var group in point.怪物清单.Where(e => e.怪物类型).GroupBy(e => (e.所属波次,e.怪物类型)))
                {
                    int count = group.Count();
                    int wanted = Mathf.Clamp(EditorGUILayout.DelayedIntField(
                        $"第 {group.Key.所属波次} 波 · {group.Key.怪物类型.名称} 数量", count), 0, Mathf.Max(64, count));
                    if (wanted == count) continue;
                    DarkWoodsWorkshop.ResizeGroup(point,group.Key.所属波次,group.Key.怪物类型,wanted);
                    GUIUtility.ExitGUI();
                }
                Fields(new SerializedObject(point), "怪物清单");
            }
        }
    }
}
