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
                .FirstOrDefault(g => g && g.gameObject.scene == point.gameObject.scene && g.绑定的出生点 != null && g.绑定的出生点.Contains(point));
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
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var gate = (MonsterGate)target;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("遭遇启动条件"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("绑定的出生点"), true);

            int maxBound = 0;
            if (gate.绑定的出生点 != null)
                foreach (var p in gate.绑定的出生点)
                    if (p) maxBound = Mathf.Max(maxBound, p.MaxWave);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("添加并绑定新怪物出生点"))
            {
                var obj = new GameObject("怪物出生点");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(obj, gate.gameObject.scene);
                var sp = obj.AddComponent<EncounterSpawnPoint>();
                var db = AssetDatabase.LoadAssetAtPath<GameLibrary>("Assets/DarkWoods/Game/游戏资源.asset");
                if (db) sp.怪物清单[0].怪物类型 = db.Get("DA_Drone_Standard");
                sp.怪物清单[0].所属波次 = Mathf.Max(1, gate.波次.Count);
                LevelKitEditor.PlaceAtSceneCenter(obj);
                Undo.RecordObject(gate, "绑定怪物出生点");
                gate.绑定的出生点.Add(sp);
                EditorUtility.SetDirty(gate);
            }
            if (maxBound > gate.波次.Count && GUILayout.Button($"同步波次至 {maxBound} 波"))
            {
                Undo.RecordObject(gate, "同步波次数量");
                while (gate.波次.Count < maxBound)
                    gate.波次.Add(new GateWave { 名称 = $"第 {gate.波次.Count + 1} 波" });
                EditorUtility.SetDirty(gate);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.PropertyField(serializedObject.FindProperty("波次"), true);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("骷髅标志"));

            if (gate.TotalWaves > 0)
                EditorGUILayout.HelpBox($"当前共 {gate.TotalWaves} 波遭遇，全部清空后骷髅消失、按 F 开门。", MessageType.Info);
            else
                EditorGUILayout.HelpBox("请绑定怪物出生点（并在出生点配置所属波次与怪物），或在下方添加波次。", MessageType.Warning);

            serializedObject.ApplyModifiedProperties();
        }
    }
}
