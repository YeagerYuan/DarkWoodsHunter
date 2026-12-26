using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    [CustomPropertyDrawer(typeof(TokenAccess))]
    public sealed class TokenAccessDrawer : PropertyDrawer
    {
        static readonly string[] Names = { "工业核心", "守卫核心", "通讯核心" };
        static float Line => EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => Line * 3;

        public override void OnGUI(Rect rect, SerializedProperty property, GUIContent label)
        {
            var target = property.serializedObject.targetObject as Component;
            var row = new Rect(rect.x, rect.y, rect.width, EditorGUIUtility.singleLineHeight);
            EditorGUI.BeginProperty(rect, label, property);
            if (target && target.TryGetComponent<MonsterGate>(out var gate) && !gate.IsPrimary)
            {
                EditorGUI.HelpBox(rect, "次门沿用主门的信物门禁，请在主门设置。", MessageType.Info);
                EditorGUI.EndProperty();
                return;
            }
            var flags = property.FindPropertyRelative("所需信物");
            var consume = property.FindPropertyRelative("提交后扣除");
            EditorGUI.LabelField(row, "信物门禁 · 勾选的信物须全部提交", EditorStyles.boldLabel);
            row.y += Line;
            for (int i = 0; i < Names.Length; i++)
            {
                var col = new Rect(row.x + i * row.width / 3, row.y, row.width / 3, row.height);
                int bit = 1 << i;
                bool had = (flags.intValue & bit) != 0;
                if (EditorGUI.ToggleLeft(col, Names[i], had) != had) flags.intValue ^= bit;
            }
            row.y += Line;
            using (new EditorGUI.DisabledScope(flags.intValue == 0))
                consume.boolValue = EditorGUI.ToggleLeft(row, "提交后扣除（默认保留）", consume.boolValue);
            EditorGUI.EndProperty();
        }
    }

    public partial class DarkWoodsWorkshop
    {
        bool showTokens = true;
        void OnSelectionChange() => Repaint();

        static void LocateToken(Transform anchor, float range)
        {
            Selection.activeGameObject = anchor.gameObject;
            EditorGUIUtility.PingObject(anchor.gameObject);
            if (SceneView.lastActiveSceneView)
                SceneView.lastActiveSceneView.Frame(new Bounds(anchor.position,Vector3.one * range),false);
        }

        void TokenPanel()
        {
            var scene = SceneManager.GetActiveScene();
            var port = FindObjectsByType<HypnosPort>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(p => p.gameObject.scene == scene);
            var selected = Selection.activeGameObject;
            if (!selected || selected.scene != scene) selected = null;
            var passage = selected ? selected.GetComponentInParent<PassageDoor>(true) : null;
            var color = selected ? selected.GetComponentInParent<ColorGate>(true) : null;
            if (!port && !passage && !color) return;
            showTokens = EditorGUILayout.Foldout(showTokens,"首领信物与门禁",true,EditorStyles.foldoutHeader);
            if (!showTokens) return;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (port)
                {
                    EditorGUILayout.LabelField("首领死亡后掉落 · 移动场景里的信物即可调整位置", EditorStyles.wordWrappedLabel);
                    var so = new SerializedObject(port);
                    void Row(string key, Item item)
                    {
                        var field = so.FindProperty(key);
                        var point = field.objectReferenceValue as ArenaObject;
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            EditorGUILayout.LabelField(item.Label(), GUILayout.MinWidth(123));
                            if (point)
                            {
                                if (GUILayout.Button("定位",GUILayout.Width(56))) LocateToken(point.transform,2f);
                                if (GUILayout.Button("移至视野中心",GUILayout.Width(113)))
                                {
                                    Undo.RecordObject(point.transform,"调整首领信物掉落点");
                                    LevelKitEditor.SnapToSceneCenter(point.gameObject);
                                    PrefabUtility.RecordPrefabInstancePropertyModifications(point.transform);
                                    Selection.activeGameObject = point.gameObject;
                                }
                            }
                            else if (GUILayout.Button("在视野中心新建掉落点",GUILayout.Width(172)))
                            {
                                var obj = LevelKitEditor.PlacePrefab(Root+"/Prefabs/关卡物资/"+item.Label()+".prefab");
                                if (obj) field.objectReferenceValue = obj.GetComponent<ArenaObject>();
                            }
                        }
                        if (point && (point.gameObject.scene!=scene || point.类型!=Role.散落物资 || point.LooseKind!=item))
                            EditorGUILayout.HelpBox("掉落点与道具不匹配，请在通路与战斗组件修正。",MessageType.Warning);
                    }
                    Row(nameof(HypnosPort.工业核心掉落点),Item.巴贝奇的工业核心);
                    Row(nameof(HypnosPort.守卫核心掉落点),Item.利维坦的守卫核心);
                    Row(nameof(HypnosPort.通讯核心掉落点),Item.赫尔墨斯的通讯核心);
                    so.ApplyModifiedProperties();
                }
                if (passage && passage.TryGetComponent<MonsterGate>(out var group) && !group.IsPrimary && group.Primary)
                {
                    passage = group.Primary.GetComponent<PassageDoor>();
                    EditorGUILayout.LabelField("已选中次门，以下设置会应用到整组门。", EditorStyles.wordWrappedLabel);
                }
                if (passage && !passage.左扇 && !passage.右扇)
                    EditorGUILayout.HelpBox("此处只控制战斗，没有门扇。请选中实际通行的门。", MessageType.Info);
                else if (passage || color)
                {
                    Component door = passage ? (Component)passage : color;
                    EditorGUILayout.LabelField("当前门 · " + door.name);
                    var rules = new SerializedObject(door);
                    EditorGUILayout.PropertyField(rules.FindProperty("信物门禁"),true);
                    rules.ApplyModifiedProperties();
                    EditorGUILayout.HelpBox("不勾选沿用原规则。先满足战斗、开关或剧情条件，再靠近按 F。扣除只发生一次，注意为后面的门预留信物。",MessageType.None);
                }
                else EditorGUILayout.HelpBox("选中双扇门、怪物门、上滑闸或颜色门，设置通行所需的信物。",MessageType.None);
            }
        }
    }
}
