using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkWoods
{
    // 先于 Arena 定位入口。按距离分批加载真实街区，碰撞、交互状态和远景始终保留。
    [DefaultExecutionOrder(-200)]
    public sealed partial class HarbourWorld : MonoBehaviour
    {
        public HarbourRegionCatalog 目录;

        public static HarbourWorld Instance { get; private set; }
        public static bool Loading { get; private set; }
        static event Action ready;
        static readonly HashSet<string> parts = new();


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
            BeginStreaming(only);
        }

        void Start()
        {
            var lines=Resources.Load<GameObject>("HarbourClimbs");
            if(lines && gameObject.scene.name=="灰潮港") Instantiate(lines,Vector3.zero,Quaternion.identity);
            var annex=Resources.Load<GameObject>("HarbourClimbsAnnex");
            if(annex && gameObject.scene.name=="灰潮港") Instantiate(annex,Vector3.zero,Quaternion.identity);
            HarbourMapUI.Ensure();
            if (SpecialZoneSession.ReturnPending) SpecialZoneSession.ApplyReturn();
        }

        void Finish()
        {
            if (!this || Instance != this) return;
            Loading = false;
            var call = ready;
            ready = null;
            call?.Invoke();
        }

        void OnDestroy()
        {
            Application.lowMemory -= LowMemory;
            if (Instance != this) return;
            Instance = null;
            Loading = false;
            ready = null;
            parts.Clear();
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
            if (!目录 || HarbourGrid.OnRoad(world) || !HarbourGrid.TryBlock(world, out int c, out int r, 1)) return null;
            return 目录.Find(c, r);
        }
    }
}
