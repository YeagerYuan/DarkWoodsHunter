using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    // 潮汐 09 道路自动驾驶模块：靠右行驶、限速 50 km/h、入弯减速、障碍避让/刹停、
    // 玩家按 WASD 或空格立即切回手动、到达终点自动刹停并提示。
    [DisallowMultipleComponent]
    public sealed class TideCarAutopilot : MonoBehaviour
    {
        public const float MaxCruiseKph = 50f;
        const float TurnMinKph = 18f;
        const float ArriveRadius = 4.6f;

        TideCar car;
        readonly List<Vector3> route = new();
        int cursor;
        float stuckTimer;
        float recoverUntil;
        int recoverAttempts;
        float smoothRunTime;
        bool brakingToStop;

        public bool Active { get; private set; }
        public Vector3 Destination { get; private set; }
        public IReadOnlyList<Vector3> Route => route;

        public float RemainingMeters
        {
            get
            {
                if (!Active || route.Count == 0) return 0;
                float sum = Vector3.Distance(Flat(transform.position), Flat(route[Mathf.Min(cursor, route.Count - 1)]));
                for (int i = cursor; i < route.Count - 1; i++) sum += Vector3.Distance(route[i], route[i + 1]);
                return sum;
            }
        }

        public static TideCarAutopilot For(TideCar target)
        {
            if (!target) return null;
            var ap = target.GetComponent<TideCarAutopilot>();
            if (!ap) ap = target.gameObject.AddComponent<TideCarAutopilot>();
            ap.car = target;
            return ap;
        }

        void Awake() => car = GetComponent<TideCar>();

        public bool StartTo(Vector3 targetWorld, out string message)
        {
            if (!car) car = GetComponent<TideCar>();
            if (!car || !car.Driver) { message = "请先上车驾驶载具后再使用自动导航"; return false; }
            if (car.transform.position.y < -1.5f)
            {
                message = "请先将车辆驶出地下车库至地面道路再开启自动导航";
                return false;
            }
            if (!HarbourGrid.InCity(car.transform.position, 28f))
            {
                message = "请先将车辆开回城区道路再开启自动导航";
                return false;
            }
            if (!HarbourRoadGraph.TryPickRoadPoint(targetWorld, out var snapped))
            {
                message = "请选择马路上的地点作为自动导航目的地";
                return false;
            }
            var pts = HarbourRoadGraph.BuildRoute(car.transform.position, car.transform.forward, snapped);
            if (pts == null || pts.Count == 0) { message = "未能生成有效道路导航路径"; return false; }

            route.Clear();
            route.AddRange(pts);
            Destination = route[route.Count - 1];
            cursor = 0;
            stuckTimer = 0;
            recoverUntil = 0;
            recoverAttempts = 0;
            smoothRunTime = 0;
            brakingToStop = false;
            Active = true;
            car.Driver.DriveNotice($"自动导航已开启（{RemainingMeters:F0}m · 限速 50 km/h · 按 WASD/空格接管）", 3f);
            message = "自动导航已启动";
            return true;
        }

        public void Cancel(string notice = "已取消自动导航")
        {
            if (!Active) return;
            Active = false;
            brakingToStop = false;
            route.Clear();
            if (car)
            {
                car.SetDrive(Vector2.zero, false);
                if (!string.IsNullOrEmpty(notice) && car.Driver) car.Driver.DriveNotice(notice, 2.2f);
            }
        }

        void FixedUpdate()
        {
            if (!Active) return;
            if (!car || !car.Driver) { Cancel(null); return; }

            var pos = Flat(car.transform.position);
            var fwd = Flat(car.transform.forward).normalized;
            float speed = car.Longitudinal;
            float kph = car.Kph;

            // 推进路点游标
            while (cursor < route.Count - 1 && Vector3.Distance(pos, Flat(route[cursor])) < 6.2f) cursor++;
            float distGoal = Vector3.Distance(pos, Flat(Destination));

            // 到达判定
            if (brakingToStop || (cursor >= route.Count - 1 && distGoal <= ArriveRadius))
            {
                brakingToStop = true;
                car.SetDrive(new Vector2(0, speed > .4f ? -.8f : 0), true);
                if (kph < 1.5f)
                {
                    Active = false;
                    brakingToStop = false;
                    route.Clear();
                    car.SetDrive(Vector2.zero, false);
                    car.Driver.DriveNotice("已到达自动导航目的地", 2.8f);
                }
                return;
            }

            // 脱困倒车状态（若前方被静态车或障碍长时间顶住）
            if (Time.time < recoverUntil)
            {
                if (ProbeRearBlocked(4.2f))
                {
                    recoverUntil = 0;
                    car.SetDrive(Vector2.zero, true);
                    if (recoverAttempts >= 3)
                        Cancel("前后道路受阻，已切回手动驾驶");
                    return;
                }
                var targetDir = (Flat(LookaheadPoint(pos, 7f)) - pos).normalized;
                float side = Vector3.SignedAngle(fwd, targetDir, Vector3.up) >= 0 ? -1f : 1f;
                car.SetDrive(new Vector2(side * .85f, -.55f), false);
                return;
            }

            // 纯跟踪前视点
            float lookDist = Mathf.Clamp(4.8f + Mathf.Max(0, speed) * .58f, 4.8f, 13.5f);
            Vector3 aim = LookaheadPoint(pos, lookDist);
            Vector3 toAim = Flat(aim) - pos;
            if (toAim.sqrMagnitude < .01f) toAim = fwd; else toAim.Normalize();

            float angle = Vector3.SignedAngle(fwd, toAim, Vector3.up);
            float steer = Mathf.Clamp(angle / 30f, -1f, 1f);

            // 若目标在车后方超过 100°，先低速大角度掉头
            bool sharpTurnBack = Mathf.Abs(angle) > 105f;

            // 根据前方弯道折角与终点距离计算目标车速（最高 50 km/h）
            float turnSeverity = UpcomingTurnSeverity();
            float targetKph = Mathf.Lerp(MaxCruiseKph, TurnMinKph, turnSeverity);
            if (sharpTurnBack) targetKph = 14f;
            if (distGoal < 28f) targetKph = Mathf.Min(targetKph, Mathf.Lerp(10f, MaxCruiseKph, Mathf.InverseLerp(ArriveRadius, 28f, distGoal)));

            // 前方障碍物探测（忽略自身与可撞飞小物件，避让停靠车辆/墙体/栏杆）
            float obstacleFactor = ProbeObstacle(Mathf.Clamp(6f + Mathf.Max(0, speed) * 1.1f, 6f, 20f), out float obsDist);
            if (obstacleFactor <= 0f)
            {
                // 前方极近有不可撞障碍 → 刹停并累计受阻时间
                car.SetDrive(new Vector2(steer, speed > .5f ? -.9f : 0f), true);
                stuckTimer += Time.fixedDeltaTime;
                if (stuckTimer > 2.2f)
                {
                    stuckTimer = 0;
                    if (++recoverAttempts > 3)
                    {
                        Cancel("前方持续受阻，已切回手动驾驶");
                        return;
                    }
                    recoverUntil = Time.time + 1.15f;
                    car.Driver.DriveNotice("前方有障碍，自动倒车绕行", 1.8f);
                }
                return;
            }
            targetKph *= obstacleFactor;

            // 速度环控制
            float throttle;
            bool hand = false;
            float err = targetKph - (speed * 3.6f);
            if (err >= 2f) throttle = Mathf.Clamp01(err / 14f);
            else if (err >= -2.5f) throttle = .14f;
            else throttle = Mathf.Clamp(err / 16f, -1f, -.25f);

            if (speed > 2.5f)
            {
                smoothRunTime += Time.fixedDeltaTime;
                if (smoothRunTime > 2.5f) recoverAttempts = 0;
            }
            else smoothRunTime = 0f;

            if (speed < .5f && throttle > .2f) stuckTimer += Time.fixedDeltaTime;
            else stuckTimer = Mathf.Max(0, stuckTimer - Time.fixedDeltaTime * 2f);
            if (stuckTimer > 3.2f)
            {
                stuckTimer = 0;
                if (++recoverAttempts > 3)
                {
                    Cancel("前方持续受阻，已切回手动驾驶");
                    return;
                }
                recoverUntil = Time.time + 1.1f;
            }

            car.SetDrive(new Vector2(steer, throttle), hand);
        }

        Vector3 LookaheadPoint(Vector3 pos, float dist)
        {
            float accum = 0;
            Vector3 prev = pos;
            for (int i = cursor; i < route.Count; i++)
            {
                Vector3 pt = Flat(route[i]);
                float seg = Vector3.Distance(prev, pt);
                if (accum + seg >= dist && seg > .01f)
                    return Vector3.Lerp(prev, pt, (dist - accum) / seg);
                accum += seg;
                prev = pt;
            }
            return route[route.Count - 1];
        }

        float UpcomingTurnSeverity()
        {
            if (cursor >= route.Count - 2) return 0;
            float maxAngle = 0;
            float scanned = 0;
            for (int i = cursor; i < route.Count - 2 && scanned < 28f; i++)
            {
                var a = Flat(route[i + 1] - route[i]);
                var b = Flat(route[i + 2] - route[i + 1]);
                scanned += a.magnitude;
                if (a.sqrMagnitude < .04f || b.sqrMagnitude < .04f) continue;
                float ang = Vector3.Angle(a, b);
                if (ang > maxAngle) maxAngle = ang;
            }
            return Mathf.InverseLerp(8f, 65f, maxAngle);
        }

        float ProbeObstacle(float range, out float closest)
        {
            closest = range;
            var origin = car.transform.position + Vector3.up * .95f + car.transform.forward * 2.15f;
            var half = new Vector3(.92f, .52f, .25f);
            var hits = Physics.BoxCastAll(origin, half, car.transform.forward, car.transform.rotation, range, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (!h.collider || h.collider.transform.IsChildOf(car.transform)) continue;
                if (h.collider.GetComponentInParent<HarbourBreakable>()) continue; // 路灯/锥桶/杂物允许撞飞
                if (h.collider.GetComponentInParent<Hunter>()) continue;
                if (h.distance < closest) closest = h.distance;
            }
            if (closest < 3.6f) return 0f;
            if (closest < range) return Mathf.InverseLerp(3.6f, range, closest);
            return 1f;
        }

        bool ProbeRearBlocked(float range)
        {
            var origin = car.transform.position + Vector3.up * .95f - car.transform.forward * 2.15f;
            var half = new Vector3(.92f, .52f, .25f);
            var hits = Physics.BoxCastAll(origin, half, -car.transform.forward, car.transform.rotation, range, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (!h.collider || h.collider.transform.IsChildOf(car.transform)) continue;
                if (h.collider.GetComponentInParent<HarbourBreakable>()) continue;
                if (h.collider.GetComponentInParent<Hunter>()) continue;
                if (h.distance < 3.0f) return true;
            }
            return false;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);
    }
}
