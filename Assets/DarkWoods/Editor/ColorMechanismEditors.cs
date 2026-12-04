using UnityEditor;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    [CustomEditor(typeof(ColorGate))]
    public class ColorGateEditor : Editor
    {
        void OnSceneGUI()
        {
            var gate = (ColorGate)target;
            if (Application.isPlaying || !gate.MovingPart || gate.开门路径 == null) return;
            var origin = gate.MovingPart.localPosition;
            var previous = gate.transform.TransformPoint(origin);
            Handles.color = Effects.Polar((int)gate.颜色);
            for (int i = 0; i < gate.开门路径.Length; i++)
            {
                var world = gate.transform.TransformPoint(origin + gate.开门路径[i]);
                Handles.DrawDottedLine(previous, world, 4);
                Handles.Label(world, "开门路径 " + (i + 1));
                EditorGUI.BeginChangeCheck();
                var moved = Handles.PositionHandle(world, gate.transform.rotation);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(gate,"调整开门路径");
                    gate.开门路径[i] = gate.transform.InverseTransformPoint(moved) - origin;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(gate);
                    EditorUtility.SetDirty(gate);
                }
                previous = world;
            }
        }
    }

    [CustomEditor(typeof(ColorSwitch))]
    public class ColorSwitchEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var button = (ColorSwitch)target;
            if (button.绑定门 == null || button.绑定门.Length == 0)
                EditorGUILayout.HelpBox("将场景中的同色门拖到「绑定门」列表。", MessageType.Info);
            else foreach (var gate in button.绑定门)
            {
                if (!gate || gate.颜色 != button.颜色 || gate.gameObject.scene != button.gameObject.scene)
                {
                    EditorGUILayout.HelpBox("列表含空项、异色门或非本场景的门，这些项不会响应。",MessageType.Warning);
                    break;
                }
            }
        }
    }
}
