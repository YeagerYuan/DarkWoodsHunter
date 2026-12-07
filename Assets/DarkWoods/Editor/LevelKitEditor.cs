using UnityEditor;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    public static class LevelKitEditor
    {
        [MenuItem("GameObject/极性关卡/普通双扇门", false, 10)] public static void Door() => CreateDoor(false);
        [MenuItem("GameObject/极性关卡/怪物门", false, 11)] public static void MonsterDoor() => CreateDoor(true);
        [MenuItem("GameObject/极性关卡/位置触发点", false, 12)] public static void Region()
        {
            var root = new GameObject("位置触发点");
            root.AddComponent<PlayerRegion>();
            Place(root);
        }
        [MenuItem("GameObject/极性关卡/将选中物体设为滑铲表面", false, 13)] public static void Surface()
        {
            foreach (var obj in Selection.gameObjects)
            {
                if (!obj.GetComponentInChildren<Collider>() && obj.GetComponent<MeshFilter>()) Undo.AddComponent<MeshCollider>(obj);
                if (!obj.TryGetComponent<SlideSurface>(out _)) Undo.AddComponent<SlideSurface>(obj);
            }
        }
        [MenuItem("GameObject/极性关卡/将选中物体设为滑铲表面", true)]
        static bool CanSurface() => Selection.activeGameObject && !EditorUtility.IsPersistent(Selection.activeGameObject);
        static void Place(GameObject obj)
        {
            if (SceneView.lastActiveSceneView) obj.transform.position = SceneView.lastActiveSceneView.pivot;
            Undo.RegisterCreatedObjectUndo(obj, "放置" + obj.name);
            Selection.activeGameObject = obj;
        }
        static GameObject Part(Transform parent, string name, Vector3 local, Vector3 scale, bool solid)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name; obj.transform.SetParent(parent, false); obj.transform.localPosition = local; obj.transform.localScale = scale;
            string material = !solid ? "Ivory" : name.Contains("门扇") ? "Slate" : "Steel";
            obj.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/DarkWoods/Game/Materials/Game/Polarity/Materials/MI_" + material + ".mat");
            if (!solid) Object.DestroyImmediate(obj.GetComponent<Collider>());
            return obj;
        }
        static void CreateDoor(bool monster)
        {
            var root = new GameObject(monster ? "怪物门" : "普通双扇门");
            var d = root.AddComponent<PassageDoor>();
            for (int side = -1; side <= 1; side += 2)
            {
                var panel = Part(root.transform, side < 0 ? "左门扇" : "右门扇", new Vector3(side * .75f, 1.45f, 0), new Vector3(1.5f, 2.9f, .26f), true);
                if (side < 0) d.左扇 = panel.transform; else d.右扇 = panel.transform;
                Part(root.transform,"门框",new Vector3(side * 1.65f, 1.5f, 0), new Vector3(.3f, 3, .44f), true);
            }
            Part(root.transform, "门楣", new Vector3(0, 3, 0), new Vector3(3.6f,.23f,.46f), true);
            if (monster)
            {
                var gate = root.AddComponent<MonsterGate>();
                var skull = new GameObject("锁定骷髅");
                skull.transform.SetParent(root.transform, false); skull.transform.localPosition = Vector3.up * 2.05f;
                gate.骷髅标志 = skull;
                // Open eye sockets are formed by the spaces between the brow, cheeks and nose.
                Part(skull.transform, "眉骨", Vector3.up * .2f, new Vector3(.52f,.19f,.37f), false);
                foreach (int side in new[] {-1, 1})
                {
                    Part(skull.transform, "颧骨", new Vector3(side * .22f,.025f,0), new Vector3(.09f,.22f,.37f), false);
                    Part(skull.transform, "颌骨", new Vector3(side * .13f,-.09f,0), new Vector3(.2f,.09f,.37f), false);
                    Part(skull.transform, "獠牙", new Vector3(side * .12f,-.18f,0), new Vector3(.055f,.13f,.37f), false);
                }
                Part(skull.transform, "鼻梁", Vector3.up * .035f, new Vector3(.07f,.17f,.37f), false);
            }
            Place(root);
        }
    }

    [CustomPropertyDrawer(typeof(WaveCondition))]
    public class WaveConditionDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty p, GUIContent label)
            => (EditorGUIUtility.singleLineHeight + 2) * (p.FindPropertyRelative("条件").enumValueIndex == 0 ? 1 : 2);
        public override void OnGUI(Rect rect, SerializedProperty p, GUIContent label)
        {
            EditorGUI.BeginProperty(rect, label, p);
            rect.height = EditorGUIUtility.singleLineHeight;
            var condition = p.FindPropertyRelative("条件");
            EditorGUI.PropertyField(rect, condition, label);
            int kind = condition.enumValueIndex;
            if (kind != 0)
            {
                rect.y += rect.height + 2;
                string source = kind == 3 ? "位置触发点" : kind == 4 ? "颜色门" : "双扇门";
                EditorGUI.PropertyField(rect, p.FindPropertyRelative(source));
            }
            EditorGUI.EndProperty();
        }
    }
}
