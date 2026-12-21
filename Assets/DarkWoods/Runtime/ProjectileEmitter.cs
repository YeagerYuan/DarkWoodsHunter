using System.Collections;
using UnityEngine;

namespace DarkWoods
{
    [AddComponentMenu("DarkWoods/喷射装置")]
    public class ProjectileEmitter : ColorMechanism
    {
        public enum ProjectileKind { 直线弹, 空中追踪弹, 地面机械鼠 }
        [System.Serializable]
        public class Burst
        {
            public GateColor 颜色;
            public ProjectileKind 子弹种类;
            [Min(.1f)] public float 弹速 = 9;
            [Min(0)] public float 单发伤害 = 12, 追踪转速 = 100;
            [Range(1,128)] public int 发数 = 3;
            [Min(0)] public float 连发间隔 = .15f;
            [Range(0,160)] public float 扇形总角度;
            [Tooltip("从本组最后一发开始计时。最后一组等待后回到第一组。")]
            [Min(0)] public float 打完后等待 = 3;
        }

        [Tooltip("留空时沿用单色喷射配置。非空时按列表顺序循环。")]
        public System.Collections.Generic.List<Burst> 循环弹幕 = new();
        public ProjectileKind 子弹种类;
        [Tooltip("蓝色 Z 轴为正前方。")] public Transform 喷口;
        [Min(.1f)] public float 弹速 = 9;
        [Min(0)] public float 单发伤害 = 12;
        [Min(0)] public float 追踪转速 = 100;
        [Range(1,128)] public int 每轮数量 = 3;
        [Tooltip("每秒开始几轮。上一轮尚未射完时，下一轮会等待。")]
        [Min(.01f)] public float 每秒轮数 = .5f;
        [Min(0)] public float 轮内发射间隔 = .15f;
        [Range(0,160)] public float 扇形总角度;
        [Min(0)] public float 启动延迟 = 1;
        public bool 自动启动 = true;
        Coroutine loop;
        int? firing;
        protected override int Indicator => firing ?? (子弹种类==ProjectileKind.地面机械鼠 ? (int)颜色 : -1);

        protected override void OnEnable()
        {
            base.OnEnable();
            if (自动启动) 开始喷射();
        }
        void OnDisable() => 停止喷射();
        public void 开始喷射()
        {
            if (Application.IsPlaying(gameObject) && isActiveAndEnabled && loop == null)
                loop = StartCoroutine(FireLoop());
        }
        public void 停止喷射()
        {
            if (loop != null) StopCoroutine(loop);
            loop = null; firing=null;
        }
        IEnumerator FireLoop()
        {
            if (启动延迟 > 0) yield return new WaitForSeconds(启动延迟);
            while (true)
            {
                if (循环弹幕.Count == 0)
                {
                    float next = Time.time + 1f / Mathf.Max(.01f, 每秒轮数);
                    yield return FireBurst(颜色, 子弹种类, 弹速, 单发伤害, 追踪转速, 每轮数量, 轮内发射间隔, 扇形总角度, null);
                    while (Time.time < next) yield return null;
                }
                else
                {
                    foreach (var burst in 循环弹幕)
                    {
                        if (burst == null) continue;
                        yield return FireBurst(burst.颜色, burst.子弹种类, burst.弹速, burst.单发伤害, burst.追踪转速,
                            burst.发数, burst.连发间隔, burst.扇形总角度, burst.打完后等待);
                    }
                }
                yield return null;
            }
        }
        IEnumerator FireBurst(GateColor color, ProjectileKind kind, float speed, float damage, float turn,
            int shots, float interval, float spread, float? hold)
        {
            int count = Mathf.Clamp(shots, 1, 128);
            for (int i = 0; i < count; i++)
            {
                float angle = count == 1 ? 0 : (i / (count - 1f) - .5f) * spread;
                Emit(angle, color, kind, speed, damage, turn);
                if (i + 1 < count && interval > 0) yield return new WaitForSeconds(interval);
            }
            if (hold > 0) yield return new WaitForSeconds(hold.Value);
        }
        void Emit(float angle, GateColor color, ProjectileKind kind, float speed, float damage, float turn)
        {
            firing=kind==ProjectileKind.地面机械鼠?(int)color:-1;
            var nozzle = 喷口 ? 喷口 : transform;
            var direction = Quaternion.AngleAxis(angle, nozzle.up) * nozzle.forward;
            var origin = nozzle.position;
            Shot shot = kind == ProjectileKind.地面机械鼠 ? Shot.机械鼠 :
                kind == ProjectileKind.空中追踪弹 ? Shot.空中追踪 : Shot.直线;
            if (shot == Shot.机械鼠)
            {
                direction = Vector3.ProjectOnPlane(direction, Vector3.up);
                if (direction.sqrMagnitude < .0001f) direction = Vector3.ProjectOnPlane(nozzle.up, Vector3.up);
                if (direction.sqrMagnitude > 1e-6f) direction.Normalize();
                if (RaycastGround(origin, out var floor))
                    origin = floor.point + Vector3.up * .13f;
            }
            EnemyBolt.FireFrom(transform, shot, (int)color, origin, origin + direction, Mathf.Max(.1f,speed),
                Mathf.Max(0,damage), Mathf.Max(0,turn));
        }
        bool RaycastGround(Vector3 origin, out RaycastHit nearest)
        {
            var hits = Physics.RaycastAll(origin, Vector3.down, Mathf.Infinity, -1, QueryTriggerInteraction.Ignore);
            nearest = default;
            float best = float.PositiveInfinity;
            for (int i = 0; i < hits.Length; i++)
            {
                var c = hits[i];
                if (!c.collider || c.transform.IsChildOf(transform) || c.collider.GetComponentInParent<Hunter>() || c.collider.GetComponentInParent<EnemyBolt>()) continue;
                if (c.distance < best) { best = c.distance; nearest = c; }
            }
            return best < float.PositiveInfinity;
        }
        void OnDrawGizmosSelected()
        {
            var t = 喷口 ? 喷口 : transform;
            Gizmos.color = Indicator<0?Color.white:Effects.Polar(Indicator);
            Gizmos.DrawRay(t.position,t.forward * 2);
            foreach (int side in new[] {-1,1})
                Gizmos.DrawRay(t.position, Quaternion.AngleAxis(side * 扇形总角度 * .5f,t.up) * t.forward * 2);
        }
    }
}
