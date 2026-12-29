#if UNITY_EDITOR_WIN
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    // 仅在静音副本批处理运行。布置靶位后，由正常 Update 驱动怪物，逐帧采样根节点。
    public static class PatrolMovementCheck
    {
        const string Ticket = "DarkWoods.PatrolMovementCheck";
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static Hunter Hero => Hunter.Current;
        static int lastFrame, passed, errors;
        static double deadline;
        static IEnumerator checks;

        public static void Run()
        {
            if (!Application.isBatchMode || !File.ReadAllText("ProjectSettings/AudioManager.asset").Contains("m_DisableAudio: 1"))
                throw new InvalidOperationException("请在静音副本里执行巡逻机移动检查。");
            SessionState.SetBool(Ticket, true);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(
                "Assets/DarkWoods/Game/Scenes/修普诺斯港.unity");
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
                    if (type is LogType.Exception or LogType.Error or LogType.Assert) errors++;
                };
                checks = Play();
                EditorApplication.update += Tick;
            };
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException();
                if (lastFrame == Time.frameCount) return;
                lastFrame = Time.frameCount;
                if (checks.MoveNext()) return;
                EditorApplication.update -= Tick;
                Debug.Log($"PATROL DONE checks={passed} errors={errors}");
                EditorApplication.Exit(errors == 0 ? 0 : 2);
            }
            catch (Exception ex)
            {
                EditorApplication.update -= Tick;
                Debug.LogError("PATROL FAIL " + ex);
                EditorApplication.Exit(1);
            }
        }

        static void Check(bool success, string label)
        {
            if (!success)
            {
                Debug.LogError("PATROL FAIL " + label);
                return;
            }
            Debug.Log($"PATROL PASS {++passed} {label}");
        }

        static void Invoke(object target, string name, params object[] args) =>
            target.GetType().GetMethod(name, Members).Invoke(target, args);
        static void Place(Vector3 p) => Invoke(Hero, "DevPosition", p, 0f, true);
        static Vector3 Flat(Vector3 delta) => new(delta.x, 0, delta.z);

        static Monster Spawn(string asset, Vector3 point, bool mobile = true, bool armed = false)
        {
            var data = AssetDatabase.LoadAssetAtPath<MonsterData>("Assets/DarkWoods/Game/Data/" + asset + ".asset");
            var unit = Hero.arena.Spawn(data, point);
            if (!unit) throw new InvalidOperationException("无法生成 " + asset);
            var settings = new SpawnSettings { 允许攻击 = armed, 允许移动 = mobile, 出生僵直覆写 = 0 };
            typeof(Monster).GetField("spawnSettings", Members).SetValue(unit, settings);
            Physics.SyncTransforms();
            return unit;
        }

        static IEnumerator ReturnToPost(HypnosPort port, HypnosPort.Room room, Vector3 entry)
        {
            float far = port.小兵回位距离, near = port.小兵重新警戒距离;
            port.小兵回位距离 = 9;
            port.小兵重新警戒距离 = 6;
            bool Asleep(Monster unit) => (bool)typeof(Monster).GetProperty("StandingDown", Members).GetValue(unit);
            var home = entry + new Vector3(-5.5f, 1.25f, 1.7f);
            var unit = Spawn("红色追踪巡逻机器人", home);
            var gun = Spawn("标准巡逻机器人", entry + new Vector3(-4, .51f, -2), false, true);
            var launch = entry + new Vector3(-6, 2.9f, -4);
            var manta = Spawn("机械蝠鲼", launch);
            foreach (var enemy in new[] { unit, gun, manta }) Invoke(enemy, "BindPortRoom", room);
            gun.forcedShot = Shot.直线;
            Place(entry + Vector3.right * 1.5f);
            for (int i = 0; i < 21; i++) yield return null;
            float travelled = Flat(unit.transform.position - home).magnitude;
            Check(travelled > 2 && !Asleep(unit), $"守卫主动追击 distance={travelled:F2}");
            Check(gun.Signal == "直线弹预警", $"固定守卫准备射击 signal={gun.Signal}");
            var bullet = EnemyBolt.Fire(gun, Shot.空中追踪, 0, gun.transform.position + Vector3.up * 1.5f,
                Hero.transform.position, 1, 1);
            var previous = unit.transform.position;
            Place(entry + Vector3.right * 10);
            float peak = 0;
            for (int i = 0; i < 76; i++)
            {
                yield return null;
                Vector3 pos = unit.transform.position;
                peak = Mathf.Max(peak, (pos - previous).magnitude);
                previous = pos;
            }
            var gap = Flat(unit.transform.position - home).magnitude;
            Check(Asleep(unit) && gap < .2f && peak <= .31f, $"追踪机沿路回位 gap={gap:F3} peak={peak:F3}");
            Check(!bullet && Asleep(gun) && !gun.Signal.EndsWith("预警") &&
                  !Object.FindObjectsByType<EnemyBolt>(FindObjectsSortMode.None).Any(b => b.OwnedBy(gun.transform)),
                "固定守卫停火，追踪弹解除");
            Check(Asleep(manta) && Vector3.Distance(manta.transform.position, launch) < .25f,
                $"机械蝠鲼回到原高度 pos={manta.transform.position:F2} post={launch:F2}");
            Place(entry + Vector3.right * 2);
            for (int i = 0; i < 10; ++i) yield return null;
            Check(Asleep(unit) && Flat(unit.transform.position - home).magnitude < .2f, "迟滞区内守卫保持驻守");
            Place(entry + Vector3.left * 1.45f);
            for (int i = 0; i < 18; ++i) yield return null;
            Check(!Asleep(unit) && !Asleep(gun) && Flat(unit.transform.position - home).magnitude > 1,
                "重新接近同一只守卫后恢复追击");
            port.小兵回位距离 = far;
            port.小兵重新警戒距离 = near;
            foreach (var enemy in new[] { unit, gun, manta }) Object.Destroy(enemy.gameObject);
            yield return null;
        }

        static IEnumerator Play()
        {
            for (int i = 0; i < 36; i++) yield return null;
            var port = Hero.arena.GetComponent<HypnosPort>();
            var room = port.遭遇.Single(r => r.编号 == "FAC01");
            var gate = room.波次;
            // 保留门的真实激活和结算逻辑，只让原编队留在出生点，排除击退和火力干扰。
            foreach (var group in gate.波次.SelectMany(w => w.怪物清单))
                group.允许攻击 = group.允许移动 = false;
            var entry = new Vector3(-16.6f, .15f, 0);
            Place(entry + Vector3.left * 1.45f);
            for (int i = 0; i < 12 && gate.WavesStarted == 0; i++) yield return null;
            Check(gate.WavesStarted > 0 && !gate.Unlocked, "正式 FAC01 进入战斗");
            var retreat = ReturnToPost(port, room, entry);
            while (retreat.MoveNext()) yield return null;
            // 把目标设在战区外、撤退距离以内。怪物靠自身追踪逼近同一入口。
            Place(entry + Vector3.right * 2.5f);
            var bike = Spawn("redBike", entry + new Vector3(-2.5f, 0, -1.7f));
            var flyer = Spawn("红色追踪巡逻机器人", entry + new Vector3(-2.5f, 1.25f, 1.7f));
            float bikeEdge = float.MinValue, flyerEdge = float.MinValue;
            for (int i = 0; i < 38; i++)
            {
                yield return null;
                bikeEdge = Mathf.Max(bikeEdge, bike.transform.position.x - entry.x);
                flyerEdge = Mathf.Max(flyerEdge, flyer.transform.position.x - entry.x);
            }
            Check(bikeEdge > -.9f && bikeEdge <= -.79f, $"地面单车逼近来路未越界 max={bikeEdge:F3}");
            Check(flyerEdge > -.9f && flyerEdge <= -.40f, $"悬浮追踪机逼近来路未越界 max={flyerEdge:F3}");
            Check(!gate.Unlocked && gate.WavesStarted > 0, "追踪期间保持交战");
            var origin = entry + new Vector3(-1.4f, .51f, -3.5f);
            var queue = Spawn("标准巡逻机器人", origin);
            Invoke(queue, "BeginSpawnStepAside", origin, Vector3.right, 3f, 1.1f);
            float queueEdge = float.MinValue;
            for (int i = 0; i < 20; ++i)
            {
                yield return null;
                queueEdge = Mathf.Max(queueEdge, queue.transform.position.x - entry.x);
            }
            Check(queueEdge > -.9f && queueEdge <= -.4f, $"出生让位不能穿过来路 max={queueEdge:F3}");
            Object.Destroy(queue.gameObject);
            // 单独一条轨迹，不让追踪中的两只怪在墙边挡住力场。每帧都给出足以穿过入口的推力。
            var pushed = Spawn("标准巡逻机器人", entry + new Vector3(-1.8f, .51f, 2.5f), false);
            yield return null;
            float peakStep = 0, pushedEdge = float.MinValue;
            for (int i = 0; i < 20; i++)
            {
                if (i == 12) Invoke(gate, "DevFinish");
                var from = pushed.transform.position;
                Invoke(pushed, "MoveByField", Vector3.right * 3.5f);
                var to = pushed.transform.position;
                peakStep = Mathf.Max(peakStep, Vector3.Distance(from, to));
                if (i < 12) pushedEdge = Mathf.Max(pushedEdge, to.x - entry.x);
                yield return null;
            }
            Check(pushedEdge > -.9f && pushedEdge <= -.4f, $"质量球持续推力未穿墙 max={pushedEdge:F3}");
            Check(peakStep <= .351f, $"质量球分帧推移 peakStep={peakStep:F3}m");
            Check(gate.Unlocked && pushed.transform.position.x > entry.x + .3f,
                $"同一只巡逻机在清场后可被推过来路 x={pushed.transform.position.x - entry.x:F3}");
            Object.Destroy(pushed.gameObject);
            for (int i = 0; i < 26; ++i) yield return null;
            Check(bike.transform.position.x > entry.x + .15f && flyer.transform.position.x > entry.x + .15f,
                $"清场后两种单位可自行通过 bike={bike.transform.position:F2} flyer={flyer.transform.position:F2}");
            Object.Destroy(bike.gameObject);
            Object.Destroy(flyer.gameObject);

            // 在远离战区的平地上隔离视线、路障和坡度。无射击和玩家输入，固定目标 20 秒。
            var center = new Vector3(260, 60, -135);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = center - Vector3.up * .5f;
            ground.transform.localScale = new Vector3(40, 1, 40);
            Place(center + Vector3.up * .05f);
            var patrol = Spawn("标准巡逻机器人", center + new Vector3(0, .66f, 6));
            Vector3 previous = patrol.transform.position;
            float angle = 0, minAngle = 0, maxAngle = 0, distance = 0, peakSpeed = 0;
            float start = Time.time, last = start, rest = 0, longestRest = 0;
            int stops = 0;
            bool moving = false;
            while (Time.time < start + 20)
            {
                yield return null;
                float dt = Time.time - last;
                if (dt <= 0) continue;
                last = Time.time;
                var p = patrol.transform.position;
                angle += Vector3.SignedAngle(Flat(previous - center), Flat(p - center), Vector3.up);
                minAngle = Mathf.Min(minAngle, angle);
                maxAngle = Mathf.Max(maxAngle, angle);
                float step = Flat(p - previous).magnitude;
                distance += step;
                peakSpeed = Mathf.Max(peakSpeed, Vector3.Distance(p, previous) / dt);
                if (step > .1f * dt)
                {
                    if (moving && rest >= .3f) stops++;
                    moving = true;
                    rest = 0;
                }
                else if (moving)
                {
                    rest += dt;
                    longestRest = Mathf.Max(longestRest, rest);
                }
                previous = p;
            }
            Check(Flat(Hero.transform.position - center).magnitude < .2f && distance > .35f,
                $"目标静止且巡逻机确有位移 path={distance:F2}m");
            Check(maxAngle - minAngle < 175, $"无持续绕圈 angle=[{minAngle:F1},{maxAngle:F1}]");
            Check(stops >= 2, $"多次停稳后重新换位 stops={stops} longestRest={longestRest:F2}s");
            Check(peakSpeed < patrol.data.移速 * 1.35f + .1f, $"平地无位置突跳 peak={peakSpeed:F2}m/s");
            Object.Destroy(patrol.gameObject);
            yield return null;

            var high = Spawn("红色追踪巡逻机器人", center + new Vector3(0, 2.7f, 12));
            previous = high.transform.position;
            last = Time.time;
            float peakVertical = 0;
            for (int i = 0; i < 32; i++)
            {
                yield return null;
                var now = high.transform.position;
                float dt = Time.time - last;
                if (dt <= 0) continue;
                last = Time.time;
                peakVertical = Mathf.Max(peakVertical, Mathf.Abs(now.y - previous.y) / dt);
                previous = now;
            }
            Check(Flat(previous - center).magnitude < 10 && previous.y < center.y + 2 && peakVertical < 10,
                $"高位追踪机连续降高并接近目标 pos={previous:F2} peakY={peakVertical:F2}m/s");
            Object.Destroy(high.gameObject);
            yield return null;

            // 先看见目标并开始追击，再插入实体掩体，排除出生时尚未索敌的情况。
            var chase = Spawn("蓝色追踪巡逻机器人", center + new Vector3(0, 1.4f, 12));
            for (int i = 0; i < 6; i++) yield return null;
            var cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cover.transform.position = center + new Vector3(0, 1.5f, 6.5f);
            cover.transform.localScale = new Vector3(3f, 3f, .5f);
            Physics.SyncTransforms();
            float side = 0, peak = 0;
            previous = chase.transform.position;
            for (int i = 0; i < 112; i++)
            {
                yield return null;
                var p = chase.transform.position;
                peak = Mathf.Max(peak, (p - previous).magnitude);
                side = Mathf.Max(side, Mathf.Abs(p.x - center.x));
                previous = p;
            }
            Check(side > 1.5f && Flat(previous - Hero.transform.position).magnitude <= chase.data.近战攻击距离 && peak < .31f,
                $"追踪机绕开实体掩体后继续逼近 pos={previous:F2} side={side:F2}m peakStep={peak:F2}m");
            Object.Destroy(cover);
            Object.Destroy(chase.gameObject);
            yield return null;

            var lower = Spawn("标准巡逻机器人", center + new Vector3(0, .66f, 9), false);
            var above = Spawn("蓝色追踪巡逻机器人", center + new Vector3(0, 1.4f, 9));
            float maxY = above.transform.position.y;
            for (int i = 0; i < 16; i++)
            {
                yield return null;
                maxY = Mathf.Max(maxY, above.transform.position.y);
            }
            Check(maxY < center.y + 2 && lower.health > 0, $"巡逻机不会把同伴当作地面而弹高 maxY={maxY - center.y:F3}");
            Object.Destroy(above.gameObject);
            Object.Destroy(lower.gameObject);
            yield return null;

            // 关闭攻击时，近战追击不应靠碰撞体持续推动玩家。
            var drift = Flat(Hero.transform.position - center).magnitude;
            Check(drift < .15f, $"追踪机停在攻击距离内，未命中不推人 drift={drift:F3}m");
            Place(center + Vector3.up * .05f);
            var ranged = Spawn("标准巡逻机器人", center + new Vector3(0, .66f, 2.6f));
            for (int i = 0; i < 38; i++) yield return null;
            float near = Flat(ranged.transform.position - Hero.transform.position).magnitude;
            Check(near > 5 && near < 8 && Flat(Hero.transform.position - center).magnitude < .2f,
                $"贴近后主动拉开 dist={near:F2}m player={Hero.transform.position:F2}");
            var far = center - Vector3.forward * 8;
            Place(far + Vector3.up * .05f);
            for (int i = 0; i < 62; i++) yield return null;
            float closed = Flat(ranged.transform.position - Hero.transform.position).magnitude;
            Check(closed > 4 && closed < 9 && Flat(Hero.transform.position - far).magnitude < .2f,
                $"拉远后重新逼近并刹停 dist={closed:F2}m");
            Object.Destroy(ranged.gameObject);
            yield return null;

            Place(center + Vector3.up * .05f);
            var gunner = Spawn("标准巡逻机器人", center + new Vector3(0, .66f, 6), armed: true);
            gunner.forcedShot = Shot.直线;
            previous = gunner.transform.position;
            float steady = 0;
            bool fired = false;
            for (int i = 0; i < 48; i++)
            {
                yield return null;
                var p = gunner.transform.position;
                if (gunner.Signal == "直线弹预警" && (p - previous).sqrMagnitude < 1e-6f) steady += Time.deltaTime;
                previous = p;
                if (Object.FindObjectsByType<EnemyBolt>(FindObjectsSortMode.None).Any(b =>
                        b.kind == Shot.直线 && (b.transform.position - p).sqrMagnitude < 9))
                {
                    fired = true;
                    break;
                }
            }
            Check(steady >= .25f && fired, $"预警中停稳后实际发射直线弹 steady={steady:F2}s fired={fired}");
            Object.Destroy(gunner.gameObject);
            for (int i = 0; i < 18; i++) yield return null;
            Place(center + Vector3.up * .05f);
            var attacker = Spawn("红色追踪巡逻机器人", center + new Vector3(0, 1.4f, 4), armed: true);
            for (int i = 0; i < 24; i++) yield return null;
            var impact = center.z - Hero.transform.position.z;
            Check(attacker && impact > .25f, $"追踪机实际近战命中仍击退玩家 distance={impact:F2}m");
        }
    }
}
#endif
