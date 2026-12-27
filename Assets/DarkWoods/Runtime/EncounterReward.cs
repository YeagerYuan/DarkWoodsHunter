using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace DarkWoods
{
    [DisallowMultipleComponent, AddComponentMenu("黑暗森林/修普诺斯港/通关宝箱")]
    public sealed class EncounterReward : MonoBehaviour
    {
        public LootContainer 宝箱预制体;
        public Transform 奖励点, 战区中心;
        public List<LootEntry> 掉落物 = new()
        {
            new LootEntry { 物品 = Item.红弹, 数量 = 12 },
            new LootEntry { 物品 = Item.蓝弹, 数量 = 12 },
            new LootEntry { 物品 = Item.急救包, 数量 = 1 }
        };

        // 由港区按遭遇编号保存。空清单表示领空，不能重新按掉落表填充。
        [Serializable]
        public sealed class State
        {
            public Vector2Int grid;
            public int revealed;
            public bool opened;
            public List<Stack> items = new();
        }

        public LootContainer Chest { get; private set; }
        public bool Granted { get; private set; }
        State pending;
        bool restoredFlagOnly;
        float retryAt;

#if UNITY_EDITOR
        void Reset()
        {
            宝箱预制体 = UnityEditor.AssetDatabase.LoadAssetAtPath<LootContainer>(
                "Assets/DarkWoods/Game/Prefabs/关卡物资/宝箱.prefab");
        }
#endif

        public string ConfigurationError() => Validate(out _);

        string Validate(out State inventory)
        {
            inventory = null;
            if (TryGetComponent<MonsterGate>(out var gate) && !gate.IsPrimary) return "次门不能发奖，请把奖励配置在主门。";
            if (!宝箱预制体 || !宝箱预制体.TryGetComponent<ArenaObject>(out var obj) || obj.类型 != Role.搜索容器)
                return "请指定关卡物资中的宝箱预制体。";
            if (掉落物.Count == 0) return "请配置掉落物。";
            inventory = BuildInventory();
            if (inventory == null) return "请检查物资数量和占格，整箱最多可用 8 × 8 格。";
            return null;
        }

        State BuildInventory()
        {
            int x = Mathf.Clamp(宝箱预制体.列, 2, 8), y = Mathf.Clamp(宝箱预制体.行, 2, 8);
            while (true)
            {
                var grid = new Vector2Int(x, y);
                var pack = new FieldPack(grid);
                if (掉落物.TrueForAll(e => e != null && e.数量 > 0 && pack.StoreGroup(e.物品, e.数量)))
                    return new State { grid = grid, items = pack.items };
                if (x == 8 && y == 8) return null;
                x = Mathf.Min(x + 1, 8);
                y = Mathf.Min(y + 1, 8);
            }
        }

        public bool TryGrant()
        {
            if (Granted) return false;
            if (TryGetComponent<MonsterGate>(out var gate) && (!gate.IsPrimary || !gate.Unlocked)) return false;
            string error = Validate(out var inventory);
            if (error != null)
            {
                Debug.LogError($"{name}：{error}", this);
                return false;
            }
            Restore(inventory);
            return true;
        }

        static Stack Copy(Stack s) => new()
        {
            cell = s.cell, kind = s.kind, count = s.count, vertical = s.vertical, rounds = s.rounds
        };

        public State Capture()
        {
            if (!Chest) return pending;
            return new State
            {
                grid = new Vector2Int(Chest.列, Chest.行),
                revealed = Chest.Revealed,
                opened = Chest.Opened,
                items = Chest.Inventory.items.ConvertAll(Copy)
            };
        }

        public void Restore(State state)
        {
            if (TryGetComponent<MonsterGate>(out var gate) && (!gate.IsPrimary || !gate.Unlocked)) return;
            if (Granted && (!restoredFlagOnly || state == null)) return;
            Granted = true;
            // 完成标记可先于物资快照到达。禁止重新发奖，允许稍后补上唯一快照。
            restoredFlagOnly = state == null;
            if (restoredFlagOnly) return;
            pending = state;
            if (!宝箱预制体)
            {
                Debug.LogError($"{name}：缺少恢复用的宝箱预制体。", this);
                return;
            }
            if (!Place()) Debug.LogWarning($"{name}：奖励点被挡，保留物资并等待可用地面。", this);
        }

        void Update()
        {
            if(Time.timeScale<=0)return;
            if (pending != null && 宝箱预制体 && Time.time >= retryAt) Place();
        }

        bool Place()
        {
            retryAt = Time.time + 1;
            if (!FindFloor(out var pos, out var rotation)) return false;
            Chest = Instantiate(宝箱预制体, pos, rotation);
            if (Chest.gameObject.scene != gameObject.scene)
                SceneManager.MoveGameObjectToScene(Chest.gameObject, gameObject.scene);
            Chest.列 = pending.grid.x;
            Chest.行 = pending.grid.y;
            Chest.初始物资 = new List<LootEntry>();
            Chest.BeginSearch();
            Chest.Inventory.items.AddRange(pending.items.ConvertAll(Copy));
            if (pending.opened || pending.revealed > 0) Chest.OpenLid(false);
            if (pending.revealed > 0)
                Chest.SearchFor((pending.revealed + .0001f) * Mathf.Max(.05f, Chest.每格搜索秒数));
            pending = null;
            foreach (var arena in FindObjectsByType<Arena>(FindObjectsSortMode.None))
                if (HarbourWorld.SameWorld(arena.gameObject, gameObject)) arena.RefreshObjects();
            return true;
        }

        Vector3 Center()
        {
            if (奖励点) return 奖励点.position;
            if (战区中心) return 战区中心.position;
            if (!TryGetComponent<MonsterGate>(out var gate)) return transform.position;
            if (gate.战区中心) return gate.战区中心.position;
            int count = 0;
            Vector3 sum = Vector3.zero;
            var anchors = new System.Collections.Generic.HashSet<Transform>();
            foreach(var wave in gate.波次)
                foreach(var group in wave.怪物清单)
                    if (group.出生位置 && anchors.Add(group.出生位置)) { sum += group.出生位置.position; count++; }
            return count > 0 ? sum / count : transform.position;
        }

        bool FindFloor(out Vector3 pos, out Quaternion rotation)
        {
            Vector3 center = Center();
            rotation = Quaternion.Euler(0, 奖励点 ? 奖励点.eulerAngles.y : transform.eulerAngles.y, 0);
            var hero = Hunter.Current;
            NavMeshHit start = default;
            bool useNav = hero && HarbourWorld.SameWorld(hero.gameObject, gameObject) &&
                NavMesh.SamplePosition(hero.transform.position, out start, 1.5f, NavMesh.AllAreas);
            var path = useNav ? new NavMeshPath() : null;
            pos = default;
            for (int ring = 0; ring <= 5; ring++)
            for (int i = 0; i < Mathf.Max(1, ring * 8); i++)
            {
                Vector3 offset = Quaternion.Euler(0, i * 45f / Mathf.Max(1, ring), 0) * Vector3.forward * (ring * 1.2f);
                if (!Physics.Raycast(center + offset + Vector3.up, Vector3.down, out var hit, 14f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.normal.y < .94f) continue;
                if (hit.collider.GetComponentInParent<Hunter>() || hit.collider.GetComponentInParent<Monster>() ||
                    hit.collider.GetComponentInParent<LootContainer>() || hit.rigidbody) continue;
                pos = hit.point + Vector3.up * .015f;
                if (Physics.CheckBox(pos + Vector3.up * .42f, new Vector3(.56f,.34f,.38f), rotation,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (useNav && (!NavMesh.SamplePosition(pos, out var dest, .8f, NavMesh.AllAreas) ||
                    !NavMesh.CalculatePath(start.position, dest.position, NavMesh.AllAreas, path) ||
                    path.status != NavMeshPathStatus.PathComplete)) continue;

                // 没有烘焙导航的室内关卡也要留出一侧可站立、可接近的地面。
                for (int j = 0; j < 4; j++)
                {
                    var side = pos + Quaternion.Euler(0, 90 * j, 0) * rotation * Vector3.forward;
                    if (Physics.Raycast(side + Vector3.up * .25f, Vector3.down, .55f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                        !Physics.CheckCapsule(side + Vector3.up * .4f, side + Vector3.up * 1.5f, .3f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
                }
            }
            return false;
        }
    }
}
