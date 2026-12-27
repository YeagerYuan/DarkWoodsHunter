using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace DarkWoods
{
    // The port owns progress and the gate owns one external wave. All moving objects
    // belong to this attempt. No TrafficNexus instance or boss statistics are used.
    [DisallowMultipleComponent, AddComponentMenu("黑暗森林/修普诺斯港/道路训练")]
    public sealed class RoadTraining : MonoBehaviour
    {
        [Serializable] public class Lane
        {
            public Transform 来车, 拦截, 回收;
        }

        [Serializable] public class Wave
        {
            public Transform 红单车, 蓝单车;
            public Lane 汽车;
            public bool 蓝车;
            [Min(0), Tooltip("本波全部完成后留给换弹、移动和回体的秒数。末波立即开门。")]
            public float 清场间歇;
            [Min(.1f), Tooltip("相对本段道路基础预告时长的倍率，补发沿用本波设置。")]
            public float 预告倍率 = 1;
            [Min(.1f), Tooltip("相对本段道路基础车速的倍率。")]
            public float 车速倍率 = 1;
        }

        public string 编号, 前提;
        public HypnosPort.Volume 触发区;
        public Transform 主门点, 次门点, 奖励点;
        public MonsterGate 主门;
        public UnityEvent 训练达成 = new();
        public MonsterData 红单车, 蓝单车;
        public TrafficNexusSettings 反弹配置;
        public Wave[] 波次;
        public bool 避开已占用出生点;
        [Min(.5f)] public float 预告秒数 = 2.3f, 重试间隔 = 2.8f;
        [Min(1)] public float 车速 = 10f, 撞击伤害 = 10f;

        public int WaveIndex { get; private set; }
        public int Returns { get; private set; }
        public int Released { get; private set; }
        public bool Running { get; private set; }
        public bool Completed { get; private set; }
        public Transform Car => car;
        public bool Incoming => state == State.Driving;
        public bool Resting => state == State.Intermission;
        public bool NeedsParry => Running && (state is State.Waiting or State.Warning or State.Driving);
        public IReadOnlyList<Monster> Bikes => bikes;
        readonly List<Monster> bikes = new();
        enum State { Waiting, Warning, Driving, Flying, Done, Intermission }
        State state;
        Transform car, marker;
        float remaining;
        Vector3 takeoff, direction;
        Wave Current => 波次[WaveIndex];
        int ColorIndex => Current.蓝车 ? 1 : 0;

        // 01 resets WavesStarted on withdrawal and on death. A restored gate never
        // starts training. LateUpdate observes both the room and the gate after Update.
        void LateUpdate()
        {
            // A gate can also restore a previously completed room without a local attempt.
            if (主门 && 主门.Unlocked)
            {
                if (Running) CancelAttempt();
                Completed = true;
                return;
            }
            var h = Hunter.Current;
            if (!h || h.gameObject.scene != gameObject.scene || h.health <= 0 ||
                (主门 && (!主门.isActiveAndEnabled || 主门.WavesStarted == 0)))
            {
                if (Running || Completed) CancelAttempt();
                return;
            }
            if (h.cinematic || Time.deltaTime <= 0) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (DevDebugController.FrozenAI) return;
#endif
            if (主门 && !Running && !Completed) BeginAttempt();
            if (!Running) return;
            float dt = Time.deltaTime;
            switch (state)
            {
                case State.Waiting:
                    if ((remaining -= dt) <= 0) Warn(h);
                    break;
                case State.Warning:
                    if ((remaining -= dt) <= 0) state = State.Driving;
                    break;
                case State.Driving: Drive(h, dt); break;
                case State.Flying: Return(dt); break;
                case State.Done:
                    if (bikes.Exists(b => b && b.health > 0)) return;
                    bikes.Clear();
                    if (WaveIndex + 1 < 波次.Length)
                    {
                        remaining = Current.清场间歇;
                        state = State.Intermission;
                        if (remaining <= 0) goto case State.Intermission;
                        break;
                    }
                    Running = false;
                    Completed = true;
                    WaveIndex++;
                    训练达成.Invoke();
                    break;
                case State.Intermission:
                    if ((remaining -= dt) > 0) break;
                    WaveIndex++;
                    StartWave();
                    break;
            }
        }

        public void BeginAttempt()
        {
            if (Running || Completed || !isActiveAndEnabled || 波次 == null || 波次.Length == 0) return;
            Running = true;
            StartWave();
        }

        void StartWave()
        {
            bikes.Clear();
            if (Current.红单车) Bike(Current.红单车, 红单车);
            if (Current.蓝单车) Bike(Current.蓝单车, 蓝单车);
            state = Current.汽车?.来车 ? State.Waiting : State.Done;
            remaining = .45f;
        }

        void Bike(Transform origin, MonsterData data)
        {
            // 玩家已经推进到出生点时，优先改用本段最远的空闲单车点，避免贴脸生成。
            var h = Hunter.Current;
            if (避开已占用出生点 && h && (origin.position - h.transform.position).sqrMagnitude < 25f)
            {
                float best = (origin.position - h.transform.position).sqrMagnitude;
                void Consider(Transform point)
                {
                    if (!point || point == Current.红单车 || point == Current.蓝单车) return;
                    foreach (var bike in bikes)
                        if (bike && (bike.transform.position - point.position).sqrMagnitude < 4f) return;
                    float distance = (point.position - h.transform.position).sqrMagnitude;
                    if (distance <= best) return;
                    best = distance;
                    origin = point;
                }
                foreach (var wave in 波次)
                {
                    Consider(wave.红单车);
                    Consider(wave.蓝单车);
                }
            }
            var root = new GameObject(data.name);
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(origin.position, origin.rotation);
            var box = root.AddComponent<BoxCollider>();
            box.center = Vector3.up * .77f;
            box.size = new Vector3(.84f, 1.54f, 1.98f);
            var rig = NexusVehicleRig.Attach(root.transform, false, data.固定极性, null);
            if (rig) rig.ResetForSpawn();
            var unit = root.AddComponent<Monster>();
            unit.data = data;
            unit.health = data.生命;
            bikes.Add(unit);
        }

        Transform Child(string label, Vector3 point, Quaternion rotation)
        {
            var t = new GameObject(label).transform;
            t.SetParent(transform, false);
            t.SetPositionAndRotation(point, rotation);
            return t;
        }

        void Warn(Hunter h)
        {
            var lane = Current.汽车;
            direction = (lane.回收.position - lane.来车.position).normalized;
            var color = Effects.Polar(ColorIndex);
            car = Child(Current.蓝车 ? "蓝车" : "红车", lane.来车.position, Quaternion.LookRotation(direction));
            var rig = NexusVehicleRig.Attach(car, true, ColorIndex, null);
            if (rig) rig.ResetForSpawn();
            marker = Child("同色盾 · 双箭头", lane.拦截.position + Vector3.up * .06f, Quaternion.LookRotation(-direction));
            Effects.Radius(Effects.Ring(marker, color, .12f), 1.15f);
            for (int i = 0; i < 2; i++)
            {
                var arrow = Effects.Ring(marker, color, .16f);
                arrow.loop = false;
                arrow.positionCount = 3;
                float z = i * .7f;
                arrow.SetPosition(0, new Vector3(-.68f, 0, z - .65f));
                arrow.SetPosition(1, new Vector3(0, 0, z));
                arrow.SetPosition(2, new Vector3(.68f, 0, z - .65f));
            }
            var trace = Effects.Ring(marker, color, .065f);
            trace.loop = false;
            trace.positionCount = 2;
            trace.SetPosition(0, Vector3.forward * 1.3f);
            trace.SetPosition(1, Vector3.forward * Vector3.Distance(lane.拦截.position, lane.来车.position));
            h.FieldSound("Impact", .36f, .8f);
            Released++;
            remaining = Current.预告倍率 > 0 ? Mathf.Max(.5f, 预告秒数 * Current.预告倍率) : 预告秒数;
            state = State.Warning;
        }

        void Drive(Hunter h, float dt)
        {
            var lane = Current.汽车;
            var from = car.position;
            float speed = Current.车速倍率 > 0 ? Mathf.Max(1, 车速 * Current.车速倍率) : 车速;
            car.position = Vector3.MoveTowards(from, lane.回收.position, speed * dt);
            // Swept contact with a 1.8 x 1.3 x 4 m car and the hunter capsule.
            var local = Quaternion.Inverse(car.rotation) * (h.transform.position - from);
            if (Mathf.Abs(local.x) <= 1.19f && local.y >= -1.7f && local.y <= 1.39f &&
                local.z >= -2.29f && local.z <= (car.position - from).magnitude + 2.29f)
            {
                if (h.ParryCar(ColorIndex, 反弹配置, out var reason, out var tint))
                {
                    Returns++;
                    takeoff = car.position;
                    Retire(ref marker);
                    state = State.Flying;
                    remaining = 0;
                    return;
                }
                h.FieldSound("Impact", .92f, .7f);
                h.Hit(撞击伤害, ColorIndex, Shot.近战, direction);
                if (h.health > 0)
                {
                    h.NexusPush(direction, 反弹配置.撞飞米数);
                    if (!string.IsNullOrEmpty(reason)) h.ShowFeedback(reason, tint);
                }
                Retry();
                return;
            }
            if (marker && Vector3.Dot(lane.拦截.position - car.position, direction) < -2.4f) Retire(ref marker);
            if (car.position == lane.回收.position) Retry();
        }

        void Retry()
        {
            Retire(ref marker);
            Retire(ref car);
            remaining = 重试间隔;
            state = State.Waiting;
        }

        void Return(float dt)
        {
            float u = Mathf.Clamp01((remaining += dt) / Mathf.Clamp(反弹配置.弹飞时间, .18f, 2));
            float distance = Mathf.Min(13, Vector3.Distance(takeoff, Current.汽车.来车.position));
            car.SetPositionAndRotation(takeoff - direction * (u * distance) + Vector3.up * (14 * u * (1 - u)),
                Quaternion.AngleAxis(360 * u, Vector3.Cross(Vector3.up, direction)) * Quaternion.LookRotation(direction));
            if (u < 1) return;
            CombatVfx.Burst(car.position + Vector3.up, Effects.Polar(ColorIndex), 18, .16f);
            Retire(ref car);
            state = State.Done;
        }

        static void Retire(ref Transform t)
        {
            if (t) { t.gameObject.SetActive(false); Destroy(t.gameObject); }
            t = null;
        }

        void OnDisable() => CancelAttempt();

        public void CancelAttempt()
        {
            Retire(ref marker);
            Retire(ref car);
            foreach (var bike in bikes)
            {
                if (!bike) continue;
                bike.gameObject.SetActive(false);
                Destroy(bike.gameObject);
            }
            bikes.Clear();
            state = State.Waiting;
            remaining = 0;
            WaveIndex = Returns = Released = 0;
            Running = Completed = false;
        }

        void OnDrawGizmosSelected()
        {
            if (触发区?.中心)
            {
                Gizmos.color = Color.cyan;
                Gizmos.matrix = 触发区.中心.localToWorldMatrix;
                Gizmos.DrawWireCube(Vector3.zero, 触发区.尺寸);
                Gizmos.matrix = Matrix4x4.identity;
            }
            if (波次 == null) return;
            foreach (var wave in 波次)
            {
                var lane = wave?.汽车;
                if (lane == null || !lane.来车 || !lane.回收) continue;
                Gizmos.color = wave.蓝车 ? Color.blue : Color.red;
                Gizmos.DrawLine(lane.来车.position, lane.回收.position);
            }
        }
    }
}
