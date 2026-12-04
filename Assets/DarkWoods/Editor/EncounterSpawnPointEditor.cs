using UnityEditor;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    [CustomEditor(typeof(EncounterSpawnPoint))]
    public class EncounterSpawnPointEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var trigger = serializedObject.FindProperty("生成时机");
            EditorGUILayout.PropertyField(trigger);
            if (trigger.enumValueIndex != 0)
            {
                string name = trigger.enumValueIndex == (int)EncounterSpawnPoint.Trigger.颜色门全开 ? "颜色门" : "区域验证门";
                var gate = serializedObject.FindProperty(name);
                EditorGUILayout.PropertyField(gate);
                if (!gate.objectReferenceValue) EditorGUILayout.HelpBox("请从当前关卡拖入要监听的门。", MessageType.Warning);
            }
            EditorGUILayout.PropertyField(serializedObject.FindProperty("怪物清单"), true);
            EditorGUILayout.HelpBox("每项生成一只怪物。可用局部偏移错开站位，倍率 1 表示使用原型数值。", MessageType.Info);
            serializedObject.ApplyModifiedProperties();
        }
    }
}
