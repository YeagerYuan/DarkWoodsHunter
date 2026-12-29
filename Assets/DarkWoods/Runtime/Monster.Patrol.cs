using UnityEngine;

namespace DarkWoods
{
    public partial class Monster
    {
        bool IsPatrolBot => data.种类 == Family.工蜂 && !IsManta;

        enum PatrolMove { Aim, CloseIn, BackOff, Reposition }
        PatrolMove patrolMove;
        Vector3 patrolGoal, patrolVelocity, detour;
        float planUntil, detourUntil, checkSightAt;
        bool hasSight;
        int shiftNumber;

        void ResetPatrolMove()
        {
            route = null;
            replan = checkSightAt = planUntil = detourUntil = 0;
            patrolVelocity = Vector3.zero;
            patrolMove = PatrolMove.Aim;
        }

        // 悬浮、出生让位和力场推动共用一次高度更新。只认地面，不会踩着另一台机器人升高。
        void FollowPatrolGround()
        {
            var pos = transform.position;
            float dt = Mathf.Min(Time.deltaTime, .06f);
            bool supported = TryRaycastGround(pos + Vector3.up * .5f, 4f, out var ground, true, true);
            if (supported)
            {
                float target = ground.point.y + (flyingWorker ? 1.4f : .66f);
                if (flyingWorker || pos.y <= target + .25f)
                {
                    fallSpeed = 0;
                    pos.y = Mathf.MoveTowards(pos.y, target, 3f * dt);
                    transform.position = pos;
                    return;
                }
            }
            else if (flyingWorker) return;

            fallSpeed = Mathf.Min(12f, fallSpeed + 18f * dt);
            float drop = Mathf.Min(.32f, fallSpeed * dt);
            if (supported) drop = Mathf.Min(drop, pos.y - ground.point.y - .66f);
            transform.position = pos - Vector3.up * drop;
        }

        // 从不同机位交错换位，不消耗武器、换色和关卡共用的随机序列。
        float Variation => Mathf.Repeat((GetInstanceID() & 1023) * .618034f + shiftNumber * .381966f, 1f);

        void HoldPosition(float now)
        {
            patrolMove = PatrolMove.Aim;
            planUntil = now + .65f + .85f * Variation;
        }

        Vector3 PatrolIntent(Vector3 toPlayer, float now)
        {
            float distance = toPlayer.magnitude;
            var forward = distance > .01f ? toPlayer / distance : transform.forward;
            if (data.近战追踪)
            {
                // 给机身、前方镜头和玩家胶囊留出间隙，击退只由近战命中发起。
                float stop = Mathf.Clamp(data.近战攻击距离 - .08f, .75f, 1.05f);
                return forward * Mathf.Clamp01((distance - stop) * 2);
            }

            if (now >= checkSightAt)
            {
                checkSightAt = now + .18f;
                hasSight = CanSeePlayer(46f);
            }

            // 拉开和逼近各有单独的停止距离，避免在临界距离反复变向。
            if (distance < 4.2f || patrolMove == PatrolMove.BackOff && distance < 5.8f)
            {
                patrolMove = PatrolMove.BackOff;
                return -forward * .78f;
            }
            if (distance > 9f || !hasSight || patrolMove == PatrolMove.CloseIn && distance > 7.4f)
            {
                patrolMove = PatrolMove.CloseIn;
                return FollowRoute(forward);
            }

            // 预警时刹停瞄准；两次开火之间飞向固定的世界坐标，不再逐帧围绕玩家转动。
            if (Signal.EndsWith("预警", System.StringComparison.Ordinal))
            {
                if (patrolMove != PatrolMove.Aim) HoldPosition(now);
                return Vector3.zero;
            }
            if (patrolMove == PatrolMove.CloseIn || patrolMove == PatrolMove.BackOff)
                HoldPosition(now);
            if (patrolMove == PatrolMove.Aim)
            {
                if (now < planUntil) return Vector3.zero;
                float side = ((GetInstanceID() / 2 + shiftNumber++) & 1) == 0 ? 1f : -1f;
                float variation = Variation;
                float depth = Mathf.Clamp(distance - (5.7f + variation * 1.8f), -1.1f, 1.1f);
                patrolGoal = transform.position + forward * depth
                    + Vector3.Cross(Vector3.up, forward) * (side * (1.25f + variation * 1.5f));
                patrolMove = PatrolMove.Reposition;
                planUntil = now + 1.55f;
            }
            var offset = patrolGoal - transform.position;
            offset.y = 0;
            if (offset.sqrMagnitude < .22f * .22f || now >= planUntil)
            {
                HoldPosition(now);
                return Vector3.zero;
            }
            return Vector3.ClampMagnitude(offset, .72f);
        }

        bool PatrolStep(Vector3 step, MassOrb field, out Vector3 allowed)
        {
            allowed = LimitEncounterStep(step);
            if (allowed.sqrMagnitude < 1e-9f) return false;
            var pos = transform.position;
            if (field && field.BlocksStep(pos, pos + allowed)) return false;
            if (!flyingWorker && !TryRaycastGround(pos + allowed.normalized * .46f + Vector3.up * .9f,
                    2.75f, out _, true, true)) return false;
            return !HasMoveObstacle(pos + Vector3.up * .25f, .38f, allowed, .46f, false);
        }

        void MovePatrol(Vector3 toPlayer, MassOrb field)
        {
            float now = AIClock;
            float dt = Mathf.Min(Time.deltaTime, .06f);
            if (toPlayer.sqrMagnitude > .01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toPlayer),
                    dt * (data.近战追踪 ? 260 : 155));

            float speed = Mathf.Max(0, data.移速);
            var intent = PatrolIntent(toPlayer, now);
            if (intent.sqrMagnitude < .001f) detourUntil = 0;
            else if (now < detourUntil) intent = detour;
            float acceleration = speed * (data.近战追踪 ? 7f : 4.5f);
            patrolVelocity = Vector3.MoveTowards(patrolVelocity, intent * speed, acceleration * dt);
            patrolVelocity = Vector3.ClampMagnitude(patrolVelocity, speed);
            var step = Vector3.ClampMagnitude(patrolVelocity * dt, .3f);
            if (step.sqrMagnitude < 1e-9f) return;
            if (PatrolStep(step, field, out var allowed))
            {
                if (allowed != step) patrolVelocity = allowed / dt;
                transform.position += allowed;
                return;
            }

            // 空气墙外的目标不能靠绕行追上。实体障碍才尝试绕行，避免沿战区边缘来回抖动。
            patrolVelocity = Vector3.zero;
            if (allowed.sqrMagnitude < 1e-9f)
            {
                detourUntil = 0;
                if (patrolMove == PatrolMove.Reposition) HoldPosition(now);
                return;
            }
            if (now < detourUntil || intent.sqrMagnitude < .001f) return;
            float side = (GetInstanceID() & 2) == 0 ? 1 : -1;
            for (int i = 0; i < 4; i++)
            {
                float angle = (i < 2 ? 50f : 90f) * ((i & 1) == 0 ? side : -side);
                var candidate = Quaternion.Euler(0, angle, 0) * intent.normalized;
                if (!PatrolStep(candidate * .3f, field, out var probe) || probe.sqrMagnitude < .04f) continue;
                detour = probe.normalized * .72f;
                detourUntil = now + .42f;
                return;
            }
            if (patrolMove == PatrolMove.Reposition) HoldPosition(now);
        }
    }
}
