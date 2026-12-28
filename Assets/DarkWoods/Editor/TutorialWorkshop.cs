using System.Linq;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    public partial class DarkWoodsWorkshop
    {
        const int TutorialTab = 3;
        const string TutorialName = "新手教程关_巨构版";
        [SerializeField] string focusZone;
        [SerializeField] bool showAllZones = true;
        SonnyChapter chapter;
        Arena tutorialArena;
        BoxBoundsHandle box;

        void RefreshZones()
        {
            Repaint();
            SceneView.RepaintAll();
        }

        bool LoadTutorial()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.name != TutorialName) return false;
            if (!chapter) chapter = AssetDatabase.LoadAssetAtPath<SonnyChapter>(Root + "/Resources/Sonny.asset");
            if (!tutorialArena || tutorialArena.gameObject.scene != scene)
                tutorialArena = FindObjectsByType<Arena>(FindObjectsSortMode.None)
                    .FirstOrDefault(a => a.gameObject.scene == scene);
            return tutorialArena && chapter;
        }

        static string ZoneHint(string id, bool bound) => id switch
        {
            "风道" => bound ? "劈开第一道黑障后进入" : "破障后进入，或破障后 Z 超过 39",
            "密室" => bound ? "进入后提示找门" : "进入或靠近第二道黑障",
            "双枪" => "还需落地并看见至少一把枪",
            "弹药" => "补给台与背包教学",
            "通过" => "弹幕走廊后的急救教学",
            "直升机" => "到达塔顶触发战斗，清场并听完对白后按 F 登机",
            _ => "进入范围"
        };

        void TutorialPanel()
        {
            EditorGUILayout.LabelField("巨构序章  /  触发区", EditorStyles.boldLabel);
            if (SceneManager.GetActiveScene().name != TutorialName)
            {
                SceneButton("打开巨构新手关", Root + "/Scenes/" + TutorialName + ".unity");
                return;
            }
            if (!LoadTutorial())
            {
                EditorGUILayout.HelpBox("请检查当前场景的关卡规则和 Sonny.asset。", MessageType.Warning);
                return;
            }
            EditorGUILayout.HelpBox("从层级面板拖入「位置触发点」，或点「原位建点」沿用默认范围。选中点后按 W 移动，拖动框面调整大小。清空引用恢复默认范围。", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                showAllZones = GUILayout.Toggle(showAllZones, "显示全部区域");
                if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
                if (GUILayout.Button("定位对白")) EditorGUIUtility.PingObject(chapter.对话);
            }
            if (GUILayout.Button("定位停机坪主门与出生位置"))
            {
                Selection.activeGameObject = Resources.Load<GameObject>("停机坪主门");
                EditorGUIUtility.PingObject(Selection.activeGameObject);
            }
            var map = tutorialArena.GetComponent<SonnyRegions>();
            foreach (var zone in chapter.触发区)
            {
                var id = zone.事件;
                var point = map ? map.Find(id) : null;
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField("@" + id, EditorStyles.boldLabel, GUILayout.Width(75));
                        EditorGUILayout.LabelField(ZoneHint(id, point), EditorStyles.wordWrappedMiniLabel);
                    }
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUI.BeginChangeCheck();
                        var next = (PlayerRegion)EditorGUILayout.ObjectField(point, typeof(PlayerRegion), true);
                        if (EditorGUI.EndChangeCheck())
                        {
                            if (next && next.gameObject.scene != tutorialArena.gameObject.scene)
                                ShowNotification(new GUIContent("请拖入本关场景中的位置触发点"));
                            else
                            {
                                BindRegion(tutorialArena, id, next);
                                FocusZone(zone, next);
                                GUIUtility.ExitGUI();
                            }
                        }
                        if (GUILayout.Button("定位", GUILayout.Width(50))) FocusZone(zone, point);
                        if (point && GUILayout.Button(new GUIContent("解绑", "保留场景物体，恢复此步默认范围"), GUILayout.Width(50)))
                        {
                            BindRegion(tutorialArena, id, null);
                            FocusZone(zone, null);
                            GUIUtility.ExitGUI();
                        }
                    }
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (!point)
                        {
                            EditorGUILayout.LabelField("默认范围", EditorStyles.miniLabel, GUILayout.Width(65));
                            if (GUILayout.Button("原位建点")) CreatePoint(zone, false);
                            if (GUILayout.Button("视野放置")) CreatePoint(zone, true);
                        }
                        else
                        {
                            using var so = new SerializedObject(point);
                            var size = so.FindProperty("区域大小");
                            EditorGUILayout.LabelField("区域大小", GUILayout.Width(60));
                            EditorGUILayout.PropertyField(size, GUIContent.none);
                            if (so.ApplyModifiedProperties()) SceneView.RepaintAll();
                        }
                    }
                    if (point && !point.isActiveAndEnabled)
                        EditorGUILayout.HelpBox("位置触发点已禁用，此步无法触发。请启用或清空引用。", MessageType.Warning);
                }
            }
        }

        internal static void BindRegion(Arena arena, string id, PlayerRegion point)
        {
            var map = arena.GetComponent<SonnyRegions>();
            if (!map && !point) return;
            if (!map) map = Undo.AddComponent<SonnyRegions>(arena.gameObject);
            Undo.RecordObject(map, "绑定新手引导触发区");
            map.触发区.RemoveAll(e => e.事件 == id);
            if (point) map.触发区.Add(new SonnyRegions.Binding { 事件 = id, 位置触发点 = point });
            PrefabUtility.RecordPrefabInstancePropertyModifications(map);
        }

        void CreatePoint(SonnyChapter.Zone zone, bool atView)
        {
            var go = new GameObject("教学触发区 · " + zone.事件);
            var point = go.AddComponent<PlayerRegion>();
            point.区域大小 = zone.范围.size;
            if (atView) LevelKitEditor.PlaceAtSceneCenter(go);
            else
            {
                go.transform.position = zone.范围.center;
                Undo.RegisterCreatedObjectUndo(go, "原位创建教学触发区");
            }
            BindRegion(tutorialArena, zone.事件, point);
            FocusZone(zone, point);
            GUIUtility.ExitGUI();
        }

        void FocusZone(SonnyChapter.Zone zone, PlayerRegion point)
        {
            focusZone = zone.事件;
            var bounds = zone.范围;
            if (point)
            {
                Selection.activeGameObject = point.gameObject;
                EditorGUIUtility.PingObject(point);
                bounds = new Bounds(point.transform.position, Vector3.Scale(point.区域大小, point.transform.lossyScale));
                Tools.current = Tool.Move;
            }
            else Selection.activeGameObject = null;
            var view = SceneView.lastActiveSceneView;
            if (view) view.Frame(new Bounds(bounds.center, Vector3.one * Mathf.Max(4, bounds.size.magnitude * .75f)), false);
            RefreshZones();
        }

        void DrawTutorialZones(SceneView view)
        {
            if (tab != TutorialTab || Application.isPlaying || !LoadTutorial()) return;
            var map = tutorialArena.GetComponent<SonnyRegions>();
            var style = new GUIStyle(EditorStyles.helpBox) { fontStyle = FontStyle.Bold };
            foreach (var zone in chapter.触发区)
            {
                var point = map ? map.Find(zone.事件) : null;
                // 同一个场景点可服务多个步骤，只绘制一组拖动手柄。
                if (point && map.触发区.Find(e => e.位置触发点 == point).事件 != zone.事件) continue;
                bool selected = point && Selection.activeGameObject == point.gameObject;
                bool focus = selected || (!Selection.activeGameObject && focusZone == zone.事件);
                if (!showAllZones && !focus) continue;
                var center = point ? point.transform.position : zone.范围.center;
                var size = point ? point.区域大小 : zone.范围.size;
                var matrix = point ? point.transform.localToWorldMatrix : Matrix4x4.Translate(center);
                var color = focus ? new Color(1, .75f, .12f) : point ? Color.cyan : new Color(.45f, 1, .6f);
                using (new Handles.DrawingScope(color, matrix))
                {
                    Handles.DrawWireCube(Vector3.zero, size);
                    if (selected) ResizePoint(point, color);
                }
                if (Event.current.type != EventType.Repaint) continue;
                var label = point ? string.Join("  ", map.触发区.Where(e => e.位置触发点 == point).Select(e => "@" + e.事件))
                    : "@" + zone.事件 + "  · 默认";
                style.normal.textColor = color;
                Handles.Label(center + view.camera.transform.up * HandleUtility.GetHandleSize(center) * .55f, label, style);
            }
        }

        void ResizePoint(PlayerRegion point, Color color)
        {
            box ??= new BoxBoundsHandle();
            box.center = Vector3.zero;
            box.size = point.区域大小;
            box.SetColor(color);
            EditorGUI.BeginChangeCheck();
            box.DrawHandle();
            if (!EditorGUI.EndChangeCheck()) return;
            var t = point.transform;
            Undo.RecordObjects(new Object[] { point, t }, "调整教学触发区");
            t.position = t.TransformPoint(box.center);
            point.区域大小 = Vector3.Max(Vector3.one * .05f, box.size);
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            PrefabUtility.RecordPrefabInstancePropertyModifications(point);
            Repaint();
        }
    }
}
