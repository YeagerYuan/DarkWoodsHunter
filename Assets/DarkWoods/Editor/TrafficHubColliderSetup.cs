using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    [InitializeOnLoad]
    public static class TrafficHubColliderSetup
    {
        const string TargetScenePath = "Assets/DarkWoods/Game/Scenes/交通中心.unity";
        const string TargetRootName = "PFB_TrafficHub_Intersection";
        const string SetupVersionKey = "DarkWoods.TrafficHubColliders.Version";
        const int CurrentSetupVersion = 1;

        static TrafficHubColliderSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying || EditorApplication.isUpdating || EditorApplication.isCompiling) return;
                if (!File.Exists(TargetScenePath)) return;
                if (EditorPrefs.GetInt(SetupVersionKey, 0) >= CurrentSetupVersion) return;

                if (ApplyToTrafficHubScene())
                    EditorPrefs.SetInt(SetupVersionKey, CurrentSetupVersion);
            };
        }

        [MenuItem("工具/关卡工具/为交通中心场景添加碰撞体")]
        public static void ApplyToTrafficHubSceneMenu()
        {
            if (ApplyToTrafficHubScene())
                EditorPrefs.SetInt(SetupVersionKey, CurrentSetupVersion);
        }

        [MenuItem("工具/关卡工具/为选中物体批量添加碰撞体（跳过贴花）")]
        public static void ApplyToSelectionMenu()
        {
            var selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0)
            {
                Debug.LogWarning("[TrafficHubColliderSetup] 请先在 Hierarchy 中选中需要添加碰撞体的场景物体或根节点。");
                return;
            }

            int added = 0;
            int skippedDecals = 0;
            int alreadyHas = 0;
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("批量添加网格碰撞体");
            int undoGroup = Undo.GetCurrentGroup();

            foreach (var root in selected)
            {
                if (!root) continue;
                AddCollidersUnder(root.transform, useUndo: true, ref added, ref skippedDecals, ref alreadyHas);
            }

            Undo.CollapseUndoOperations(undoGroup);
            Debug.Log($"[TrafficHubColliderSetup] 已为选中层级新增 {added} 个 MeshCollider（跳过贴花 {skippedDecals} 个，已有碰撞体 {alreadyHas} 个）。");
        }

        public static bool ApplyToTrafficHubScene()
        {
            if (!File.Exists(TargetScenePath))
            {
                Debug.LogWarning($"[TrafficHubColliderSetup] 未找到场景：{TargetScenePath}");
                return false;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            bool alreadyLoaded = false;
            Scene targetScene = default;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var sc = SceneManager.GetSceneAt(i);
                if (string.Equals(sc.path, TargetScenePath, StringComparison.OrdinalIgnoreCase))
                {
                    targetScene = sc;
                    alreadyLoaded = true;
                    break;
                }
            }

            bool openedAdditive = false;
            if (!alreadyLoaded)
            {
                targetScene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Additive);
                openedAdditive = true;
            }

            int added = 0;
            int skippedDecals = 0;
            int alreadyHas = 0;

            foreach (var root in targetScene.GetRootGameObjects())
            {
                if (!root) continue;
                if (root.name == TargetRootName || root.transform.Find(TargetRootName) != null)
                {
                    var targetTransform = root.name == TargetRootName ? root.transform : root.transform.Find(TargetRootName);
                    AddCollidersUnder(targetTransform, useUndo: false, ref added, ref skippedDecals, ref alreadyHas);
                }
            }

            if (added > 0)
            {
                EditorSceneManager.MarkSceneDirty(targetScene);
                EditorSceneManager.SaveScene(targetScene);
            }

            if (openedAdditive)
            {
                EditorSceneManager.CloseScene(targetScene, true);
                if (activeScene.IsValid()) SceneManager.SetActiveScene(activeScene);
            }

            Debug.Log($"[TrafficHubColliderSetup] 交通中心场景碰撞体处理完成：新增 {added} 个 MeshCollider，跳过地面贴花 {skippedDecals} 个，保留已有碰撞体 {alreadyHas} 个。");
            return true;
        }

        static bool ShouldSkipObject(GameObject go)
        {
            string n = go.name;
            // Skip flat road decals (WAIT markings, yellow hatch boxes) so players never snag on thin quads
            if (n.StartsWith("Decal_", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static void AddCollidersUnder(Transform root, bool useUndo, ref int added, ref int skippedDecals, ref int alreadyHas)
        {
            var filters = root.GetComponentsInChildren<MeshFilter>(true);
            foreach (var mf in filters)
            {
                if (!mf || !mf.sharedMesh) continue;
                var go = mf.gameObject;

                if (ShouldSkipObject(go))
                {
                    skippedDecals++;
                    continue;
                }

                if (go.GetComponent<Collider>() != null)
                {
                    alreadyHas++;
                    continue;
                }

                // Skip degenerate meshes with no triangles
                var mesh = mf.sharedMesh;
                if (mesh.vertexCount < 3 || mesh.subMeshCount <= 0) continue;

                MeshCollider mc = useUndo ? Undo.AddComponent<MeshCollider>(go) : go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;

                var rb = go.GetComponentInParent<Rigidbody>();
                mc.convex = rb != null && !rb.isKinematic;
                added++;
            }
        }
    }
}
