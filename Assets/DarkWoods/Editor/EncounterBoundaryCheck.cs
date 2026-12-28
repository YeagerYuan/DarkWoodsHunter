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
        static void Closed(string id, Vector3 center, Vector3 inward, float edge)
        {
            var side = Vector3.Cross(Vector3.up, inward);
            var start = center + inward;
            var sideways = side * .15f + Vector3.up * .45f;
            foreach (float x in new[] { -edge, 0, edge })
            {
                var p = start + side * x;
                var delta = Limit(p, sideways - 9 * inward);
                Check((delta - (sideways - inward)).magnitude < .02f, $"{id} edge {x} / {delta}");
            }
            Check(Limit(center - inward, inward * 3) == inward * 3 &&
                  Limit(center - inward, -inward) == -inward, id + " can enter without being pulled in");
            Place(start);
            Call(H, "MoveInEncounter", -inward * 4);
            float gap = Vector3.Dot(H.transform.position - center, inward);
            Check(gap > -.015f && gap < .1f, $"{id} controller stopped at {H.transform.position:F3} gap={gap}");
        }

        static void Open(string id, Vector3 center, Vector3 inward)
        {
            Check(Limit(center + inward, -inward * 4) == -inward * 4, id + " released");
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
                Closed(id, point, inward, edge);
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
                    Closed("FAC01 retry", point, inward, edge);
                    H.ApplyKnockback(-inward, 30);
                    for (int i = 0; i < 10; i++) yield return null;
                    Check(Vector3.Dot(H.transform.position - point, inward) >= -.015f, "knockback stopped");
                    for (int i = 0; i < 300 && !gate.Unlocked; i++)
                    {
                        foreach (var enemy in Object.FindObjectsByType<Monster>(FindObjectsSortMode.None))
                        {
                            enemy.health = 0;
                            enemy.gameObject.SetActive(false);
                            Object.Destroy(enemy.gameObject);
                        }
                        if (i == 1)
                            Check(!gate.Unlocked && Limit(point + inward, -inward * 3).magnitude < 1.1f,
                                "FAC01 remains sealed during wave transition");
                        yield return null;
                    }
                }
                else
                {
                    if (id == "E1")
                    {
                        Place(H.arena.spawnPosition);
                        for (int i = 0; i < 3; i++) yield return null;
                        Open("E1 withdrawal", point, inward);
                        Check(dev.StartGate(gate), "debug restart E1");
                        Closed("E1 restart", point, inward, edge);
                    }
                    if (id == "E2")
                    {
                        Open("E2 upper floor", point + Vector3.up * 6, inward);
                        var lip = new Vector3(-12.2f, 6.2f, 59.4f);
                        Check(Limit(lip, -east).sqrMagnitude < .001f && Limit(lip, east) == east, "E2 first step");
                    }
                    if (id == "E4")
                    {
                        var quay = new Vector3(67.9f, .15f, 108);
                        Closed("E4 east", quay, -east, 3);
                        Place(H.arena.spawnPosition);
                        for (int i = 0; i < 3; i++) yield return null;
                        Open("E4 south withdrawal", point, inward);
                        Open("E4 east withdrawal", quay, -east);
                        Place(quay - east * 1.45f);
                        for (int i = 0; i < 12 && gate.WavesStarted == 0; i++) yield return null;
                        Check(gate.WavesStarted > 0, "E4 entered from quay");
                        Closed("E4 quay retry", quay, -east, 3);
                        Closed("E4 south after quay entry", point, inward, edge);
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
            Check(district.Retreat(H) && !nexus.Active, "P3 retreat");

            Check(dev.StartBoss(1), "P2 start");
            Physics.SyncTransforms();
            var bridge = GameObject.Find("首领战 · 封锁来路").GetComponent<Collider>();
            Check(Walls() == 1 && bridge.Raycast(new Ray(new Vector3(97, 1, 0), -east), out _, 3) &&
                (bool)Call(H.arena, "IsDeckBoundary", bridge), "P2 single west wall with weapon exception");
            Open("P2 no second wall", new Vector3(95.4f, .1f, 0), east);
            Call(dev, "SkipEncounter");
            Check(Walls() == 0, "P2 skip");

            Check(dev.StartBoss(0), "P1 start");
            Call(district, "BeginTerminalTest", H, 0, new BossTestLoadout());
            yield return null;
            Physics.SyncTransforms();
            var pit = GameObject.Find("首领战 · 封锁来路").GetComponent<Collider>();
            var threshold = district.炉心位置.TransformPoint(14.3f, 1, 0);
            Check(Walls() == 1 && pit.bounds.Contains(threshold) && pit.bounds.Contains(threshold + north * 2.8f),
                "P1 single wall spans inner shutter");
            Call(district, "DevFinishPit", H);
            yield return null;
            Check(Walls() == 0, "P1 clear");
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
            Closed("guards", hall, east, 11);
            Call(first, "DevFinish");
            Open("guards", hall, east);
            var entry = Object.FindObjectsByType<PassageDoor>(FindObjectsSortMode.None)
                .Single(d => (d.transform.position - new Vector3(97, -23.14f, 106)).sqrMagnitude < 1);
            entry.RestoreOpen();
            Closed("gallery", door, east, 1.5f);
            Call(second, "DevWithdraw");
            Open("gallery withdrawal", door, east);
            Call(second, "DevBegin");
            Closed("gallery retry", door, east, 1.5f);
            Call(second, "DevFinish");
            Open("gallery", door, east);

            var stairs = new Vector3(214.5f, 50.5f, 94.25f);
            var side = new Vector3(212.75f, 50.5f, 105);
            Open("roof before activation", stairs, Vector3.back);
            var roof = entries.FirstOrDefault(g => g != first && g != second);
            bool fixture = !roof;
            if (fixture)
            {
                // Exercise a dynamically added gate without changing the locked scene.
                var test = new GameObject("停机坪测试主门");
                test.transform.position = new Vector3(190, 51.4f, 96);
                roof = test.AddComponent<MonsterGate>();
                roof.遭遇启动条件.条件 = EncounterSignal.外部调用;
                var wave = new GateWave();
                wave.怪物清单.Add(new GateGroup
                {
                    怪物 = first.波次.SelectMany(w => w.怪物清单).First(g => g.怪物).怪物,
                    出生位置 = test.transform, 允许攻击 = false, 允许移动 = false
                });
                roof.波次.Add(wave);
                Debug.Log("GATES roof fixture");
                yield return null;
            }
            roof.Activate();
            for (int i = 0; i < 12 && roof.WavesStarted == 0; i++) yield return null;
            Check(roof.WavesStarted == 1 && !roof.Unlocked, "roof first wave");
            Closed("roof stair", stairs, Vector3.back, 1.4f);
            Closed("roof side", side, Vector3.left, 10);
            Open("stair below roof", side - Vector3.up * 10, Vector3.left);
            if (fixture)
            {
                var resident = Object.FindObjectsByType<Monster>(FindObjectsSortMode.None).Single(m => m.health > 0);
                Check(resident.transform.position.y > 49, "roof enemy spawned");
                resident.health = 0;
                resident.gameObject.SetActive(false);
                Object.Destroy(resident.gameObject);
                yield return null;
            }
            else Call(roof, "DevFinish");
            Check(roof.Unlocked, "roof gate complete");
            Open("roof stair", stairs, Vector3.back);
            Open("roof side", side, Vector3.left);
        }

        static IEnumerable Tower()
        {
            var nyx = H.arena.Nyx;
            Check(nyx && nyx.Phase == 1 && Boundary != null, "tower awake");
            var door = new Vector3(0, .15f, -19.6f);
            Closed("Nyx", door, Vector3.forward, 7);
            Call(nyx, "DevFinish");
            Open("Nyx finale", door, Vector3.forward);
            for (int i = 0; i < 10 && !nyx.Cleared; i++) yield return null;
            nyx.TakeOver();
            Check(nyx.Phase == 4, "tower takeover");
            Closed("Sonny", door, Vector3.forward, 7);
            Call(nyx, "DevFinish");
            Open("Sonny finale", door, Vector3.forward);
        }
    }
}
#endif
