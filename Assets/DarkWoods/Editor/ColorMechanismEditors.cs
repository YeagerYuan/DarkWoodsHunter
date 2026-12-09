using System.Linq;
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
                    Undo.RecordObject(gate, "调整开门路径");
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
            bool hasGate = button.绑定门 != null && button.绑定门.Length > 0;
            bool hasElevDirect = button.绑定升降梯 != null && button.绑定升降梯.Length > 0;
            var boundByElev = Object.FindObjectsByType<Elevator>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(e => e && e.gameObject.scene == button.gameObject.scene && e.IsBoundTo(button)).ToArray();

            if (boundByElev.Length > 0)
                EditorGUILayout.HelpBox($"已被 {boundByElev.Length} 台升降梯绑定：{string.Join("、", boundByElev.Select(e => e.name))}。", MessageType.Info);

            if (!hasGate && !hasElevDirect && boundByElev.Length == 0)
                EditorGUILayout.HelpBox("将场景中的同色门拖到「绑定门」，或拖入「绑定升降梯」（也可在升降梯的「绑定按钮」里绑定本按钮）。", MessageType.Info);
            else if (hasGate)
            {
                foreach (var gate in button.绑定门)
                {
                    if (!gate || gate.颜色 != button.颜色 || gate.gameObject.scene != button.gameObject.scene)
                    {
                        EditorGUILayout.HelpBox("「绑定门」含空项、异色门或非本场景的门，这些项不会响应。", MessageType.Warning);
                        break;
                    }
                }
            }
        }
    }

    [CustomEditor(typeof(Elevator))]
    public class ElevatorEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var elev = (Elevator)target;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("快捷配套按钮（生成在视野中心并自动绑定）", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("添加配套红色按钮")) SpawnAndBindButton(elev, "红色按钮");
            if (GUILayout.Button("添加配套蓝色按钮")) SpawnAndBindButton(elev, "蓝色按钮");
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.HelpBox("玩家走上平台会自动上升；射击绑定的同色红/蓝按钮可在顶/底切换升降，运行中自动忽略；下降时遇下方玩家会无伤穿过。", MessageType.Info);
        }

        static void SpawnAndBindButton(Elevator elev, string prefabName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/DarkWoods/Game/Prefabs/颜色机关/{prefabName}.prefab");
            if (!prefab) { Debug.LogWarning("未找到按钮预制体: " + prefabName); return; }
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, elev.gameObject.scene);
            LevelKitEditor.PlaceAtSceneCenter(obj);
            var sw = obj.GetComponent<ColorSwitch>();
            if (sw)
            {
                Undo.RecordObject(elev, "绑定升降梯按钮");
                elev.绑定按钮.Add(sw);
                EditorUtility.SetDirty(elev);
            }
        }

        void OnSceneGUI()
        {
            var elev = (Elevator)target;
            if (Application.isPlaying) return;
            Transform plat = elev.移动平台 ? elev.移动平台 : elev.transform;
            Vector3 bottom = plat.position;
            Vector3 top = bottom + elev.transform.up * Mathf.Max(0.5f, elev.上升高度);

            Handles.color = new Color(0.2f, 0.85f, 1f);
            Handles.DrawDottedLine(bottom, top, 4f);
            Handles.Label(top + Vector3.up * 0.45f, $"升降梯顶点 (+{elev.上升高度:0.##}m)");

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.PositionHandle(top, elev.transform.rotation);
            if (EditorGUI.EndChangeCheck())
            {
                float newH = Mathf.Max(0.5f, Vector3.Dot(moved - bottom, elev.transform.up));
                Undo.RecordObject(elev, "调整升降梯高度");
                elev.上升高度 = newH;
                PrefabUtility.RecordPrefabInstancePropertyModifications(elev);
                EditorUtility.SetDirty(elev);
            }
        }
    }
}
