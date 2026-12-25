using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    // 灰潮港红/蓝交通车怪物调度器：维持城市道路上红 8 蓝 8 辆车自由巡航，被打爆后在远处自动补刷。
    public sealed class TrafficCarDirector : MonoBehaviour
    {
        public static TrafficCarDirector Instance { get; private set; }
        public TrafficCarConfig 配置;

        float nextRespawn;
        bool populated;
        Transform container;

        public static void Ensure(TrafficCarConfig cfg = null)
        {
            if (Instance) return;
            var resolved = cfg ? cfg : Resources.Load<TrafficCarConfig>("TrafficCarConfig");
            if (!resolved || !resolved.基础车预制体) return;
            var go = new GameObject("灰潮港  /  红蓝交通车调度");
            Instance = go.AddComponent<TrafficCarDirector>();
            Instance.配置 = resolved;
        }

        void Start()
        {
            if (!配置) 配置 = Resources.Load<TrafficCarConfig>("TrafficCarConfig");
            if (!配置 || !配置.基础车预制体) { enabled = false; return; }
            container = new GameObject("道路巡航车流").transform;
            container.SetParent(transform, false);
            HarbourWorld.WhenReady(InitialPopulate);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void InitialPopulate()
        {
            if (!this || !配置 || populated) return;
            populated = true;
            for (int i = 0; i < 配置.红色车数量; i++) SpawnOne(0, false);
            for (int i = 0; i < 配置.蓝色车数量; i++) SpawnOne(1, false);
            nextRespawn = Time.time + 配置.补刷间隔秒;
        }

        void Update()
        {
            if (HarbourWorld.Loading || !populated || !配置 || Time.time < nextRespawn) return;
            nextRespawn = Time.time + Mathf.Max(3f, 配置.补刷间隔秒);

            int reds = 0, blues = 0;
            foreach (var car in TrafficCarMonster.All)
            {
                if (!car || car.Dead) continue;
                if (car.极性 == 0) reds++; else blues++;
            }
            if (reds < 配置.红色车数量) SpawnOne(0, true);
            else if (blues < 配置.蓝色车数量) SpawnOne(1, true);
        }

        void SpawnOne(int polarity, bool preferFar)
        {
            var h = Hunter.Current;
            Vector3 playerPos = h ? h.transform.position : Vector3.zero;

            for (int attempt = 0; attempt < 24; attempt++)
            {
                int gx = Random.Range(0, HarbourRoadGraph.Lines);
                int gz = Random.Range(0, HarbourRoadGraph.Lines);
                var dirs = new List<Vector2Int>();
                if (gx + 1 < HarbourRoadGraph.Lines) dirs.Add(Vector2Int.right);
                if (gx - 1 >= 0) dirs.Add(Vector2Int.left);
                if (gz + 1 < HarbourRoadGraph.Lines) dirs.Add(Vector2Int.up);
                if (gz - 1 >= 0) dirs.Add(Vector2Int.down);
                var dir = dirs[Random.Range(0, dirs.Count)];

                Vector3 node = new(HarbourGrid.Line(gx), 0, HarbourGrid.Line(gz));
                int lane = Random.Range(0, HarbourGrid.LaneCount(HarbourGrid.Line(dir.x != 0 ? gz : gx),dir.x != 0));
                float along = Random.Range(.30f, .70f);
                Vector3 candidate = node + new Vector3(dir.x, 0, dir.y) * (HarbourGrid.Cell * along)
                    + new Vector3(dir.y, 0, -dir.x) * HarbourRoadGraph.Offset(node, dir, lane);

                float distPlayer = Vector2.Distance(new Vector2(candidate.x, candidate.z), new Vector2(playerPos.x, playerPos.z));
                if (distPlayer < (preferFar ? 75f : 28f)) continue;

                // 避开已有车辆与玩家载具
                bool crowded = false;
                foreach (var c in TrafficCarMonster.All)
                    if (c && (c.transform.position - candidate).sqrMagnitude < 484f) { crowded = true; break; }
                if (crowded) continue;
                foreach (var tc in TideCar.Fleet)
                    if (tc && (tc.transform.position - candidate).sqrMagnitude < 225f) { crowded = true; break; }
                if (crowded) continue;

                var inst = Instantiate(配置.基础车预制体, container);
                inst.name = polarity == 0 ? "红色交通车怪物" : "蓝色交通车怪物";
                var mob = inst.AddComponent<TrafficCarMonster>();
                mob.Initialize(polarity, 配置, gx, gz, dir, lane, along);
                return;
            }
        }
    }
}
