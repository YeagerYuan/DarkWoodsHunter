using UnityEngine;

namespace DarkWoods
{
    public partial class Hunter
    {
        // 只平滑脚下台阶带来的竖直位移。蹲起、跳跃和瞄准沿用原本的镜头。
        float stepLag, stepSpeed;
        void FollowStairs(Vector3 delta, bool onFoot)
        {
            if(!onFoot || Mathf.Abs(delta.y)>motor.stepOffset+.05f || vertical>0)
            {
                stepLag=stepSpeed=0;
                return;
            }
            stepLag=Mathf.SmoothDamp(Mathf.Clamp(stepLag-delta.y,-.36f,.36f),0,ref stepSpeed,.105f);
        }
        float dashRemaining;
        Vector3 dashDirection, surfaceVelocity;
        SlideSurface currentSurface;
        public bool Dashing => dashRemaining > 0;

        bool StartDash()
        {
            float cost = balance.体力上限 * .3f;
            if (Dashing || stamina < cost || landing || Time.time < stagger || Time.time < flightEnd) return false;
            stamina -= cost;
            dashDirection = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            dashRemaining = Mathf.Max(.02f, balance.冲刺时长);
            ResetSlide(); sprintToggled = false;
            return true;
        }

        bool DetectSlideSurface(float lateral)
        {
            currentSurface = null;
            if (!Grounded || vertical > 0 || landing || Time.time < flightEnd || Dashing) return false;
            Vector3 origin = transform.position + Vector3.up * .5f;
            if (!Physics.Raycast(origin, Vector3.down, out var hit, .82f, -1, QueryTriggerInteraction.Ignore)) return false;
            currentSurface = hit.collider.GetComponentInParent<SlideSurface>();
            if (!currentSurface || !currentSurface.isActiveAndEnabled) { currentSurface = null; return false; }
            surfaceVelocity = currentSurface.Velocity(hit.normal, lateral, transform.right);
            return true;
        }

        // Follow a descending tread while walking. The upward step is handled by CharacterController.stepOffset.
        void FollowStepDown(bool groundedBefore, Vector3 velocity)
        {
            if (!groundedBefore || motor.isGrounded || vertical > 0 || velocity.sqrMagnitude < .001f || landing) return;
            float reach = Mathf.Max(.05f, motor.stepOffset);
            if (Physics.Raycast(transform.position + Vector3.up * .08f, Vector3.down, out var ground, reach + .08f, -1, QueryTriggerInteraction.Ignore)
                && Vector3.Angle(ground.normal, Vector3.up) <= motor.slopeLimit)
                motor.Move(Vector3.down * (ground.distance + .01f));
        }
    }
}
