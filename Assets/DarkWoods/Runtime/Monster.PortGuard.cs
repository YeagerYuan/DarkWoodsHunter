using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    public partial class Monster
    {
        HypnosPort.Room portRoom;
        Vector3 guardPost;
        Quaternion postRotation;
        List<Vector3> trail;
        float sleepSince, slept;
        internal bool StandingDown { get; private set; }
        // 固定动力机的弹幕使用绝对时间。冻结时间和发射协程，避免返回时一次发出积压的弹丸。
        bool PauseGuardClock => StandingDown && Major;

        internal void BindPortRoom(HypnosPort.Room room)
        {
            if (room == null || !room.Port || !Ordinary) return;
            portRoom = room;
            SetGuardPost();
        }

        void SetGuardPost()
        {
            guardPost = transform.position;
            postRotation = transform.rotation;
            trail?.Clear();
        }

        void UpdatePortGuard()
        {
            var port = portRoom.Port;
            if (!port || !player || player.health <= 0) return;
            var pos = transform.position;
            float far = Mathf.Max(2, port.小兵回位距离);
            float near = Mathf.Clamp(port.小兵重新警戒距离, 1, far - .5f);
            float limit = StandingDown ? near : far;
            bool recall = portRoom.Away || (pos - player.transform.position).sqrMagnitude > limit * limit;
            if (recall != StandingDown)
            {
                if (recall) sleepSince = DevDebugController.AITime;
                else if (PauseGuardClock) slept += DevDebugController.AITime - sleepSince;
                StandingDown = recall;
                engaged = false;
                nextEngageCheck = 0;
                ResetPatrolMove();
            }
            if (!Major && !steppingAside && !StandingDown) RememberRoute(pos);
        }

        // 港区没有整场可用的导航网格。记录实际通过的位置，绕过掩体、上下坡后仍沿原路返回。
        // 直线只保留端点，折返到旧位置时丢掉中间的环路。
        void RememberRoute(Vector3 pos)
        {
            var last = trail is { Count: > 0 } ? trail[^1] : guardPost;
            if ((pos - last).sqrMagnitude < .36f * .36f) return;
            trail ??= new List<Vector3>(16);
            if ((pos - guardPost).sqrMagnitude < .36f * .36f) { trail.Clear(); return; }
            for (int i = trail.Count - 2; i >= 0; i--)
            {
                if ((pos - trail[i]).sqrMagnitude > .42f * .42f) continue;
                trail.RemoveRange(i + 1, trail.Count - i - 1);
                return;
            }
            if (trail.Count > 0)
            {
                var prev = trail.Count == 1 ? guardPost : trail[^2];
                if (Vector3.Dot((last - prev).normalized, (pos - last).normalized) > .999f)
                {
                    trail[^1] = pos;
                    return;
                }
            }
            trail.Add(pos);
        }

        void ReturnToPost(MassOrb field)
        {
            var pos = transform.position;
            float dt = Mathf.Min(Time.deltaTime, .06f);
            bool manta = IsManta, bike = data.种类 == Family.共享单车;
            Vector3 offset;
            while (true)
            {
                bool via = trail is { Count: > 0 };
                offset = (via ? trail[^1] : guardPost) - pos;
                if (!manta) offset.y = 0;
                if (!via || offset.sqrMagnitude > .15f * .15f) break;
                trail.RemoveAt(trail.Count - 1);
            }
            if (offset.sqrMagnitude < .05f * .05f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, postRotation, 220 * dt);
                return;
            }
            float stride = Mathf.Min(.3f, Mathf.Max(0, data.移速) * dt);
            if (stride <= 0) return;
            var step = Vector3.ClampMagnitude(offset, stride);
            if (manta) step.y = Mathf.Clamp(offset.y, -data.升降速度 * dt, data.升降速度 * dt);
            if (!CanReturn(step, out var allowed))
            {
                // 来路临时被挡时小步绕行，不能强制挪到路点或穿过空气墙。
                float side = (GetInstanceID() & 2) == 0 ? 1 : -1;
                if (!CanReturn(Quaternion.Euler(0, 65 * side, 0) * step, out allowed) &&
                    !CanReturn(Quaternion.Euler(0, -65 * side, 0) * step, out allowed)) return;
            }
            transform.position = pos + allowed;
            var heading = Vector3.ProjectOnPlane(allowed, Vector3.up);
            if (heading.sqrMagnitude > .000001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(heading), 240 * dt);
            if (bike)
            {
                float spin = allowed.magnitude * 210f;
                if (wheelFront) wheelFront.Rotate(spin, 0, 0, Space.Self);
                if (wheelRear) wheelRear.Rotate(spin, 0, 0, Space.Self);
            }

            bool CanReturn(Vector3 delta, out Vector3 accepted)
            {
                accepted = LimitEncounterStep(delta);
                if (accepted.sqrMagnitude < 1e-9f || (field && field.BlocksStep(pos, pos + accepted))) return false;
                if (!flyingWorker && !TryRaycastGround(pos + accepted + Vector3.up * .9f,
                        bike ? 2.15f : 2.75f, out _, true, true)) return false;
                return !HasMoveObstacle(pos + Vector3.up * (bike ? .68f : manta ? 0 : .25f),
                    bike ? .34f : .32f, accepted, accepted.magnitude + .02f, bike);
            }
        }
    }
}
