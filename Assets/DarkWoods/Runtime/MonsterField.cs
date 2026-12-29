using UnityEngine;

namespace DarkWoods
{
    public partial class Monster
    {
        bool FieldAffectsMovement => data.力场位移 == FieldResponse.可以位移 ||
            (data.力场位移 == FieldResponse.依怪物类型 && !Major && !dummy && (spawnSettings == null || spawnSettings.允许移动));

        internal void MoveByField(Vector3 move)
        {
            // 红球给的是到场边的全部距离，巡逻机分帧退到边缘，避免一帧横穿整个力场。
            if (IsPatrolBot) move = Vector3.ClampMagnitude(move, Mathf.Min(.35f, 12f * Time.deltaTime));
            move = LimitEncounterStep(move);
            float distance = move.magnitude;
            if (distance < .0001f) return;
            var dir = move / distance;
            var center = transform.position + Vector3.up * .25f;
            foreach (var hit in Physics.SphereCastAll(center, .23f, dir, distance, -1, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform)) distance = Mathf.Min(distance, Mathf.Max(0,hit.distance - .015f));
            var next = transform.position + dir * distance;
            if (!IsPatrolBot && !flyingWorker && fallSpeed <= 0f && Physics.Raycast(next + Vector3.up * .3f, Vector3.down, out var ground, 1.8f, -1, QueryTriggerInteraction.Ignore)
                && !ground.transform.IsChildOf(transform) && ground.normal.y > .5f)
                next.y = ground.point.y + (Major || data.种类 == Family.共享单车 ? 0 : .66f);
            transform.position = next;
        }
        internal void FusionDamage(float damage)
        {
            if (!data || health <= 0 || damage <= 0) return;
            if (Major && (threshold || Pulsing || ((data.种类 == Family.蜂王 || data.种类 == Family.叹息之塔) && !Vulnerable))) return;
            ApplyHealthDamage(damage);
        }
    }
}
