using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkWoods
{
    // 灰潮港主场景里的世界装载器：先于 Arena 调整出生点，再把 64 个街区子场景附加加载进来。
    [DefaultExecutionOrder(-200)]
    public sealed class HarbourWorld : MonoBehaviour
    {
        public HarbourRegionCatalog 目录;

        public static HarbourWorld Instance { get; private set; }
        public static bool Loading { get; private set; }
        static event Action ready;
        static readonly HashSet<string> parts = new();
        int pending;

#if UNITY_EDITOR
        public const string TestRegionKey = "DarkWoods.HarbourTestRegion";
        public const string TestOnlyKey = "DarkWoods.HarbourTestOnly";
#endif

        public static void WhenReady(Action action)
        {
            if (!Loading) { action(); return; }
            ready += action;
        }

        // 主场景与已登记的街区场景视为同一个世界，供 Arena 等按场景过滤的逻辑使用。
        public static bool IsPart(Scene scene) => scene.IsValid() && parts.Contains(scene.path);
        public static bool SameWorld(GameObject a, GameObject b) => a.scene == b.scene || (IsPart(a.scene) && IsPart(b.scene));

        void Awake()
        {
            Instance = this;
            parts.Clear();
            parts.Add(gameObject.scene.path);
            ready = null;
            Loading = false;
            if (!目录) return;
            foreach (var e in 目录.街区) if (!string.IsNullOrEmpty(e.场景路径)) parts.Add(e.场景路径);

            string only = null;
            if (SpecialZoneSession.ReturnPending)
                MoveSpawn(SpecialZoneSession.ReturnPosition, SpecialZoneSession.ReturnYaw);
#if UNITY_EDITOR
            else
            {
                string test = UnityEditor.SessionState.GetString(TestRegionKey, "");
                var entry = 目录.街区.Find(e => e.Key == test);
                if (entry != null)
                {
                    MoveSpawn(entry.测试出生点, entry.测试朝向);
                    if (UnityEditor.SessionState.GetBool(TestOnlyKey, false)) only = entry.场景路径;
                }
            }
#endif
            foreach (var e in 目录.街区)
            {
                if (string.IsNullOrEmpty(e.场景路径)) continue;
                if (only != null && e.场景路径 != only) continue;
                var loaded = SceneManager.GetSceneByPath(e.场景路径);
                if (loaded.IsValid() && loaded.isLoaded) continue;
                AsyncOperation op;
#if UNITY_EDITOR
                if (SceneUtility.GetBuildIndexByScenePath(e.场景路径) < 0)
                    op = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(e.场景路径, new LoadSceneParameters(LoadSceneMode.Additive));
                else
#endif
                    op = SceneManager.LoadSceneAsync(e.场景路径, LoadSceneMode.Additive);
                if (op == null) continue;
                pending++;
                op.completed += _ => { if (--pending == 0) Finish(); };
            }
            Loading = pending > 0;
        }

        void Start()
        {
            HarbourMapUI.Ensure();
            TrafficCarDirector.Ensure();
            if (SpecialZoneSession.ReturnPending) SpecialZoneSession.ApplyReturn();
        }

        void Finish()
        {
            Loading = false;
            CombineRegionStaticBatches();
            var call = ready;
            ready = null;
            call?.Invoke();
        }

        // 附加子场景全部加载完成后，对每个街区的纯静态建筑与构件执行运行时静态合批，
        // 大幅降低 DrawCall / Batches，不改动可破坏小物件与动态载具。
        void CombineRegionStaticBatches()
        {
            var regions = FindObjectsByType<HarbourRegion>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var batchList = new List<GameObject>(128);
            foreach (var reg in regions)
            {
                if (!reg || !reg.街区内容 || !reg.街区内容.gameObject.activeInHierarchy) continue;
                foreach (var groupName in new[] { "建筑与构筑物", "构件与杂项", "设施" })
                {
                    var grp = reg.街区内容.Find(groupName);
                    if (!grp || !grp.gameObject.activeInHierarchy) continue;
                    batchList.Clear();
                    foreach (Transform child in grp)
                    {
                        if (!child.gameObject.activeInHierarchy || child.GetComponent<HarbourBreakable>()) continue;
                        batchList.Add(child.gameObject);
                    }
                    if (batchList.Count >= 2)
                        StaticBatchingUtility.Combine(batchList.ToArray(), grp.gameObject);
                }
            }
        }

        void OnDestroy()
        {
            if (Instance == this) { Instance = null; Loading = false; ready = null; }
        }

        void MoveSpawn(Vector3 position, float yaw)
        {
            var spawn = FindObjectsByType<ArenaObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(o => o.类型 == Role.出生点 && o.gameObject.scene == gameObject.scene);
            if (!spawn) return;
            spawn.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        }

        public HarbourRegionCatalog.Entry EntryAt(Vector3 world)
        {
            if (!目录 || !HarbourGrid.TryBlock(world, out int c, out int r, 1)) return null;
            return 目录.Find(c, r);
        }
    }
}
