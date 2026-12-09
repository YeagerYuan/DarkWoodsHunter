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
            PlaceAtSceneCenter(root);
        }
        [MenuItem("GameObject/极性关卡/岩浆地块", false, 13)] public static void LavaTile() => PlacePrefab("Assets/DarkWoods/Game/Prefabs/陷阱机关/岩浆地块.prefab");
        [MenuItem("GameObject/极性关卡/地刺地块", false, 14)] public static void SpikeTile() => PlacePrefab("Assets/DarkWoods/Game/Prefabs/陷阱机关/地刺地块.prefab");
        [MenuItem("GameObject/极性关卡/移动锤", false, 15)] public static void Hammer() => PlacePrefab("Assets/DarkWoods/Game/Prefabs/陷阱机关/移动锤.prefab");
        [MenuItem("GameObject/极性关卡/停机坪大厦", false, 16)] public static void HelipadBuilding() => PlacePrefab("Assets/DarkWoods/prefab/停机坪大厦.prefab");
        [MenuItem("GameObject/极性关卡/直升机", false, 17)] public static void Helicopter() => PlacePrefab("Assets/DarkWoods/prefab/直升机.prefab");
        [MenuItem("GameObject/极性关卡/升降梯", false, 18)] public static void Elevator() => PlacePrefab("Assets/DarkWoods/prefab/升降梯.prefab");
        [MenuItem("GameObject/极性关卡/将选中物体设为滑铲表面", false, 20)] public static void Surface()
        {
            foreach (var obj in Selection.gameObjects)
            {
                if (!obj.GetComponentInChildren<Collider>() && obj.GetComponent<MeshFilter>()) Undo.AddComponent<MeshCollider>(obj);
                if (!obj.TryGetComponent<SlideSurface>(out _)) Undo.AddComponent<SlideSurface>(obj);
            }
        }
        [MenuItem("GameObject/极性关卡/将选中物体设为滑铲表面", true)]
        static bool CanSurface() => Selection.activeGameObject && !EditorUtility.IsPersistent(Selection.activeGameObject);

        [MenuItem("GameObject/极性关卡/将选中物体移至视野中心", false, 21)]
        public static void MoveSelectionToCenter()
        {
            foreach (var obj in Selection.gameObjects)
            {
                if (EditorUtility.IsPersistent(obj)) continue;
                Undo.RecordObject(obj.transform, "移至视野中心");
                SnapToSceneCenter(obj);
            }
        }
        [MenuItem("GameObject/极性关卡/将选中物体移至视野中心", true)]
        static bool CanMoveSelection() => Selection.activeGameObject && !EditorUtility.IsPersistent(Selection.activeGameObject);

        public static GameObject PlacePrefab(string assetPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (!prefab) { Debug.LogWarning("未找到预制体: " + assetPath); return null; }
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PlaceAtSceneCenter(obj);
            return obj;
        }

        public static Vector3 SceneCenterPosition(out bool snapped, float fallbackDistance = 5f)
        {
            snapped = false;
            var view = SceneView.lastActiveSceneView;
            if (!view && SceneView.sceneViews.Count > 0) view = SceneView.sceneViews[0] as SceneView;
            if (!view || !view.camera) return Vector3.zero;

            var cam = view.camera.transform;
            var ray = new Ray(cam.position, cam.forward);

            object meshHit = HandleUtility.RaySnap(ray);
            if (meshHit is RaycastHit snap && snap.distance >= 0.4f && snap.distance <= 28f)
            {
                snapped = true;
                return snap.point;
            }
            if (Physics.Raycast(ray, out var physHit, 28f, ~0, QueryTriggerInteraction.Ignore) && physHit.distance >= 0.4f)
            {
                snapped = true;
                return physHit.point;
            }
            var ground = new Plane(Vector3.up, Vector3.zero);
            if (ground.Raycast(ray, out float enter) && enter >= 1.2f && enter <= 18f)
            {
                snapped = true;
                return ray.GetPoint(enter);
            }
            return cam.position + cam.forward * fallbackDistance;
        }

        public static void SnapToSceneCenter(GameObject obj, float fallbackDistance = 5f)
        {
            if (!obj) return;
            Vector3 target = SceneCenterPosition(out bool snapped, fallbackDistance);
            obj.transform.position = target;
            if (!snapped) return;

            var renderers = obj.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = default;
            bool hasBounds = false;
            foreach (var r in renderers)
            {
                if (!r) continue;
                if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
                else bounds.Encapsulate(r.bounds);
            }
            if (!hasBounds)
            {
                var cols = obj.GetComponentsInChildren<Collider>(true);
                foreach (var c in cols)
                {
                    if (!c) continue;
                    if (!hasBounds) { bounds = c.bounds; hasBounds = true; }
                    else bounds.Encapsulate(c.bounds);
                }
            }
            if (hasBounds)
            {
                float lift = target.y - bounds.min.y;
                obj.transform.position = target + Vector3.up * lift;
            }
        }

        public static void PlaceAtSceneCenter(GameObject obj)
        {
            SnapToSceneCenter(obj);
            Undo.RegisterCreatedObjectUndo(obj, "放置" + obj.name);
            Selection.activeGameObject = obj;
        }
        static void Place(GameObject obj) => PlaceAtSceneCenter(obj);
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
