using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    // 仅供独立工作树批处理使用。不打开或保存正式场景。
    public static class GateSmoke
    {
        const string Key = "DarkWoods.Gates.Smoke";
        const string Example = "Assets/DarkWoods/Game/Prefabs/主次怪物门示例.prefab";
        const string Result = "Logs/GateSmoke.txt";
        static IEnumerator steps;
        static int frame;
        static double deadline;
        static bool failed;

        static void Check(bool ok, string what)
        {
            if (!ok) throw new Exception(what);
            File.AppendAllText(Result, "PASS " + what + "\n");
        }

        static Transform Node(string name, Transform parent, Vector3 p, Vector3 size = default)
        {
            var go = size == default ? new GameObject(name) : GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = p;
            if (size != default)
            {
                go.transform.localScale = size;
                string mat = name.EndsWith("扇") ? "Slate" : "Steel";
                go.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                    $"Assets/DarkWoods/Game/Materials/Game/Polarity/Materials/MI_{mat}.mat");
            }
            return go.transform;
        }

        static MonsterGate Door(Transform parent, string name, float x, MonsterGate main = null)
        {
            var root = Node(name, parent, new Vector3(x, 0, 0));
            var door = root.gameObject.AddComponent<PassageDoor>();
            door.左扇 = Node("左扇", root, new(-.75f,1.45f,0), new(1.5f,2.9f,.25f));
            door.右扇 = Node("右扇", root, new(.75f,1.45f,0), new(1.5f,2.9f,.25f));
            Node("左框", root, new(-1.65f,1.5f,0), new(.3f,3,.44f));
            Node("右框", root, new(1.65f,1.5f,0), new(.3f,3,.44f));
            Node("门楣", root, new(0,3,0), new(3.6f,.25f,.46f));
            var gate = root.gameObject.AddComponent<MonsterGate>();
            if (main) { gate.角色 = GateRole.次门; gate.主门 = main; }
            return gate;
        }

        // 首次生成示例时使用。后续运行加载已交付的预制体，不覆盖资产。
        static void CreateExample()
        {
            var root = new GameObject("主次怪物门示例").transform;
            var gate = Door(root, "主门", 0);
            Door(root, "西侧次门", -7, gate);
            Door(root, "东侧次门", 7, gate);
            gate.通关自动开门 = true;
            gate.战区中心 = Node("战区中心", root, new(0,0,-4));
            var reward = gate.gameObject.AddComponent<EncounterReward>();
            reward.宝箱预制体 = AssetDatabase.LoadAssetAtPath<LootContainer>("Assets/DarkWoods/Game/Prefabs/关卡物资/宝箱.prefab");
            var point = Node("两波木桩", root, new(0,1,-6)).gameObject.AddComponent<EncounterSpawnPoint>();
            var dummy = AssetDatabase.LoadAssetAtPath<MonsterData>("Assets/DarkWoods/Game/Data/DA_Drone_Dummy.asset");
            gate.波次.Add(new GateWave { 名称="首波",怪物清单={new GateGroup{怪物=dummy,出生位置=point.transform}} });
            gate.波次.Add(new GateWave { 名称="增援",怪物清单={new GateGroup{怪物=dummy,出生位置=point.transform,局部偏移=Vector3.right*2}} });
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, Example);
            Object.DestroyImmediate(root.gameObject);
        }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅限隔离批处理");
            File.WriteAllText(Result, Application.unityVersion + "\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!File.Exists(Example)) CreateExample();
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Example));
            var gates = instance.GetComponentsInChildren<MonsterGate>();
            var main = gates.Single(g => g.IsPrimary);
            var sides = gates.Where(g => !g.IsPrimary).ToArray();
            Check(sides.Length == 2 && sides.All(g => g.Primary == main) && main.TotalWaves == 2 &&
                main.Reward && main.Reward.宝箱预制体, "prefab reload and references");
            var p=main.波次[0].怪物清单.Single().出生位置.GetComponent<EncounterSpawnPoint>();
            p.怪物清单.Add(new EncounterMonster{怪物类型=main.波次[0].怪物清单[0].怪物,所属波次=8});
            main.绑定的出生点.Add(p);
            Check(!main.ImportLegacyRoster() && main.TotalWaves==2,"authored waves take priority");
            main.波次.Clear();
            Check(main.TotalWaves==0,"empty list stays empty");
            sides[0].主门 = null;
            Check(sides[0].BindingError() != null, "null primary");
            sides[0].主门 = sides[0];
            Check(sides[0].BindingError() != null, "self binding");
            sides[0].主门 = sides[1]; sides[1].主门 = sides[0];
            Check(sides[0].BindingError().Contains("循环") && !sides[0].Unlocked, "cycle");
            sides[1].角色 = GateRole.主门;
            sides[1].绑定的出生点.Add(p);
            Check(main.BindingError() == null, "position may be reused");
            Object.DestroyImmediate(instance);
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Listen()
        {
            EditorApplication.playModeStateChanged -= Mode;
            EditorApplication.playModeStateChanged += Mode;
        }

        static void Mode(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Key, false)) return;
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(Key);
                EditorApplication.Exit(SessionState.GetInt(Key + ".result", 2));
            }
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            frame = -1;
            deadline = EditorApplication.timeSinceStartup + 90;
            Time.captureDeltaTime = 1f / 30;
            steps = Steps();
            Application.logMessageReceived += OnLog;
            EditorApplication.update += Tick;
        }

        static void OnLog(string message, string trace, LogType severity)
        {
            if (severity != LogType.Error && severity != LogType.Exception && severity != LogType.Assert) return;
            failed = true;
            File.AppendAllText(Result, "ERROR " + message + "\n" + trace + "\n");
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException();
                if (frame == Time.frameCount) return;
                frame = Time.frameCount;
                Time.timeScale = 1;
                if (steps.MoveNext()) return;
            }
            catch (Exception e) { failed = true; File.AppendAllText(Result, "FAIL " + e + "\n"); }
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            File.AppendAllText(Result, failed ? "FAILED\n" : "SUCCESS\n");
            SessionState.SetInt(Key + ".result", failed ? 1 : 0);
            EditorApplication.ExitPlaymode();
        }

        static Monster[] Living() => Object.FindObjectsByType<Monster>(FindObjectsSortMode.None).Where(m => m.health > 0).ToArray();

        static IEnumerator Steps()
        {
            Node("地面", null, new(0,-.2f,0), new(50,.4f,50));
            var group = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Example), new Vector3(0,0,8), Quaternion.identity);
            var gates = group.GetComponentsInChildren<MonsterGate>();
            var gate = gates.Single(g => g.IsPrimary);
            var doors = group.GetComponentsInChildren<PassageDoor>();
            gate.遭遇启动条件.条件 = EncounterSignal.外部调用;
            var marker=gate.波次[0].怪物清单.Single().出生位置.GetComponent<EncounterSpawnPoint>();
            marker.怪物清单.Add(new EncounterMonster{怪物类型=gate.波次[0].怪物清单[0].怪物,所属波次=1});
            gate.绑定的出生点.Add(marker);
            int opened = 0, completed = 0;
            foreach (var door in doors) door.Opened += () => opened++;
            gate.Completed += _ => completed++;
            var arenaObj = new GameObject("测试战区");
            arenaObj.SetActive(false);
            var arena = arenaObj.AddComponent<Arena>();
            arena.library = AssetDatabase.LoadAssetAtPath<GameLibrary>("Assets/DarkWoods/Game/游戏资源.asset");
            arenaObj.SetActive(true);
            for (int i = 0; i < 4; i++) yield return null;
            var h = Hunter.Current;
            Check(h && Living().Length == 0 && gates.All(g => !g.Unlocked), "external start waits");
            gate.Activate(); gate.Activate();
            for (int i = 0; i < 4; i++) yield return null;
            Check(Living().Length == 1 && gate.WavesStarted == 1, "single start");
            gate.ResetEncounter();
            yield return null;
            Check(Living().Length == 0 && gate.WavesStarted == 0 && !gate.Reward.Granted, "retreat");
            gate.Activate();
            for (int i = 0; i < 4; i++) yield return null;
            Check(gate.WavesStarted == 1 && Living().Length == 1, "reentry from first wave");
            Living().Single().health = 0;
            for (int i = 0; i < 4; i++) yield return null;
            Check(gate.WavesStarted == 2 && Living().Length == 1 && !gate.Unlocked, "second wave waits for kill");
            var motor = h.GetComponent<CharacterController>();
            motor.enabled = false;
            h.transform.position = gate.transform.position;
            motor.enabled = true;
            Physics.SyncTransforms();
            Living().Single().health = 0;
            for (int i = 0; i < 7; i++) yield return null;
            Check(doors.All(d => d.Opening && !d.FullyOpen && d.左扇.localPosition.x < -.75f), "sliding together");
            for (int i = 0; i < 30; i++) yield return null;
            Check(opened == 3 && completed == 1 && gates.All(g => g.Unlocked) &&
                doors.All(d => d.FullyOpen && d.左扇.GetComponent<Collider>().bounds.center.x < d.transform.position.x - 2 &&
                    d.transform.Find("门楣").gameObject.activeInHierarchy), "panels, colliders, frames, events");
            var box = gate.Reward.Chest;
            Check(box && arena.objects.Contains(box.GetComponent<ArenaObject>()) &&
                Vector3.Distance(box.transform.position, gate.战区中心.position) < .1f, "interactive center chest");
            Check(box.箱盖 && gate.Reward.宝箱预制体.箱盖 && !box.Opened && !box.Opening &&
                !gate.Reward.Capture().opened && box.Revealed == 0, "reward starts closed after inventory seeding");
            var closed = gate.Reward.宝箱预制体.箱盖.localRotation;
            Check(Quaternion.Angle(box.箱盖.localRotation, closed) < .1f, "lid matches closed prefab pose");
            var inventory = box.Inventory;
            var contents = inventory.items.Select(s => (s.kind, s.count, s.cell, s.rounds, s.vertical)).ToArray();
            bool SameContents() => box.Inventory == inventory &&
                inventory.items.Select(s => (s.kind, s.count, s.cell, s.rounds, s.vertical)).SequenceEqual(contents);
            h.Search(box);
            Check(h.bag && h.Searching == box && box.Opening && SameContents(), "player opens chest without changing loot");
            var early = gate.Reward.Capture();
            Check(early.opened && early.revealed == 0, "opened snapshot precedes first revealed cell");

            // 同帧关包，不推进搜索。让箱盖自行走完动画，保留下方的单格搜索断言。
            h.bag = false;
            h.Lock(true);
            bool moved = false;
            float until = Time.time + .75f;
            while (Time.time < until)
            {
                yield return null;
                float angle = Quaternion.Angle(box.箱盖.localRotation, closed);
                if (angle > 1 && angle < 85) moved = true;
            }
            var openPose = box.箱盖.localRotation;
            Check(moved && !h.bag && box.Opened && !box.Opening && Quaternion.Angle(openPose, closed) > 85 &&
                box.Revealed == 0 && SameContents(), "lid finishes opening after bag closes");
            h.Search(box);
            Check(h.bag && h.Searching == box && box.Opened && !box.Opening &&
                Quaternion.Angle(box.箱盖.localRotation, openPose) < .1f && SameContents(), "reopen does not replay or refill");
            h.bag = false;
            h.Lock(true);
            box.SearchFor(.26f);
            box.BeginSearch();
            Check(box.Revealed == 1 && box.Inventory.items.Count == 3, "search and reopen");
            var stack = box.Inventory.items[0];
            Check(box.Inventory.Transfer(stack, h.pack, -1) && !box.Inventory.items.Contains(stack), "whole stack transfer");
            h.Kill();
            typeof(Hunter).GetMethod("Respawn", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(h, null);
            gate.Activate(); gate.ResetEncounter(); gate.RestoreCompleted();
            Check(h.health > 0 && gate.Reward.Chest == box && box.Inventory.items.Count == 2 &&
                !gate.Reward.TryGrant() && completed == 1, "respawn and idempotent completion");
            Check(box.Opened && !box.Opening && Quaternion.Angle(box.箱盖.localRotation, openPose) < .1f,
                "respawn keeps the lid open");
            var saved = gate.Reward.Capture();
            Object.Destroy(box.gameObject);
            Object.Destroy(group);
            yield return null;
            var back = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Example), new Vector3(0,0,8), Quaternion.identity);
            var restored = back.GetComponentsInChildren<MonsterGate>().Single(g => g.IsPrimary);
            restored.RestoreCompleted();
            Check(!restored.Reward.TryGrant() && !restored.Reward.Chest, "completion flag does not refill");
            restored.RestoreCompleted(saved);
            restored.RestoreCompleted(saved);
            yield return null;
            Check(restored.Reward.Chest.Revealed == 1 && restored.Reward.Chest.Inventory.items.Count == 2 &&
                back.GetComponentsInChildren<PassageDoor>().All(d => d.FullyOpen) && Living().Length == 0, "restore remaining only");
            var restoredChest = restored.Reward.Chest;
            Check(restoredChest.Opened && !restoredChest.Opening &&
                Quaternion.Angle(restoredChest.箱盖.localRotation, openPose) < .1f, "restored chest skips lid animation");
            var training = new GameObject("训练").AddComponent<MonsterGate>();
            training.等待外部达成 = true;
            training.Activate();
            for (int i = 0; i < 3; i++) yield return null;
            Check(!training.Unlocked, "empty training waits");
            training.SetExternalConditionMet();
            yield return null;
            yield return null;
            Check(training.Unlocked, "training complete");
            var legacy = Door(null, "旧门", -12);
            for (int i = 0; i < 3; i++) yield return null;
            Check(legacy.Unlocked && !legacy.GetComponent<PassageDoor>().Opening, "legacy stays manual");
            motor.enabled = false;
            h.transform.position = legacy.transform.position - Vector3.forward;
            motor.enabled = true;
            Check(legacy.GetComponent<PassageDoor>().TryOpen(h), "manual interaction after unlock");
            foreach (var id in new[] { "P1", "P3" })
            {
                var boss = new GameObject(id).AddComponent<EncounterReward>();
                boss.transform.position = new Vector3(id == "P1" ? -6 : 6, 0, -4);
                boss.宝箱预制体 = restored.Reward.宝箱预制体;
                Check(boss.TryGrant() && boss.Chest && !boss.TryGrant(), id + " once");
            }
            Check(Object.FindObjectsByType<LootContainer>(FindObjectsSortMode.None).Length == 3, "exact chest count");

            var table = new GameObject("弹药桌回归");
            var supply = table.AddComponent<ArenaObject>();
            supply.类型 = Role.弹药桌;
            supply.无限供应 = true;
            var ammo = table.AddComponent<LootContainer>();
            h.Search(ammo);
            ammo.Inventory.items.RemoveAll(s => s.kind == Item.红弹);
            h.Search(ammo);
            Check(!ammo.Opening && !ammo.Opened && ammo.Inventory.CountStorage(Item.红弹) == 60 &&
                ammo.Inventory.CountStorage(Item.蓝弹) == 60, "ammo table resupplies without chest animation");
            h.bag = false;
            h.Lock(true);
            Object.Destroy(table);

            // 验证同波次同点位依次出怪：前一只移开让位后再刷下一只，避免模型重叠。
            var drone = AssetDatabase.LoadAssetAtPath<MonsterData>("Assets/DarkWoods/Game/Data/标准巡逻机器人.asset");
            Check(drone != null, "standard patrol drone asset loaded");
            var seqGate = Door(null, "同点序出测试门", 14);
            seqGate.遭遇启动条件.条件 = EncounterSignal.外部调用;
            seqGate.同点让位距离 = 2.0f;
            seqGate.同点最长等待 = 3.0f;
            var sharedPoint = Node("同点出生位", seqGate.transform, new(0, 0.7f, -4)).gameObject.AddComponent<EncounterSpawnPoint>();
            // 第1波：单组数量=2 + 同点另一组数量=1（共3只共享同一出生点）
            seqGate.波次.Add(new GateWave
            {
                名称 = "同点三连",
                怪物清单 =
                {
                    new GateGroup { 怪物 = drone, 数量 = 2, 出生位置 = sharedPoint.transform, 出生僵直覆写 = 1.5f },
                    new GateGroup { 怪物 = drone, 数量 = 1, 出生位置 = sharedPoint.transform, 出生僵直覆写 = 1.5f }
                }
            });
            // 第2波：验证提前击杀第一只时不会误判清波，后续排队怪仍会正常刷出
            seqGate.波次.Add(new GateWave
            {
                名称 = "提前击杀补刷",
                怪物清单 =
                {
                    new GateGroup { 怪物 = drone, 数量 = 2, 出生位置 = sharedPoint.transform, 出生僵直覆写 = 1.5f }
                }
            });
            yield return null;
            seqGate.Activate();
            yield return null;
            var firstAlive = Living();
            Check(seqGate.WavesStarted == 1 && firstAlive.Length == 1 && seqGate.PendingSpawnCount == 2 && firstAlive[0].SteppingAside,
                "same-point wave spawns only first unit immediately and starts stepping aside");

            float minPairDist = float.PositiveInfinity;
            bool sawTwo = false;
            for (int tick = 0; tick < 180 && (seqGate.HasPendingSpawns || Living().Length < 3); tick++)
            {
                var cur = Living();
                if (cur.Length == 2) sawTwo = true;
                for (int a = 0; a < cur.Length; a++)
                    for (int b = a + 1; b < cur.Length; b++)
                    {
                        Vector3 d = cur[a].transform.position - cur[b].transform.position;
                        d.y = 0f;
                        if (d.magnitude < minPairDist) minPairDist = d.magnitude;
                    }
                yield return null;
            }
            var wave1Units = Living();
            Check(sawTwo && !seqGate.HasPendingSpawns && wave1Units.Length == 3, "same-point wave spawns 1 -> 2 -> 3 sequentially");
            Check(minPairDist >= 1.25f, "sequential units never overlap (minDist=" + minPairDist.ToString("F2") + ")");

            // 清完第1波进入第2波后立刻击杀第1只，确认不会误判通关且第2只随后刷出
            foreach (var m in wave1Units) { m.health = 0; m.gameObject.SetActive(false); Object.Destroy(m.gameObject); }
            for (int tick = 0; tick < 12 && seqGate.WavesStarted < 2; tick++) yield return null;
            var w2First = Living();
            Check(seqGate.WavesStarted == 2 && w2First.Length == 1 && seqGate.PendingSpawnCount == 1, "wave2 starts with 1 live + 1 pending");
            w2First[0].health = 0; w2First[0].gameObject.SetActive(false); Object.Destroy(w2First[0].gameObject);
            yield return null;
            yield return null;
            var w2Second = Living();
            Check(!seqGate.Unlocked && !seqGate.HasPendingSpawns && w2Second.Length == 1, "early kill spawns queued unit instead of skipping wave");

            // 重置遭遇时清空排队队列，不再漏刷怪物
            seqGate.ResetEncounter();
            yield return null;
            Check(!seqGate.HasPendingSpawns && Living().Length == 0 && seqGate.WavesStarted == 0, "reset clears pending spawn queue");
            CheckTokenDoors(h);
        }

        static void CheckTokenDoors(Hunter player)
        {
            PassageDoor CreateDoor()
            {
                var root = Node("信物测试门", null, player.transform.position + Vector3.forward);
                var door = root.gameObject.AddComponent<PassageDoor>();
                door.左扇 = Node("左扇", root, Vector3.left);
                door.右扇 = Node("右扇", root, Vector3.right);
                door.信物门禁.所需信物 = BossTokens.工业核心 | BossTokens.守卫核心;
                return door;
            }
            var keep = CreateDoor();
            var spend = CreateDoor();
            spend.信物门禁.提交后扣除 = true;
            var pack = player.pack;
            const Item first = Item.巴贝奇的工业核心, second = Item.利维坦的守卫核心;
            Check(pack.Add(first, 1, false, true) == 1, "store token in backpack");
            spend.RestoreOpen();
            Check(!spend.Opening && spend.Prompt == "缺少通过的信物" && !spend.TryOpen(player) &&
                pack.CountStorage(first) == 1, "missing token blocks auto-open without partial payment");
            Check(pack.Add(second, 1, true, true) == 1, "store token in tactical grid");
            Check(keep.TryOpen(player) && pack.CountStorage(first) == 1 && pack.Count(second) == 1,
                "verify both compartments and keep tokens by default");
            Check(spend.TryOpen(player) && spend.Opening && spend.信物门禁.Submitted &&
                pack.CountStorage(first) == 0 && pack.Count(second) == 0, "consume one of each required token");
        }
    }
}
