using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    [InitializeOnLoad]
    public static class LeviathanDeckSync
    {
        const string Source = "Assets/DarkWoods/Game/Scenes/利维坦.unity";
        const string Target = "Assets/DarkWoods/Game/Resources/" + LeviathanDeck.ResourceName + ".prefab";

        static LeviathanDeckSync() => EditorSceneManager.sceneSaved += OnSaved;

        static void OnSaved(Scene scene)
        {
            if (scene.path == Source && !EditorApplication.isPlayingOrWillChangePlaymode)
                Export();
        }

        public static void BakeBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程使用");
            Export();
        }

        static bool IsDeckPart(GameObject item)
        {
            if (item.name == "海面" || item.CompareTag("EditorOnly") ||
                item.GetComponent<Leviathan>() || item.GetComponent<Arena>() ||
                item.GetComponent<Light>() || item.GetComponent<Camera>() ||
                item.GetComponent<Monster>() || item.GetComponent<EncounterSpawnPoint>()) return false;
            if (item.TryGetComponent<ArenaObject>(out var prop) &&
                prop.类型 is Role.出生点 or Role.工蜂出生点 or Role.木桩出生点 or Role.怪物布设) return false;
            return prop || item.GetComponentInChildren<Renderer>(true) || item.GetComponentInChildren<Collider>(true);
        }

        static void Export()
        {
            // 在刚保存的副本中重组根物体，保留嵌套预制体及甲板物体之间的引用。
            var preview = EditorSceneManager.OpenPreviewScene(Source);
            try
            {
                var roots = preview.GetRootGameObjects();
                var origin = roots.Select(r => r.GetComponent<Leviathan>()).SingleOrDefault(w => w);
                var parts = roots.Where(IsDeckPart).ToArray();
                var deck = parts.SelectMany(r => r.GetComponentsInChildren<Collider>(true))
                    .FirstOrDefault(c => c.name == "主甲板" && c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy);
                if (!origin || !deck)
                    throw new InvalidOperationException("利维坦独立关缺少控制器或有效的主甲板碰撞体。已保留上一次同步的甲板。");

                if (!origin.配置 || origin.配置.Count == 0 || !origin.TryGetComponent<Arena>(out var arena) || !arena.library)
                    throw new InvalidOperationException("利维坦独立关缺少有效的阶段配置或游戏资源。已保留上一次同步结果。");

                var root = new GameObject(LeviathanDeck.ResourceName);
                SceneManager.MoveGameObjectToScene(root, preview);
                root.AddComponent<LeviathanDeck>().mainDeck = deck;
                root.transform.SetPositionAndRotation(origin.transform.position, origin.transform.rotation);
                foreach (var part in parts) part.transform.SetParent(root.transform, true);
                root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

                PrefabUtility.SaveAsPrefabAsset(root, Target, out bool saved);
                if (!saved) throw new InvalidOperationException("利维坦甲板同步到港区失败。");
                // 独立关与正式港区共用游戏资源。只有改绑整份配置时才更新引用。
                if (arena.library.港区利维坦 != origin.配置)
                {
                    arena.library.港区利维坦 = origin.配置;
                    EditorUtility.SetDirty(arena.library);
                    AssetDatabase.SaveAssetIfDirty(arena.library);
                }
                Debug.Log($"利维坦甲板已同步，{parts.Length} 个场景根物体，{root.GetComponentsInChildren<Collider>(true).Length} 个碰撞体。");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
    }
}
