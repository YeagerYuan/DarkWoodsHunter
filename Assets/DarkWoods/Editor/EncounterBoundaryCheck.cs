#if UNITY_EDITOR_WIN
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    // Batch PlayMode, in an isolated muted project. Teleports set up the probes. Motion goes through Hunter.
    public static class EncounterBoundaryCheck
    {
        const string Key = "DarkWoods.EncounterBoundaryCheck";
        const string Scenes = "Assets/DarkWoods/Game/Scenes/";
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static Hunter H => Hunter.Current;
        static object Boundary => typeof(Hunter).GetField("encounterBoundary", Members).GetValue(H);
        static object Call(object obj, string name, params object[] args) =>
            obj.GetType().GetMethod(name, Members).Invoke(obj, args);
        static Vector3 Limit(Vector3 from, Vector3 step) => (Vector3)Call(Boundary, "Limit", from, step);
        static Vector3 Mob(Vector3 from, Vector3 step) => (Vector3)Call(Boundary, "LimitMonster", from, step, .42f);
        static void Place(Vector3 p) => Call(H, "DevPosition", p, 0f, true);
        static IEnumerator script;
        static int frame, checks, errors;
        static double deadline;

        public static void Run()
        {
            if (!Application.isBatchMode) throw new Exception("请在独立静音副本运行批处理");
            SessionState.SetBool(Key, true);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Scenes + "修普诺斯港.unity");
            EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Init()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
                SessionState.EraseBool(Key);
                Time.captureDeltaTime = 1f / 30;
                deadline = EditorApplication.timeSinceStartup + 360;
                Application.logMessageReceived += (message, stack, type) =>
                {
                    if (type is LogType.Error or LogType.Exception or LogType.Assert) errors++;
                };
                script = RunScenes();
                EditorApplication.update += Step;
            };
        }

        static void Step()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException(SceneManager.GetActiveScene().name);
                if (frame == Time.frameCount) return;
                frame = Time.frameCount;
                if (script.MoveNext()) return;
                Debug.Log($"GATES DONE checks={checks} errors={errors}");
                EditorApplication.update -= Step;
                EditorApplication.Exit(errors == 0 ? 0 : 2);
            }
            catch (Exception e)
            {
                EditorApplication.update -= Step;
                Debug.LogError("GATES FAIL " + e);
                EditorApplication.Exit(1);
            }
        }

        static void Check(bool ok, string label)
        {
            if (!ok)
            {
                Debug.LogError("GATES FAIL " + label);
                return;
            }
            Debug.Log($"GATES PASS {++checks} {label}");
        }

        static IEnumerator RunScenes()
        {
            for (int i = 0; i < 36; i++) yield return null;
            foreach (var step in Port()) yield return step;
            foreach (var step in Load("新手教程关_巨构版")) yield return step;
            foreach (var step in Tutorial()) yield return step;
            foreach (var step in Load("修普诺斯塔")) yield return step;
            foreach (var step in Tower()) yield return step;
            foreach (var step in Load("Gym_FlatGround")) yield return step;
            Check(Boundary == null, "independent scene has no combat walls");
        }

        static IEnumerable Load(string scene)
        {
            Time.timeScale = 1;
            var load = EditorSceneManager.LoadSceneAsyncInPlayMode(Scenes + scene + ".unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            while (!load.isDone) yield return null;
            for (int i = 0; i < 6; i++) yield return null;
            Check(H && H.gameObject.scene.name == scene && !GameObject.Find("首领战 · 封锁来路"), "load " + scene);
        }

        // Probe both jambs with a diagonal dash across the entire plane, then use the live controller in the middle.
        static void CheckEntrance(string id, Vector3 center, Vector3 inward, float edge, bool freeExit = false)
        {
            var side = Vector3.Cross(Vector3.up, inward);
            var start = center + inward;
            var sideways = side * .15f + Vector3.up * .45f;
            foreach (float x in new[] { -edge, 0, edge })
            {
                var p = start + side * x;
                var dash = sideways - 9 * inward;
                var delta = Limit(p, dash);
                var expected = freeExit ? dash : sideways - inward;
                Check((delta - expected).magnitude < .02f, $"{id} player edge {x} / {delta}");
                Check((Mob(p, dash) - (sideways - .58f * inward)).magnitude < .025f,
                    $"{id} mob stopped at edge {x} with slide and height preserved");
            }
            Check(Limit(center - inward, inward * 3) == inward * 3 &&
                  Limit(center - inward, -inward) == -inward, id + " can enter without being pulled in");
            Check(Mob(center - inward, inward * 3) == inward * 3, id + " mob free entry");
            Place(start);
            Call(H, "MoveInEncounter", -inward * 2);
            float gap = Vector3.Dot(H.transform.position - center, inward);
            if (!freeExit)
            {
                Check(gap > -.015f && gap < .1f, $"{id} controller stopped at {H.transform.position:F3} gap={gap}");
                return;
            }
            Check(gap < -.1f, $"{id} controller exits during battle gap={gap}");
            Call(H, "MoveInEncounter", inward * 2);
            Check(Vector3.Dot(H.transform.position - center, inward) > .1f, $"{id} controller returns during battle");
        }

        static void StillGuarded(HypnosPort.Room room, string id, Vector3 center, Vector3 inward)
        {
            var from = center + inward;
            var step = -inward * 3;
            // 离开后 ActiveRoom 可以为空。小兵按自身归属的战区判定。
            var limitRoom = Boundary.GetType().GetMethod("LimitRoom", Members | BindingFlags.Static);
            var move = (Vector3)limitRoom.Invoke(null, new object[] { room, from, step, .42f });
            Check(Limit(from, step) == step && (move + inward * .58f).magnitude < .025f,
                id + " only mobs blocked");
        }

        static void Open(string id, Vector3 center, Vector3 inward)
        {
            Check(Limit(center + inward, -inward * 4) == -inward * 4, id + " released");
            Check(Mob(center + inward, -inward * 4) == -inward * 4, id + " mob released");
        }

        static Monster[] Alive(MonsterGate gate) =>
            ((IEnumerable)typeof(MonsterGate).GetField("living", Members).GetValue(gate)).Cast<Monster>()
            .Where(m => m && m.health > 0).ToArray();

        static void Shoot(Monster target, float damage)
        {
            var hit = target.GetComponentsInChildren<Collider>().First(c => c.enabled);
            target.Hit(hit, target.polarity, damage, 1f);
        }

        static IEnumerable LeaveFactory(HypnosPort.Room room, Vector3 point, Vector3 inward)
        {
            var gate = room.波次;
            for (int i = 0; i < 240 && gate.HasPendingSpawns; ++i) yield return null;
            yield return null;
            var original = Alive(gate);
            Check(gate.WavesStarted == 1 && !gate.HasPendingSpawns && original.Length >= 2,
                $"FAC01 first wave deployed count={original.Length}");
            if (original.Length < 2) yield break;
            var injured = original[1];
            float before = injured.health;
            Shoot(original[0], original[0].health + 1);
            Shoot(injured, before * .25f);
            float remaining = injured.health;
            var survivors = original.Skip(1).ToArray();
            Check(original[0].health <= 0 && remaining > 0 && remaining < before, $"FAC01 kill one, damage another hp={remaining}/{before}");

            void Verify(string stage)
            {
                var alive = Alive(gate);
                Check(!gate.Unlocked && gate.WavesStarted == 1 && !gate.Reward.Granted && !gate.HasPendingSpawns &&
                      alive.Length == survivors.Length && survivors.All(m => m && alive.Contains(m)) &&
                      injured && Mathf.Approximately(injured.health, remaining),
                    $"FAC01 {stage} same surviving instances, HP, wave, no reward alive={alive.Length}");
                StillGuarded(room, "FAC01 " + stage, point, inward);
                if (!injured) return;
                var pos = injured.transform.position;
                var through = point - pos - inward * 5;
                through.y = 0;
                var allowed = (Vector3)Call(injured, "LimitEncounterStep", through);
                Check(Vector3.Dot(pos + allowed - point, inward) >= -.01f,
                    $"FAC01 {stage} bound mob stays inside from={pos:F2} step={allowed:F2}");
            }

            // 用击退退出入口，再将玩家移至远离工厂的盐仓地面。盐仓此时未解锁。
            H.ApplyKnockback(-inward, 30);
            for (int i = 0; i < 10; i++) yield return null;
            Check(Vector3.Dot(H.transform.position - point, inward) < -.5f, "FAC01 knockback exits during battle");
            Place(new Vector3(52, .15f, 40));
            for (int i = 0; i < 180; ++i) yield return null;
            Check(H.health > 0 && H.Deaths == 1 && Vector3.Distance(H.transform.position, point) > 65,
                $"FAC01 away for six seconds pos={H.transform.position:F2}");
            Verify("away");
            var terminal = H.arena.GetComponent<HypnosPort>().记忆体
                .Where(t => t && t.复活位置 && t.isActiveAndEnabled)
                .OrderBy(t => (t.transform.position - H.arena.spawnPosition).sqrMagnitude).First();
            Place(terminal.复活位置.position + Vector3.up * .05f);
            H.health = H.balance.生命上限 * .5f;
            Call(terminal, "Upload", H);
            for (int i = 0; i < 10; i++) yield return null;
            Check(terminal.Uploaded && Mathf.Approximately(H.health, H.balance.生命上限),
                "FAC01 rest at memory terminal restored HP");
            Verify("resupply");
            Place(point - inward);
            Call(H, "MoveInEncounter", inward * 2.45f);
            for (int i = 0; i < 12; ++i) yield return null;
            Check(Vector3.Dot(H.transform.position - point, inward) > .5f, "FAC01 re-entered");
            Verify("re-entry");
            if (!injured) yield break;
            for (int i = 0; i < 60 && injured.Changing; i++) yield return null;
            Shoot(injured, remaining * .25f);
            Check(injured.health > 0 && injured.health < remaining, "FAC01 same injured unit can be hit again");
        }

        static IEnumerable Port()
        {
            var port = H.arena.GetComponent<HypnosPort>();
            var district = H.arena.GetComponent<PortDistrict>();
            Check(port && district && Boundary != null, "official port");
            Call(H, "AttachDebugControls");
            var dev = H.GetComponent<DevDebugController>();
            var east = Vector3.right;
            var north = Vector3.forward;
            // World-space samples independent of the runtime's local trigger calculations.
            var entrances = new (string id, Vector3 point, Vector3 inward, float edge)[]
            {
                ("FAC01", new(-16.6f,.15f,0), -east, 8),
                ("FAC02", new(-35.6f,.15f,0), -east, 7),
                ("FAC03", new(-57.6f,.15f,0), -east, 7),
                ("E1", new(-66,.15f,36.1f), north, 5),
                ("E2", new(-11.7f,6.15f,64), east, 5),
                ("E3", new(52,.15f,36.1f), north, 4),
                ("E5", new(103,.15f,64.35f), north, 3),
                ("E4", new(52,.15f,92.1f), north, 4),
                ("RD01", new(-.1f,.24f,109), -east, 7),
                ("RD02", new(-45.6f,.24f,109), -east, 7),
                ("RD03", new(-45.9f,.24f,143), east, 7),
                ("E6", new(-88.1f,.15f,210), -east, 5),
                ("E7", new(-104,.15f,246.1f), north, 4)
            };
            Check(port.遭遇.Where(r => r.编号 != "P2W").Select(r => r.编号).OrderBy(x => x)
                .SequenceEqual(entrances.Select(e => e.id).OrderBy(x => x)), "all configured small encounters");
            foreach (var (id, point, inward, edge) in entrances)
            {
                var room = port.遭遇.Single(r => r.编号 == id);
                if (!string.IsNullOrEmpty(room.前提)) Call(port, "Finish", room.前提);
                var gate = room.波次;
                Open(id + " before", point, inward);
                Place(point + inward * 1.45f);
                Check(room.触发区.Contains(H.transform.position), id + " inside trigger");
                for (int i = 0; i < 12 && gate.WavesStarted == 0; i++) yield return null;
                Check(gate.WavesStarted > 0 && !gate.Unlocked, id + " first wave");
                CheckEntrance(id, point, inward, edge, freeExit: true);
                if (id == "FAC01")
                {
                    H.Kill();
                    yield return null;
                    Open(id + " death", point, inward);
                    // Recovery uses unscaled time, which need not match the batch capture frame rate.
                    float expires = Time.unscaledTime + H.balance.死亡故障时长 + 8;
                    while (H.Frozen && Time.unscaledTime < expires) yield return null;
                    Check(!H.Frozen && H.Deaths == 1 && gate.WavesStarted == 0,
                        $"respawn outside deaths={H.Deaths} hp={H.health} frozen={H.Frozen} waves={gate.WavesStarted} pos={H.transform.position}");
                    Place(point + inward * 1.45f);
                    for (int i = 0; i < 8; i++) yield return null;
                    CheckEntrance("FAC01 retry", point, inward, edge, freeExit: true);
                    foreach (var step in LeaveFactory(room, point, inward)) yield return step;
                    for (int i = 0; i < 300 && !gate.Unlocked; i++)
                    {
                        foreach (var enemy in Alive(gate))
                            if (enemy.MaxLife > 1 && !enemy.Changing) Shoot(enemy, enemy.health + 1);
                        if (i == 1) StillGuarded(room, "FAC01 wave transition", point, inward);
                        yield return null;
                    }
                }
                else
                {
                    if (id == "E1")
                    {
                        Place(H.arena.spawnPosition);
                        for (int i = 0; i < 3; i++) yield return null;
                        StillGuarded(room, "E1 away", point, inward);
                        int queued = gate.PendingSpawnCount;
                        var group = Alive(gate);
                        for (int i = 0; i < 120; i++) yield return null;
                        Check(queued > 0 && queued == gate.PendingSpawnCount && group.SequenceEqual(Alive(gate)),
                            $"E1 held pending queue count={queued}/{gate.PendingSpawnCount}");
                        Place(point + inward * 1.45f);
                        for (int i = 0; i < 240 && gate.HasPendingSpawns; i++) yield return null;
                        Check(!gate.HasPendingSpawns && group.All(m => Alive(gate).Contains(m)) &&
                              Alive(gate).Length == queued + group.Length, "E1 resumed same queue");
                        for (int i = 0; i < 90; i++) yield return null;
                        var returning = Alive(gate);
                        Place(H.arena.spawnPosition);
                        for (int i = 0; i < 270; i++) yield return null;
                        foreach (var m in returning)
                        {
                            var post = (Vector3)typeof(Monster).GetField("guardPost", Members).GetValue(m);
                            float gap = Vector3.ProjectOnPlane(m.transform.position - post, Vector3.up).magnitude;
                            Check(m.health > 0 && gap < .3f, $"E1 shared spawn returned pos={m.transform.position:F2} post={post:F2} gap={gap:F2}");
                        }
                        Check(dev.StartGate(gate), "debug restart E1");
                        CheckEntrance("E1 restart", point, inward, edge, freeExit: true);
                    }
                    if (id == "E2")
                    {
                        Open("E2 upper floor", point + Vector3.up * 6, inward);
                        var lip = new Vector3(-12.2f, 6.2f, 59.4f);
                        Check(Limit(lip, -east) == -east && Mob(lip, -east).sqrMagnitude < .001f &&
                              Mob(lip, east) == east, "E2 first step only blocks mobs");
                    }
                    if (id == "E4")
                    {
                        var quay = new Vector3(67.9f, .15f, 108);
                        CheckEntrance("E4 east", quay, -east, 3, freeExit: true);
                        Place(H.arena.spawnPosition);
                        for (int i = 0; i < 3; i++) yield return null;
                        StillGuarded(room, "E4 south away", point, inward);
                        StillGuarded(room, "E4 east away", quay, -east);
                        Place(quay - east * 1.45f);
                        for (int i = 0; i < 6; i++) yield return null;
                        Check(gate.WavesStarted > 0, "E4 entered from quay");
                        CheckEntrance("E4 quay re-entry", quay, -east, 3, freeExit: true);
                        CheckEntrance("E4 south after quay entry", point, inward, edge, freeExit: true);
                    }
                    if (id == "RD02") Open("RD02 exit", new Vector3(-45.6f, .24f, 143), -east);
                    Call(dev, "SkipEncounter");
                }
                Check(gate.Unlocked, id + " complete");
                Open(id, point, inward);
                if (id == "FAC01")
                {
                    Place(point + inward);
                    Call(H, "MoveInEncounter", -inward * 2);
                    Check(Vector3.Dot(H.transform.position - point, inward) < -.5f, "returns after clear");
                }
                foreach (var panel in Object.FindObjectsByType<MonsterGate>(FindObjectsSortMode.None))
                    if (panel.Primary == gate) panel.GetComponent<PassageDoor>().RestoreOpen();
                yield return null;
            }

            int Walls() => Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None)
                .Count(c => c.name == "首领战 · 封锁来路" && c.enabled);
            // The official port already owns the three boss boundaries.
            Check(dev.StartBoss(2), "P3 start");
            var nexus = district.路口;
            var south = (Vector3)Call(nexus, "LimitPlayer", H.transform.position, Vector3.back * 90);
            Check(nexus.Active && south.z > -60 && Walls() == 0, "P3 keeps vehicle lanes open");
            var from = H.transform.position;
            var toSouth = Vector3.back * 90 + Vector3.up;
            var stop = Mob(from, toSouth);
            Check(stop.z > -60 && Mathf.Abs(stop.y - 1f) < .001f, "P3 mob blocked, height unchanged " + stop);
            Check(district.Retreat(H) && !nexus.Active, "P3 retreat");
            Check(Mob(from, toSouth) == toSouth, "P3 mob released");

            Check(dev.StartBoss(1), "P2 start");
            Physics.SyncTransforms();
            var bridge = GameObject.Find("首领战 · 封锁来路").GetComponent<Collider>();
            Check(Walls() == 1 && bridge.Raycast(new Ray(new Vector3(97, 1, 0), -east), out _, 3) &&
                (bool)Call(H.arena, "IsDeckBoundary", bridge), "P2 single west wall with weapon exception");
            var deck = new Vector3(97, 1, 0);
            Check(Limit(deck, -east * 4) == -east * 4, "P2 no second wall");
            var deckStep = Mob(deck, -east * 7);
            Check(deckStep.x < -.2f && deckStep.x > -1.6f, "P2 mob stays on deck " + deckStep);
            Call(dev, "SkipEncounter");
            Check(Walls() == 0, "P2 skip");
            Check(Mob(deck, -east * 7) == -east * 7, "P2 mob released");

            Check(dev.StartBoss(0), "P1 start");
            Call(district, "BeginTerminalTest", H, 0, new BossTestLoadout());
            yield return null;
            Physics.SyncTransforms();
            var pit = GameObject.Find("首领战 · 封锁来路").GetComponent<Collider>();
            var threshold = district.炉心位置.TransformPoint(14.3f, 1, 0);
            Check(Walls() == 1 && pit.bounds.Contains(threshold) && pit.bounds.Contains(threshold + north * 2.8f),
                "P1 single wall spans inner shutter");
            var outward = district.炉心位置.right;
            var pitStep = Mob(threshold - outward * 2, outward * 7);
            Check(pitStep.magnitude > .2f && pitStep.magnitude < 2, "P1 mob stays inside " + pitStep);
            Call(district, "DevFinishPit", H);
            yield return null;
            Check(Walls() == 0, "P1 clear");
            Check(Mob(threshold - outward * 2, outward * 7) == outward * 7, "P1 mob released");
        }

        static IEnumerable Tutorial()
        {
            Check(H.Prologue && Boundary != null, "megastructure");
            var entries = Object.FindObjectsByType<MonsterGate>(FindObjectsSortMode.None)
                .Where(g => g.IsPrimary).OrderBy(g => g.transform.position.x).ToArray();
            var first = entries.Single(g => Mathf.Abs(g.transform.position.x - 62.14f) < 1);
            var second = entries.Single(g => Mathf.Abs(g.transform.position.x - 132) < 1);
            var east = Vector3.right;
            var hall = new Vector3(43.4f, 6.18f, 121.1f);
            var door = new Vector3(97.55f, -23.04f, 106);
            Open("before first room", new Vector3(32, 6, 125), east);
            CheckEntrance("guards", hall, east, 11);
            Call(first, "DevFinish");
            Open("guards", hall, east);
            var entry = Object.FindObjectsByType<PassageDoor>(FindObjectsSortMode.None)
                .Single(d => (d.transform.position - new Vector3(97, -23.14f, 106)).sqrMagnitude < 1);
            entry.RestoreOpen();
            Open("gallery before activation", door, east);
            second.Activate();
            CheckEntrance("gallery", door, east, 1.5f);
            Call(second, "DevWithdraw");
            Open("gallery withdrawal", door, east);
            Call(second, "DevBegin");
            CheckEntrance("gallery retry", door, east, 1.5f);
            Call(second, "DevFinish");
            Open("gallery", door, east);

            var stairs = new Vector3(214.5f, 50.5f, 94.25f);
            var side = new Vector3(212.75f, 50.5f, 105);
            Open("roof before activation", stairs, Vector3.back);
            var roof = entries.Single(g => g.name == "停机坪主门");
            roof.Activate();
            for (int i = 0; i < 12 && roof.WavesStarted == 0; i++) yield return null;
            Check(roof.WavesStarted == 1 && !roof.Unlocked, "roof first wave");
            CheckEntrance("roof stair", stairs, Vector3.back, 1.4f);
            CheckEntrance("roof side", side, Vector3.left, 10);
            Open("stair below roof", side - Vector3.up * 10, Vector3.left);
            Call(roof, "DevFinish");
            Check(roof.Unlocked, "roof gate complete");
            Open("roof stair", stairs, Vector3.back);
            Open("roof side", side, Vector3.left);
        }

        static IEnumerable Tower()
        {
            var nyx = H.arena.Nyx;
            Check(nyx && nyx.Phase == 1 && Boundary != null, "tower awake");
            var door = new Vector3(0, .15f, -19.6f);
            CheckEntrance("Nyx", door, Vector3.forward, 7);
            Call(nyx, "DevFinish");
            Open("Nyx finale", door, Vector3.forward);
            for (int i = 0; i < 10 && !nyx.Cleared; i++) yield return null;
            nyx.TakeOver();
            Check(nyx.Phase == 4, "tower takeover");
            CheckEntrance("Sonny", door, Vector3.forward, 7);
            Call(nyx, "DevFinish");
            Open("Sonny finale", door, Vector3.forward);
        }
    }
}
#endif
