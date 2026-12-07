using System.Collections;
using UnityEngine;

namespace DarkWoods
{
    [AddComponentMenu("DarkWoods/喷射装置")]
    public class ProjectileEmitter : ColorMechanism
    {
        public enum ProjectileKind { 直线弹, 空中追踪弹, 地面机械鼠 }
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
            loop = null;
        }
        IEnumerator FireLoop()
        {
            if (启动延迟 > 0) yield return new WaitForSeconds(启动延迟);
            while (true)
            {
                float next = Time.time + 1f / Mathf.Max(.01f, 每秒轮数);
                int count = Mathf.Clamp(每轮数量, 1, 128);
                for (int i = 0; i < count; i++)
                {
                    float angle = count == 1 ? 0 : (i / (count - 1f) - .5f) * 扇形总角度;
                    Emit(angle);
                    if (i + 1 < count && 轮内发射间隔 > 0) yield return new WaitForSeconds(轮内发射间隔);
                }
                do { yield return null; } while (Time.time < next);
            }
        }
        void Emit(float angle)
        {
            var nozzle = 喷口 ? 喷口 : transform;
            var direction = Quaternion.AngleAxis(angle, nozzle.up) * nozzle.forward;
            var origin = nozzle.position;
            Shot shot = 子弹种类 == ProjectileKind.地面机械鼠 ? Shot.机械鼠 :
                子弹种类 == ProjectileKind.空中追踪弹 ? Shot.空中追踪 : Shot.直线;
            if (shot == Shot.机械鼠)
            {
                direction = Vector3.ProjectOnPlane(direction, Vector3.up);
                if (direction.sqrMagnitude < .0001f) direction = Vector3.ProjectOnPlane(nozzle.up, Vector3.up);
                direction.Normalize();
                if (Physics.Raycast(origin, Vector3.down, out var floor, Mathf.Infinity, -1, QueryTriggerInteraction.Ignore))
                    origin = floor.point + Vector3.up * .13f;
            }
            EnemyBolt.FireFrom(transform, shot, (int)颜色, origin, origin + direction, Mathf.Max(.1f,弹速),
                Mathf.Max(0,单发伤害), Mathf.Max(0,追踪转速));
        }
        void OnDrawGizmosSelected()
        {
            var t = 喷口 ? 喷口 : transform;
            Gizmos.color = Effects.Polar((int)颜色);
            Gizmos.DrawRay(t.position,t.forward * 2);
            foreach (int side in new[] {-1,1})
                Gizmos.DrawRay(t.position, Quaternion.AngleAxis(side * 扇形总角度 * .5f,t.up) * t.forward * 2);
        }
    }
}
