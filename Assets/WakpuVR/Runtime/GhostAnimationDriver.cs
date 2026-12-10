using UnityEngine;
using UnityEngine.AI;

namespace WakpuVR
{
    /// <summary>Animation-driven movement; GhostNavMovement retains navigation/path ownership.</summary>
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(Animator))]
    public sealed class GhostAnimationDriver : MonoBehaviour
    {
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private GhostStairZone[] stairs;
        [SerializeField, Range(40f, 120f)] private float turnInPlaceAngle = 70f;
        [SerializeField, Range(5f, 35f)] private float turnCompleteAngle = 12f;
        [SerializeField, Min(90f)] private float chaseFacingSpeed = 540f;
        private Animator animator;
        private GhostNavMovement movement;
        private GhostAI ghost;
        private float walkSpeed = 1.19f;
        private float chaseSpeed = 1.59f;
        private float ascendSpeed = 0.36f;
        private float descendSpeed = 0.47f;
        private int turn;
        private int stairMode;
        private bool shouldMove;

        public int StairMode => stairMode;
        public void Configure(NavMeshAgent navigation, GhostStairZone[] zones)
        { agent = navigation; stairs = zones; }

        private void Awake()
        {
            animator = GetComponent<Animator>();
            if (agent == null) agent = GetComponentInParent<NavMeshAgent>();
            movement = agent != null ? agent.GetComponent<GhostNavMovement>() : null;
            ghost = agent != null ? agent.GetComponent<GhostAI>() : null;
            if (movement == null || ghost == null || animator.runtimeAnimatorController == null)
            {
                Debug.LogError("The Boss Animator requires GhostAI, GhostNavMovement and Boss_Animator.", this);
                enabled = false;
                return;
            }
            animator.applyRootMotion = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            movement.EnableRootMotion();
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            {
                float speed = Vector3.ProjectOnPlane(clip.averageSpeed, Vector3.up).magnitude;
                if (speed < 0.05f) continue;
                if (clip.name == "Walking") walkSpeed = speed;
                else if (clip.name == "Chasing") chaseSpeed = speed;
                else if (clip.name == "Ascending Stairs") ascendSpeed = speed;
                else if (clip.name == "Descending Stairs") descendSpeed = speed;
            }
        }

        private void Update()
        {
            shouldMove = movement != null && movement.IsMoving && !movement.HasArrived &&
                ghost.State != GhostAI.GhostState.Attack && ghost.State != GhostAI.GhostState.LookingAround &&
                ghost.State != GhostAI.GhostState.AwaitingPatrol && Time.timeScale > 0f;
            Vector3 heading = DesiredHeading();
            float angle = heading.sqrMagnitude > 0.001f ? Vector3.SignedAngle(agent.transform.forward, heading, Vector3.up) : 0f;
            stairMode = 0;
            if (shouldMove && stairs != null)
                foreach (GhostStairZone zone in stairs)
                {
                    if (zone == null || !zone.Contains(agent.transform.position)) continue;
                    float alongFlight = Vector3.Dot(heading.normalized, zone.AscentDirection);
                    if (Mathf.Abs(alongFlight) > 0.25f) stairMode = alongFlight > 0f ? 1 : -1;
                    break;
                }
            if (!shouldMove || stairMode != 0 || ghost.IsChasing) turn = 0;
            else if (turn != 0 && Mathf.Abs(angle) <= turnCompleteAngle) turn = 0;
            else if (Mathf.Abs(angle) >= turnInPlaceAngle) turn = angle < 0f ? -1 : 1;

            animator.SetBool("Moving", shouldMove);
            animator.SetInteger("StairMode", stairMode);
            animator.SetInteger("Turn", turn);
            float reference = stairMode > 0 ? ascendSpeed : stairMode < 0 ? descendSpeed : ghost.IsChasing ? chaseSpeed : walkSpeed;
            // Requested speed avoids a feedback loop: animation, not agent.velocity, produces displacement.
            animator.SetFloat("MotionSpeed", turn != 0 ? 1f : Mathf.Clamp(agent.speed / reference, 0.65f, 1.5f), 0.1f, Time.deltaTime);
        }

        private void OnEnable()
        {
            // Restore the native movement owner when the Animator is enabled.
            if (animator == null) animator = GetComponent<Animator>();
            if (agent == null) agent = GetComponentInParent<NavMeshAgent>();
            if (agent == null) return;
            if (movement == null) movement = agent.GetComponent<GhostNavMovement>();
            if (ghost == null) ghost = agent.GetComponent<GhostAI>();
            if (movement == null || animator.runtimeAnimatorController == null) return;
            animator.applyRootMotion = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            movement.EnableRootMotion();
        }

        private Vector3 DesiredHeading()
        {
            if (agent == null || !agent.isOnNavMesh || !agent.hasPath) return Vector3.zero;
            // Use the next path corner: simulated velocity changes while we synchronize nextPosition.
            Vector3 heading = Vector3.ProjectOnPlane(agent.steeringTarget - agent.transform.position, Vector3.up);
            if (heading.sqrMagnitude < 0.001f)
                heading = Vector3.ProjectOnPlane(agent.desiredVelocity, Vector3.up);
            return heading;
        }

        private void OnAnimatorMove()
        {
            if (movement == null || agent == null || !agent.isOnNavMesh) return;
            if (!shouldMove || agent.isStopped || !agent.hasPath || ghost.State == GhostAI.GhostState.Attack)
            {
                agent.nextPosition = agent.transform.position;
                return;
            }
            var state = animator.GetCurrentAnimatorStateInfo(0);
            bool blendingToLocomotion = animator.IsInTransition(0) && IsLocomotion(animator.GetNextAnimatorStateInfo(0));
            if ((state.IsName("looking around") || state.IsName("idle")) && !blendingToLocomotion)
            {
                agent.nextPosition = agent.transform.position;
                return;
            }
            Vector3 heading = DesiredHeading();
            Quaternion rotation = agent.transform.rotation;
            Vector3 displacement = animator.deltaPosition;
            bool turning = !ghost.IsChasing && (state.IsName("left turn") || state.IsName("right turn")) && !blendingToLocomotion;
            if (turning)
            {
                float remaining = heading.sqrMagnitude > 0.001f ? Vector3.SignedAngle(agent.transform.forward, heading, Vector3.up) : 0f;
                float step = Mathf.Abs(Mathf.DeltaAngle(0f, animator.deltaRotation.eulerAngles.y));
                rotation *= Quaternion.Euler(0f, Mathf.Sign(remaining) * Mathf.Min(step, Mathf.Abs(remaining)), 0f);
                displacement = Vector3.zero;
            }
            else
            {
                // Animator already blends walking displacement to/from a planted turn.
                // Discarding it here adds a visible pause at every transition.
                Vector3 facing = FacingHeading(heading);
                if (turn == 0 && facing.sqrMagnitude > 0.001f)
                    rotation = Quaternion.RotateTowards(rotation, Quaternion.LookRotation(facing),
                        (ghost.IsChasing ? chaseFacingSpeed : agent.angularSpeed) * Time.deltaTime);
                if (ghost.IsChasing && heading.sqrMagnitude > 0.001f)
                {
                    // Root Motion owns stride length; the path owns travel direction.
                    // Facing the player must not steer the movement into an orbit around them.
                    float stride = Vector3.ProjectOnPlane(displacement, Vector3.up).magnitude;
                    displacement = heading.normalized * stride;
                }
                if (Vector3.ProjectOnPlane(displacement, Vector3.up).magnitude > agent.remainingDistance)
                    displacement = displacement.normalized * agent.remainingDistance;
            }
            movement.ApplyRootMotion(displacement, rotation);
        }

        private Vector3 FacingHeading(Vector3 pathHeading)
        {
            if (!ghost.IsChasing) return pathHeading;
            Vector3 focus = Vector3.ProjectOnPlane(ghost.ChaseFocusPosition - agent.transform.position, Vector3.up);
            if (focus.sqrMagnitude < 0.001f) return pathHeading;
            // On a substantial detour, keep facing the route rather than walking sideways into a wall.
            if (pathHeading.sqrMagnitude > 0.001f && Vector3.Dot(pathHeading.normalized, focus.normalized) < 0.5f)
                return pathHeading;
            return focus;
        }

        private static bool IsLocomotion(AnimatorStateInfo state) => state.IsName("walking") || state.IsName("chasing") ||
            state.IsName("ascending stairs") || state.IsName("descending stairs");
    }
}
