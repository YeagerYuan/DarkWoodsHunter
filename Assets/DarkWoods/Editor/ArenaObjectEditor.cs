using UnityEditor;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    [CustomEditor(typeof(ArenaObject)), CanEditMultipleObjects]
    public class ArenaObjectEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var role = serializedObject.FindProperty("类型");
            EditorGUILayout.PropertyField(role);
            if (role.hasMultipleDifferentValues)
                EditorGUILayout.HelpBox("选中的物体类型一致时，可以一起编辑该类型的属性。", MessageType.Info);
            else
            {
                switch ((Role)role.intValue)
                {
                    case Role.怪物布设:
                        Draw("怪物", "波次", "生命覆写"); break;
                    case Role.弹射浮台:
                        Draw("同层落点", "换层落点", "层号", "飞行时间", "原地弹高", "补给刷新秒"); break;
                    case Role.弹药桌:
                        Draw("无限供应");
                        var unlimited = serializedObject.FindProperty("无限供应");
                        if (unlimited.hasMultipleDifferentValues || !unlimited.boolValue) Draw("红弹定量", "蓝弹定量");
                        break;
                    case Role.散落物资:
                        Draw("散落类型", "散落数量"); break;
                    case Role.搜索容器:
                        Draw("容器名称");
                        EditorGUILayout.HelpBox("在同一物体的「搜索容器」组件中配置初始物资。", MessageType.Info);
                        break;
                    case Role.武器拾取:
                        EditorGUILayout.HelpBox("示例武器在同一物体的 Sample Prop 组件中配置。", MessageType.Info);
                        break;
                }
            }
            serializedObject.ApplyModifiedProperties();
        }

        void Draw(params string[] fields)
        {
            foreach (var field in fields) EditorGUILayout.PropertyField(serializedObject.FindProperty(field));
        }
    }
}
