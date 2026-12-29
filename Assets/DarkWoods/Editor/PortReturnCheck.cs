#if UNITY_EDITOR_WIN
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    // 在静音副本加载正式港区。测试只安排玩家站位，单车和汽车由正常的 Update / LateUpdate 驱动。
    public static class PortReturnCheck
    {
        const string Ticket = "DarkWoods.PortReturnCheck";
        const string Scene = "Assets/DarkWoods/Game/Scenes/修普诺斯港.unity";
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static Hunter Hero => Hunter.Current;
        static IEnumerator script;
        static int lastFrame, checks, errors;
        static double deadline;

        public static void Run()
        {
            if (!Application.isBatchMode || !File.ReadAllText("ProjectSettings/AudioManager.asset").Contains("m_DisableAudio: 1"))
                throw new InvalidOperationException("请在静音副本运行道路撤离检查。");
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene);
            SessionState.SetBool(Ticket, true);
            EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Init()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Ticket, false)) return;
                SessionState.EraseBool(Ticket);
                Time.captureDeltaTime = .05f;
                deadline = EditorApplication.timeSinceStartup + 300;
                Application.logMessageReceived += (message, trace, type) =>
                {
                    if (type is LogType.Error or LogType.Exception or LogType.Assert) errors++;
                };
                script = Play();
                EditorApplication.update += Tick;
            };
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException();
                if (Time.frameCount == lastFrame) return;
                lastFrame = Time.frameCount;
                if (script.MoveNext()) return;
                EditorApplication.update -= Tick;
                Debug.Log($"PORTRETURN DONE checks={checks} errors={errors}");
                EditorApplication.Exit(errors == 0 ? 0 : 2);
            }
            catch (Exception error)
            {
                EditorApplication.update -= Tick;
                Debug.LogError("PORTRETURN FAIL " + error);
                EditorApplication.Exit(1);
            }
        }

        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
            Debug.Log($"PORTRETURN PASS {++checks} {message}");
        }

        static void Place(Vector3 point) => typeof(Hunter).GetMethod("DevPosition", Private)
            .Invoke(Hero, new object[] { point, 0f, true });

        static float Gap(Vector3 a, Vector3 b) => Vector3.ProjectOnPlane(a - b, Vector3.up).magnitude;

        static IEnumerator Play()
        {
            for (int i = 0; i < 45; i++) yield return null;
            Check(Hero && Hero.gameObject.scene.path == Scene, "正式港区");
            typeof(Hunter).GetMethod("AttachDebugControls", Private).Invoke(Hero, null);
            var dev = Hero.GetComponent<DevDebugController>();
            var port = Hero.arena.GetComponent<HypnosPort>();
            foreach (var id in new[] { "RD01", "RD03" })
            {
                var room = port.遭遇.Single(r => r.编号 == id);
                var road = room.波次.GetComponent<RoadTraining>();
                Check(road && dev.StartGate(room.波次), id + " 原主门开战");
                foreach (var step in Recall(room, road)) yield return step;
            }
        }

        static IEnumerable Recall(HypnosPort.Room room, RoadTraining road)
        {
            string id = room.编号;
            bool mixed = id == "RD03";
            // 从第一组单车点沿车道向内取靶位，让真实出生避让逻辑仍能选用该点。
            var first = road.波次[0];
            var marker = first.红单车 ? first.红单车 : first.蓝单车;
            var axis = room.触发区.中心;
            var local = axis.InverseTransformPoint(marker.position);
            local.z += local.z > 0 ? -9f : 9f;
            var target = axis.TransformPoint(local) + Vector3.up * .08f;
            Check(room.触发区.Contains(target), $"{id} 追击靶位 {target:F2}");
            Place(target);
            for (int i = 0; i < 24 && road.Bikes.Count == 0; i++) yield return null;
            Check(road.Running && road.WaveIndex == 0 && road.Bikes.Count > 0, id + " 首波实际生成");
            var bike = road.Bikes[0];
            var home = bike.transform.position;
            Check(Gap(home, marker.position) < .15f, $"{id} 实际出生点 {home:F2} 标记 {marker.position:F2}");
            for (int i = 0; i < 100 && Gap(home, bike.transform.position) < 4; i++) yield return null;
            var last = bike.transform.position;
            Check(Gap(last, home) >= 4 && Gap(last, target) < 6, $"{id} 主动追击至 {last:F2}");
            float full = bike.health;
            bike.Hit(bike.GetComponent<BoxCollider>(), bike.polarity, full * .25f, 1);
            float hp = bike.health;
            Check(hp > 0 && hp < full, $"{id} 留下残血 {hp}/{full}");
            int released = road.Released, returns = road.Returns;
            var car = road.Car;
            if (mixed) Check(released > 0 && car && road.NeedsParry, id + " 撤离时有未完成来车");
            var carStart = car ? car.position : default;
            Place(Hero.arena.spawnPosition);
            Check(Gap(Hero.transform.position, home) > 60, id + " 返回远处整备");

            float peak = 0, drift = 0;
            int moving = 0;
            // 远超预告、驶过和漏车补发的完整周期。逐帧检查，避免只看终点而漏掉瞬移。
            for (int i = 0; i < 260; i++)
            {
                yield return null;
                if (!bike || !road.Running || road.WaveIndex != 0 || !road.Bikes.Contains(bike) ||
                    !Mathf.Approximately(bike.health, hp) || road.主门.Unlocked || road.Completed)
                    throw new InvalidOperationException($"{id} 撤离后单车、血量或波次丢失 frame={i}");
                var now = bike.transform.position;
                float step = Gap(now, last);
                if (step > .001f) moving++;
                peak = Mathf.Max(peak, step);
                if (i >= 160) drift = Mathf.Max(drift, Gap(now, home));
                last = now;
                if (mixed && (!car || road.Car != car || road.Released != released || road.Returns != returns ||
                              Vector3.Distance(car.position, carStart) > .01f))
                    throw new InvalidOperationException($"{id} 远离时仍在发车或来车进度改变 frame={i}");
            }
            Check(moving > 5 && peak <= .36f, $"{id} 连续回位 moving={moving} peak={peak:F3}m");
            Check(drift < .16f, $"{id} 同辆残血单车停在原位 maxDrift={drift:F3}m");
            if (mixed) Check(road.NeedsParry && road.Released == released, $"{id} 远离期间未补发汽车 released={released}");

            Place(target);
            for (int i = 0; i < 48 && Gap(last, bike.transform.position) < 2.5f; i++) yield return null;
            Check(road.Running && road.Bikes.Contains(bike) && Mathf.Approximately(bike.health, hp) &&
                  Gap(bike.transform.position, target) < 7 && road.WaveIndex == 0,
                  $"{id} 返回后同一单车继续追击 pos={bike.transform.position:F2} hp={bike.health}");
            if (!mixed) yield break;
            for (int i = 0; i < 104 && car && Gap(carStart, car.position) < .5f; i++) yield return null;
            Check(car && car == road.Car && road.Incoming && Gap(carStart, car.position) >= .5f &&
                  road.Released == released, id + " 同一辆汽车从原进度继续驶出");
        }
    }
}
#endif
