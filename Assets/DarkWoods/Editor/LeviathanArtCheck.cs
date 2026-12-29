using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using Stage = DarkWoods.Leviathan.Stage;

namespace DarkWoods.EditorTools
{
    // 在静音副本中运行，保留图形设备。只改 PlayMode 内克隆的首领配置。
    public static class LeviathanArtCheck
    {
        const string Key = "DarkWoods.LeviathanArtCheck";
        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        const float Dt = .025f;
        static Leviathan boss;
        static Hunter player;
        static Camera view;
        static IEnumerator test;
        static int frame, errors, checks;
        static double deadline;
        static T Read<T>(string name) => (T)typeof(Leviathan).GetField(name, Private).GetValue(boss);
        static Transform Part(string name) => boss.transform.Find(name);
        static void Require(bool ok, string text)
        {
            if (!ok) throw new InvalidOperationException(text);
            Debug.Log("LV PASS " + ++checks + " " + text);
        }

        public static void Run()
        {
            if (!Application.isBatchMode) return;
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(
                "Assets/DarkWoods/Game/Scenes/利维坦.unity");
            SessionState.SetBool(Key, true);
            EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Install()
        {
            EditorApplication.playModeStateChanged += mode =>
            {
                if (mode != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
                SessionState.EraseBool(Key);
                Time.captureDeltaTime = Dt;
                deadline = EditorApplication.timeSinceStartup + 150;
                Application.logMessageReceived += (message, stack, type) =>
                {
                    if (type is LogType.Error or LogType.Exception or LogType.Assert) errors++;
                };
                test = CheckBattle();
                EditorApplication.update += Tick;
            };
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline)
                    throw new TimeoutException("LV timeout " + boss?.State);
                if (frame == Time.frameCount || Time.frameCount < 8) return;
                frame = Time.frameCount;
                if (test.MoveNext()) return;
                EditorApplication.update -= Tick;
                Debug.Log($"LV DONE checks={checks} errors={errors}");
                EditorApplication.Exit(errors == 0 ? 0 : 1);
            }
            catch (Exception ex)
            {
                EditorApplication.update -= Tick;
                Debug.LogError("LV FAIL " + ex);
                EditorApplication.Exit(1);
            }
        }

        static void Photo(string name, Vector3 from, Vector3 to, float fov)
        {
            view.fieldOfView = fov;
            view.transform.position = boss.transform.TransformPoint(from);
            view.transform.LookAt(boss.transform.TransformPoint(to), boss.transform.up);
            LeviathanCheck.CaptureFrame(view, "LV" + name, 1600, 900);
        }

        static void Stand(float x, float z)
        {
            player.transform.position = boss.transform.TransformPoint(x, .12f, z);
            Physics.SyncTransforms();
        }

        // _Wave 由同一帧的招式倒计时驱动。逐帧检查波前位置，截图另核对遮挡、对比与光晕。
        static void ReadFront(Material mat, int mode, float direction, float t)
        {
            Vector4 data = mat.GetVector("_Wave");
            float actual = mode == 0 ? data.x : mode == 1 ? data.y : data.z;
            float ideal = mode == 0 ? t : mode == 1 ? -2 * direction * (1 - t) : 1 - 2 * t;
            if (Mathf.Abs(mat.GetFloat("_Mode") - mode) > .01f ||
                Mathf.Abs(t - data.w) > .002f || Mathf.Abs(actual - ideal) > .002f ||
                (mode == 0 && Mathf.Abs(data.y) > .002f) || (mode == 1 && Mathf.Abs(data.x - 1) > .002f))
                throw new Exception($"mode {mode} t {t:F3} direction {direction} actual {data} expected {ideal:F3}");
        }

        static IEnumerable Warning(int phase, bool water)
        {
            var c = boss.CurrentPhase;
            var state = water ? Stage.水圈 : Stage.预警;
            bool sweep = !water && c.跃起扫射;
            float seconds = water ? c.水柱预警 : c.激光预警;
            while (boss.State != state) yield return null;
            var stripe = Read<GameObject>("stripe");
            var landing = Read<Transform>("landing");
            var marker = water ? Part("水柱预警 · 波前") : sweep ? landing : stripe.transform;
            var renderer = marker.GetComponent<MeshRenderer>();
            var mat = renderer.sharedMaterial;
            var mesh = marker.GetComponent<MeshFilter>().sharedMesh;
            float dir = Read<float>("sweepDirection");
            var mode = water ? 0 : sweep ? 1 : 2;
            string tag = "P" + phase + (water ? "Water" : sweep ? "Sweep" : "Line");
            Require(renderer.enabled && renderer.gameObject.activeInHierarchy && mat.shader.isSupported &&
                    mat.shader.name == "DarkWoods/Combat/LeviathanWarning" && mesh.subMeshCount == 1,
                $"{tag} active shader, vertices={mesh.vertexCount}");
            if (water)
            {
                var count = Read<IList>("marks").Count;
                Require(count > 0 && (phase != 3 || count > 60) && renderer.sharedMaterials.Length == 1,
                    $"{tag} {count} circles in one mesh");
            }
            else if (sweep)
            {
                Require(Mathf.Abs(dir) == 1 && Mathf.Abs(landing.localPosition.z + c.扫射半程 * dir) < .01f,
                    $"{tag} start and direction {dir}");
                Stand(0, landing.localPosition.z);
            }

            float start = Time.time;
            float hp = player.health;
            int photos = 0;
            while (boss.State == state)
            {
                float progress = Mathf.Clamp01(1 - Read<float>("left") / seconds);
                ReadFront(mat, mode, dir, progress);
                if (player.health < hp || Part("入射 · 激流").gameObject.activeSelf)
                    throw new Exception(tag + " damage or active beam during warning");
                if (photos < 3 && progress >= (photos == 0 ? .18f : photos == 1 ? .5f : .9f))
                {
                    string id = tag + ++photos;
                    if (water)
                    {
                        Photo(id, new(0, 4.25f, -5.4f), Vector3.zero, 50);
                        if (phase == 3 && photos == 2)
                            Photo("Dense", new(0, 40, -14), new(0, 0, 3), 75);
                    }
                    else if (sweep)
                    {
                        var centre = new Vector3(0, 0, landing.localPosition.z);
                        Photo(id, centre + new Vector3(-6, 6, 0), centre, 48);
                    }
                    else Photo(id, new(-5, 15, -15), Vector3.zero, 52);
                }
                yield return null;
            }
            ReadFront(mat, mode, dir, 1);
            float elapsed = Time.time - start;
            Require(photos == 3 && Mathf.Abs(seconds - elapsed) < Dt * 1.5f &&
                    boss.State == (water ? Stage.喷发 : Stage.激光),
                $"{tag} matched warning {elapsed:F3}/{seconds:F3}s and endpoint, no early damage");
            if (water)
            {
                yield return null;
                Require(Mathf.Abs(hp - player.health - c.水柱伤害) < .01f, tag + " water hits centre on eruption");
                if (phase == 1)
                {
                    for (int i = 0; i < 6; i++) yield return null;
                    Photo("Eruption", new(-8, 4, -10), new(0, 3, 0), 58);
                }
            }
            else
            {
                Require(Part("入射 · 激流").gameObject.activeSelf &&
                        Mathf.Abs(hp - player.health - c.激光伤害) < .01f,
                    tag + " unguarded target hit on first laser frame");
            }
        }

        static IEnumerable Laser(int phase)
        {
            var c = boss.CurrentPhase;
            var eye = Read<GameObject>("eye").transform;
            var incoming = Part("入射 · 激流");
            var reflected = Part("反射 · 激流");
            var contact = Part("激流 · 接触光斑");
            var glow = Part("激流 · 接触辉光");
            var impact = Part("鲸盾 · 冲击扩散");
            var landing = Read<Transform>("landing");
            var dir = Read<float>("sweepDirection");
            var tag = "P" + phase;
            float hp = player.health, shield = boss.Shield;
            if (c.跃起扫射)
            {
                float firstZ = landing.localPosition.z;
                for (int i = 0; i < 12; i++) yield return null;
                var centre = new Vector3(0, .08f, landing.localPosition.z);
                float travel = (centre.z - firstZ) * dir;
                Require(travel > 0 && contact.gameObject.activeSelf && glow.gameObject.activeSelf,
                    tag + " follows indicated route, ground contact visible");
                Photo(tag + "Touch", centre + new Vector3(-.8f, 3.2f, -7), centre + Vector3.up * 1.5f, 47);
                Photo(tag + "SweepWide", centre + new Vector3(-5, 6, -15),
                    centre + new Vector3(5, 4, 0), 55);
                Stand(0, centre.z);
            }
            else
            {
                Require(incoming.GetComponent<MeshRenderer>().sharedMaterial.GetVector("_Turn").w > 0,
                    "broadside bend inside continuous shaft");
                Photo("Bend", new(1, 3, -12), new(18, 5.5f, 0), 44);
                Photo("BendWide", new(-4, 5, -22), new(13, 7.5f, 0), 46);
            }

            // 先打向真实甲板，确认汇流点和贴面冲击，随后再对准鲸盾。
            player.slot = 1;
            player.guard = true;
            player.stamina = player.balance.体力上限;
            var point = player.transform.position + boss.transform.forward * 4 - Vector3.up * .12f;
            player.eye.transform.LookAt(point);
            yield return null;
            Require(reflected.gameObject.activeSelf && contact.gameObject.activeSelf &&
                    glow.gameObject.activeSelf && !impact.gameObject.activeSelf && boss.Shield == shield,
                tag + " blocked reflection lands on deck without shield damage");
            if (phase == 1)
                Photo("Blocked", new(-5, 3.3f, 4), new(0, .55f, 2), 54);

            for (int i = 0; i < 10; i++)
            {
                if (landing) Stand(0, landing.localPosition.z);
                player.eye.transform.LookAt(eye);
                yield return null;
            }
            Require(impact.gameObject.activeSelf && reflected.gameObject.activeSelf &&
                    !contact.gameObject.activeSelf && !glow.gameObject.activeSelf &&
                    hp == player.health && Mathf.Abs(shield - boss.Shield - 10 * Dt) < .002f,
                tag + " aimed return transfers impact to whale and drains shield");
            LeviathanCheck.CaptureFrame(player.eye, "LV" + tag + "Shield", 1600, 900);
            var here = boss.transform.InverseTransformPoint(player.transform.position);
            Photo(tag + "Return", here + new Vector3(-4, 4, -13), here + new Vector3(3, 4, 0), 49);
            if (phase == 3)
            {
                player.guard = false;
                Stand(10, 0);
                while (boss.State == Stage.激光 && Read<float>("routeTime") < .5f) yield return null;
                Require(hp == player.health && Mathf.Abs(landing.localPosition.z) < .1f,
                    "standing outside sweep avoids overhead crossing");
                Photo("Overhead", new(-7, 4, -9), new(0, 3, 0), 50);
            }
            player.guard = false;
            Stand(10, 0);
            while (boss.State == Stage.激光) yield return null;
            Require(!reflected.gameObject.activeSelf && !incoming.gameObject.activeSelf &&
                    !contact.gameObject.activeSelf && !impact.gameObject.activeSelf &&
                    !Read<GameObject>("stripe"), tag + " beam and warning cleanup");
        }

        static IEnumerator CheckBattle()
        {
            Require(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "graphics " + SystemInfo.graphicsDeviceType);
            player = Hunter.Current;
            boss = Object.FindFirstObjectByType<Leviathan>();
            Require(player && boss && boss.Alive && boss.配置.Count >= 3 && !player.cinematic &&
                    GameObject.Find("利维坦 · 海上风暴") && boss.State != Stage.入场 &&
                    GameObject.Find("拍舷飞沫") && GameObject.Find("港区运输船") && GameObject.Find("PortGangway(Clone)"),
                    "independent battle starts in the storm with no boarding intro");
            player.enabled = false;
            player.GetComponent<CharacterController>().enabled = false;
            player.health = 10000;
            view = new GameObject("甲板对照机位").AddComponent<Camera>();
            view.CopyFrom(player.eye);
            view.enabled = false;
            view.GetUniversalAdditionalCameraData().renderPostProcessing =
                player.eye.GetUniversalAdditionalCameraData().renderPostProcessing;
            boss.配置 = Object.Instantiate(boss.配置);
            UnityEngine.Random.InitState(122702);
            for (int phase = 1; phase <= 3; phase++)
            {
                var c = boss.配置.阶段[phase - 1];
                Require(c.跃起扫射 == (phase > 1) && c.跨船跃击 == (phase == 3), "phase " + phase + " attack pattern");
                c.开场召唤 = Array.Empty<Group>();
                c.入场等待 = c.水柱间隔 = c.浮出时间 = .1f;
                c.水柱波数 = 1;
                c.首圈锁定玩家 = true;
                c.水柱覆盖率 = phase == 1 ? 1 : phase == 2 ? 18 : 90;
                c.水柱预警 = phase == 1 ? 1.2f : phase == 2 ? 2.8f : 2;
                c.浮标总数 = 1;
                c.蓝光数量 = 0;
                c.拦截时间 = .25f;
                c.预警线最大纵向偏移 = 0;
                Stand(0, 0);
                typeof(Leviathan).GetMethod("BeginPhase", Private).Invoke(boss, new object[] {phase - 1});
                foreach (var step in Warning(phase, true)) yield return step;
                foreach (var step in Warning(phase, false)) yield return step;
                foreach (var step in Laser(phase)) yield return step;
            }
            Object.Destroy(view.gameObject);
        }
    }
}
