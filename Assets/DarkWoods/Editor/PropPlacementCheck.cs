using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    // 仅在静音测试副本中以 -batchmode -executeMethod DarkWoods.EditorTools.PropPlacementCheck.Run 启动。
    public static class PropPlacementCheck
    {
        const string Key = "DarkWoods.PropPlacementCheck";
        const string Scenes = "Assets/DarkWoods/Game/Scenes/";
        const string Supplies = "Assets/DarkWoods/Game/Prefabs/关卡物资/";
        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        static Hunter Hero => Hunter.Current;
        static IEnumerator steps;
        static int errors, frame, passes;
        static double deadline;

        public static void Run()
        {
            if (!Application.isBatchMode) return;
            SessionState.SetBool(Key, true);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Scenes + "新手教程关_巨构版.unity");
            DebugPlay.Enable();
            EditorApplication.delayCall += EditorApplication.EnterPlaymode;
        }

        [InitializeOnLoadMethod]
        static void Init()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
                SessionState.EraseBool(Key);
                Application.logMessageReceived += (msg, stack, type) =>
                {
                    if (type is LogType.Exception or LogType.Error or LogType.Assert) errors++;
                };
                deadline = EditorApplication.timeSinceStartup + 480;
                Time.captureDeltaTime = 1f / 30;
                steps = Inspect();
                EditorApplication.update += Tick;
            };
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new Exception("timeout");
                if (frame == Time.frameCount) return;
                frame = Time.frameCount;
                if (steps.MoveNext()) return;
                Debug.Log($"PROPS COMPLETE {passes} passed, {errors} errors");
                EditorApplication.Exit(errors == 0 ? 0 : 1);
            }
            catch (Exception e)
            {
                Debug.LogError("PROPS EXCEPTION " + e);
                EditorApplication.Exit(1);
            }
        }

        static void Check(bool ok, string message)
        {
            if (!ok) Debug.LogError("PROPS FAIL " + message);
            else { passes++; Debug.Log("PROPS PASS " + message); }
        }

        static void Shot(string name, Vector3 from, Vector3 focus, float angle)
        {
            var cam = new GameObject("物资观察机位").AddComponent<Camera>();
            cam.CopyFrom(Hero.eye);
            cam.enabled = false;
            cam.useOcclusionCulling = false;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = Hero.eye.GetUniversalAdditionalCameraData().renderPostProcessing;
            cam.nearClipPlane = .018f;
            cam.fieldOfView = angle;
            cam.transform.position = from;
            cam.transform.LookAt(focus);
            LeviathanCheck.CaptureFrame(cam, "Props/" + name, 1104, 720);
            Object.Destroy(cam.gameObject);
        }

        static bool Supported(Transform t, float halfWidth, float halfDepth)
        {
            foreach (int i in new[] { -1, 1 })
            foreach (int j in new[] { -1, 1 })
            {
                var point = t.TransformPoint(halfWidth * i, .25f, halfDepth * j);
                if (!Physics.RaycastAll(point, Vector3.down, .45f, -1, QueryTriggerInteraction.Ignore)
                    .Any(h => h.normal.y > .8f && !h.transform.GetComponentInParent<MemoryTerminal>() && !h.rigidbody))
                    return false;
            }
            return true;
        }

        static void Stations(string id)
        {
            var stations = Object.FindObjectsByType<MemoryTerminal>(FindObjectsSortMode.None)
                .OrderBy(t => t.transform.position.x).ToArray();
            Check(stations.Length > 0 && (id != "Tutorial" || stations.Length == 2) &&
                (id != "Port" || stations.Length == 8), id + " terminals " + stations.Length);
            var ctrl = Hero.GetComponent<CharacterController>();
            var origin = Hero.transform.position;
            ctrl.enabled = false;
            var nearby = typeof(MemoryTerminal).GetMethod("Nearby", BindingFlags.Static | BindingFlags.NonPublic);
            var printer = typeof(MemoryTerminal).GetField("printer", Private);
            int index = 0;
            foreach (var station in stations)
            {
                var device = (Component)printer.GetValue(station);
                Check(device && station.屏幕 && !device.GetComponentInChildren<Collider>(true), station.name + " paired");
                if (!device || !station.屏幕) continue;
                var term = station.屏幕.GetComponentInParent<DeviceRig>().transform;
                var cabin = device.transform;
                var mark = station.复活位置;
                var delta = cabin.InverseTransformPoint(term.position);
                string name = id + ++index;
                bool adjacent = Mathf.Abs(Mathf.Abs(delta.x) - 1.55f) < .02f && Mathf.Abs(delta.z) < 2.12f &&
                    Mathf.Abs(delta.y) < .23f;
                bool belowPlatform = id == "Legacy" && Mathf.Abs(delta.x) is > 2.3f and < 3 &&
                    Mathf.Abs(delta.z) < .02f && delta.y is > .4f and < 1.5f;
                Check((adjacent || belowPlatform) && Vector3.Dot(term.forward, cabin.forward) > .999f &&
                    Vector3.ProjectOnPlane(cabin.position - mark.position, Vector3.up).sqrMagnitude < .001f,
                    $"{name} {station.name} computer={term.position:F3} printer={cabin.position:F3} delta={delta:F3} yaw={term.eulerAngles.y}");
                bool feet = Supported(term, .31f, .31f), basePlate = Supported(cabin, .6f, .6f);
                Check(feet && basePlate, $"{name} supporting surface console={feet}, printer={basePlate}");
                Hero.transform.position = term.position + term.forward * 1.32f + Vector3.up * .03f;
                Physics.SyncTransforms();
                bool here = (MemoryTerminal)nearby.Invoke(null, new object[] { Hero }) == station;
                if (!here && Physics.Linecast(Hero.transform.position + Vector3.up * 1.35f, station.屏幕.bounds.center,
                    out var hit, -1, QueryTriggerInteraction.Ignore))
                    Debug.Log("PROPS BLOCK " + name + " " + hit.transform.name);
                Hero.transform.position = term.position + term.forward * (station.交互距离 + .6f);
                bool far = (MemoryTerminal)nearby.Invoke(null, new object[] { Hero }) == station;
                Check(here && !far, $"{name} F in front={here} beyond={far} reach={station.交互距离}");
                Hero.transform.position = origin;
                var center = cabin.position + cabin.right * .61f + Vector3.up * 1.21f;
                Shot(name, center + cabin.forward * 3.15f + Vector3.up * .56f, center, 65);
            }
            ctrl.enabled = true;
            Physics.SyncTransforms();
        }

        static void Pistols()
        {
            var items = Object.FindObjectsByType<ArenaObject>(FindObjectsSortMode.None)
                .Where(i => i.类型 == Role.散落物资 && i.LooseKind is Item.红枪 or Item.蓝枪).ToArray();
            Check(items.Length == 2 && items[0].LooseKind != items[1].LooseKind, "two tutorial pistols");
            var rig = Resources.Load<GameObject>("StudioKV5");
            var paint = rig.GetComponentInChildren<MeshRenderer>().sharedMaterial;
            var meshes = rig.GetComponentsInChildren<MeshFilter>().Select(m => m.sharedMesh).ToArray();
            var props = new MaterialPropertyBlock();
            foreach (var gun in items)
            {
                var parts = gun.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
                var box = gun.GetComponent<BoxCollider>();
                var bounds = parts[0].bounds;
                bool red = gun.LooseKind == Item.红枪;
                Check(parts.Length == meshes.Length && parts.All(r =>
                {
                    bounds.Encapsulate(r.bounds);
                    r.GetPropertyBlock(props);
                    return r.sharedMaterial == paint && meshes.Contains(r.GetComponent<MeshFilter>().sharedMesh)
                        && (props.GetFloat("_StudioRed") > .5f) == red;
                }), $"{gun.name} KV5 meshes, paint and slot, parts={parts.Length}");
                Check(Mathf.Abs(bounds.min.y - gun.transform.position.y) < .005f &&
                      Mathf.Abs(bounds.center.z - box.bounds.center.z) < .005f &&
                      Mathf.Abs(bounds.size.z - box.bounds.size.z) < .005f,
                      $"{gun.name} base={bounds.min.y:F3}, visible={bounds.size:F3} pickup={box.bounds.size:F3}");
                var eye = Hero.eye.transform;
                eye.GetPositionAndRotation(out var p, out var q);
                eye.position = bounds.center + new Vector3(-.9f, .75f, 0);
                eye.LookAt(bounds.center);
                Check(Hero.arena.Nearby(Hero) == gun, gun.name + " reticle");
                eye.SetPositionAndRotation(p, q);
                Shot(red ? "Red" : "Blue", bounds.center + new Vector3(.35f, .53f, .1f), bounds.center, 46);
            }

            // 仅在此播放会话进入取枪步骤，验证原物资的拾取与装备链路。
            var signals = typeof(HunterHUD).GetField("signals", Private).GetValue(Hero.GetComponent<HunterHUD>());
            signals.GetType().GetMethod("Complete", Private).Invoke(signals, new object[] { "取枪" });
            foreach (var gun in items)
            {
                gun.Use(Hero);
                Check(!gun.gameObject.activeSelf && Hero.pack.Equipped(gun.LooseKind == Item.红枪 ? 0 : 1)?.kind == gun.LooseKind,
                    gun.name + " picked up and equipped");
            }
        }

        static IEnumerator Chests(string id)
        {
            var core = AssetDatabase.LoadAssetAtPath<GameObject>(Supplies + "巴贝奇的工业核心.prefab");
            var pickup = core.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == "拾取描边").sharedMaterial;
            var chests = Object.FindObjectsByType<ChestOutline>(FindObjectsSortMode.None);
            Check(chests.Length > 0 && chests.All(c => c.GetComponent<ArenaObject>().类型 == Role.搜索容器),
                $"{id} placed chests={chests.Length}");
            Check(Object.FindObjectsByType<ArenaObject>(FindObjectsSortMode.None)
                .Where(i => i.类型 == Role.搜索容器).All(i => i.GetComponent<ChestOutline>()), id + " all chests covered");
            if (chests.Length == 0) yield break;
            foreach (var placed in chests.OrderBy(c => c.transform.position.y))
            {
                var box = placed.GetComponent<LootContainer>();
                var name = id + (box.transform.position.y > 10 && !Hero.Prologue ? "Upper" : "");
                var check = InspectChest(box, pickup, name);
                while (check.MoveNext()) yield return null;
            }
            var rewardCheck = Rewards(id, pickup);
            while (rewardCheck.MoveNext()) yield return null;
        }

        static IEnumerator InspectChest(LootContainer box, Material pickup, string id)
        {
            var eye = Hero.eye.transform;
            eye.GetPositionAndRotation(out var start, out var rotation);
            eye.position = box.transform.TransformPoint(0, 1.42f, -1.2f);
            eye.LookAt(box.transform.position + Vector3.up * .29f);
            Check(Hero.arena.Nearby(Hero) == box.GetComponent<ArenaObject>(), id + " chest reticle");
            eye.SetPositionAndRotation(start, rotation);
            var rims = box.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && r.name == "拾取描边").ToArray();
            Check(rims.Length == (Hero.Prologue ? 6 : 2) && rims.All(r =>
                r.sharedMaterials.All(m => m == pickup) && r.GetComponent<MeshFilter>().sharedMesh ==
                r.transform.parent.GetComponent<MeshFilter>().sharedMesh), id + " shared pickup outline and meshes");
            Check(rims.Any(r => r.transform.IsChildOf(box.箱盖)), id + " lid outline follows hinge");
            var target = box.transform.position + Vector3.up * .44f;
            var from = target + box.transform.rotation * new Vector3(-.56f, .87f, -1.98f);
            Shot(id + "Closed", from, target, 39);
            box.BeginSearch();
            typeof(LootContainer).GetMethod("OpenLid", Private).Invoke(box, new object[] { true });
            for (int i = 0; i < 50 && box.Opening; i++) yield return null;
            Check(box.Opened && !box.Opening && rims.All(r => !r.forceRenderingOff), id + " open with supplies");
            Shot(id + "Open", from, target, 39);
            var rest = box.Inventory.items.ToArray();
            box.Inventory.items.Clear();
            yield return null;
            yield return null;
            Check(rims.All(r => r.forceRenderingOff), id + " empty");
            Shot(id + "Empty", from, target, 39);
            box.Inventory.items.AddRange(rest);
            yield return null;
            yield return null;
            Check(rims.All(r => !r.forceRenderingOff), id + " refilled");

            var bounds = box.箱盖.GetComponentInChildren<MeshRenderer>().bounds;
            if (!Hero.Prologue)
            {
                var hits = Physics.OverlapBox(bounds.center, bounds.extents, Quaternion.identity,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                Check(hits.All(hit => hit.transform.IsChildOf(box.transform)), id + " opened lid clear of walls");
            }
        }

        static IEnumerator Rewards(string id, Material pickup)
        {
            var go = new GameObject("战斗奖励实测");
            go.transform.position = Hero.transform.position + Hero.transform.forward * 2.5f;
            var reward = go.AddComponent<EncounterReward>();
            reward.宝箱预制体 = AssetDatabase.LoadAssetAtPath<LootContainer>(Supplies + "宝箱.prefab");
            Check(reward.TryGrant(), id + " grant");
            for (int i = 0; i < 4; i++) yield return null;
            Check(reward.Chest && reward.Chest.GetComponent<ChestOutline>() && !reward.Chest.Opened &&
                reward.Chest.GetComponentsInChildren<MeshRenderer>().Count(r => r.enabled && r.sharedMaterial == pickup)
                    == (Hero.Prologue ? 6 : 2), id + " runtime reward");
            if (!reward.Chest) yield break;
            var state = reward.Capture();
            state.opened = true;
            state.items.Clear();
            Object.Destroy(reward.Chest.gameObject);
            Object.Destroy(reward);
            yield return null;
            var restored = go.AddComponent<EncounterReward>();
            restored.宝箱预制体 = AssetDatabase.LoadAssetAtPath<LootContainer>(Supplies + "宝箱.prefab");
            restored.Restore(state);
            for (int i = 0; i < 4; i++) yield return null;
            Check(restored.Chest && restored.Chest.Opened && restored.Chest.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.sharedMaterial == pickup).All(r => r.forceRenderingOff), id + " restored empty reward");
        }

        static IEnumerator Inspect()
        {
            foreach (var (scene, id) in new[]
            {
                ("新手教程关_巨构版", "Tutorial"), ("修普诺斯港", "Port"),
                ("修普诺斯港_雨后遗城", "Rain"), ("修普诺斯港（原版）", "Original"), ("新手教程关", "Legacy")
            })
            {
                if (id != "Tutorial")
                {
                    var load = EditorSceneManager.LoadSceneAsyncInPlayMode(Scenes + scene + ".unity",
                        new LoadSceneParameters(LoadSceneMode.Single));
                    while (!load.isDone) yield return null;
                }
                for (int i = 0; i < 25; i++) yield return null;
                Check(Hero && Hero.arena.gameObject.scene.name == scene, "entered " + scene);
                Stations(id);
                if (id == "Tutorial")
                {
                    Pistols();
                    var spare = new GameObject("独立电脑");
                    spare.transform.position = Vector3.up * 160;
                    var single = spare.AddComponent<MemoryTerminal>();
                    yield return null;
                    yield return null;
                    Check(single.屏幕 && typeof(MemoryTerminal).GetField("printer", Private).GetValue(single) == null,
                        "standalone terminal without printer");
                    Object.Destroy(spare);
                }
                if (id is "Tutorial" or "Port")
                {
                    var check = Chests(id);
                    while (check.MoveNext()) yield return null;
                }
                if (id == "Legacy")
                    Check(Object.FindObjectsByType<ArenaObject>(FindObjectsSortMode.None)
                        .Count(i => i.transform.Find("Orchid_Red") || i.transform.Find("Orchid_Blue")) == 2, "legacy pistols");
            }
        }
    }
}
