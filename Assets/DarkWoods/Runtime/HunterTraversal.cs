using UnityEngine;

namespace DarkWoods
{
    public partial class Hunter
    {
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
