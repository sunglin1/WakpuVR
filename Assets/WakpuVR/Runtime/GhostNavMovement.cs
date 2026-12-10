using UnityEngine;
using UnityEngine.AI;

namespace WakpuVR
{
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class GhostNavMovement : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float destinationSampleRadius = 2.2f;
        [SerializeField, Min(0.1f)] private float maxHorizontalCorrection = 0.75f;
        [SerializeField, Min(0.1f)] private float maxVerticalCorrection = 2.1f;
        [SerializeField, Min(0.1f)] private float agentRecoveryRadius = 2f;
        [SerializeField, Min(0.1f)] private float stuckSeconds = 2f;
        [SerializeField] private bool ignorePhysicalCollisions;
        private NavMeshAgent agent;
        private NavMeshPath path;
        private Vector3 lastPosition;
        private float lastProgressTime;
        private bool hasIssuedDestination;
        private Vector3 issuedDestination;
        private float rotationOnlySince = -1f;
        private float nextRecoveryTime;
        private Collider[] actorColliders;
        private Rigidbody[] actorBodies;
        private NavMeshObstacle[] actorObstacles;
        public bool IsRootMotionDriven { get; private set; }

        public bool HasArrived => hasIssuedDestination && agent != null && agent.isOnNavMesh && !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.1f;
        public bool IsMoving => agent != null && agent.isOnNavMesh && agent.hasPath && !agent.isStopped;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            path = new NavMeshPath();
            lastPosition = transform.position;
            lastProgressTime = Time.time;
            if (ignorePhysicalCollisions) DisablePhysicalCollisions();
        }

        private void OnEnable()
        {
            if (agent == null) agent = GetComponent<NavMeshAgent>();
            if (path == null) path = new NavMeshPath();
            if (IsRootMotionDriven && agent.isOnNavMesh)
            {
                agent.updatePosition = false;
                agent.updateRotation = false;
                agent.velocity = Vector3.zero;
            }
            if (ignorePhysicalCollisions) DisablePhysicalCollisions();
        }

        private void FixedUpdate()
        {
            // Keep the actor-local collision policy effective when a body is re-enabled.
            if (!ignorePhysicalCollisions) return;
            EnforceCollisionPolicy();
        }

        private void Update()
        {
            if (IsRootMotionDriven && agent != null && agent.isOnNavMesh) agent.velocity = Vector3.zero;
            if (!IsMoving || HasArrived || Time.timeScale <= 0f) return;
            if ((transform.position - lastPosition).sqrMagnitude > 0.0025f)
            {
                lastPosition = transform.position;
                lastProgressTime = Time.time;
            }
            else if (Time.time - lastProgressTime > stuckSeconds && Time.time >= nextRecoveryTime)
            {
                // Authored turns may take two clips, but rotation must not hide a blocked route forever.
                if (rotationOnlySince >= 0f && Time.time - rotationOnlySince < 3f) return;

                nextRecoveryTime = Time.time + stuckSeconds;
                if (!agent.CalculatePath(issuedDestination, path) || path.status != NavMeshPathStatus.PathComplete || !agent.SetPath(path))
                {
                    Stop();
                    return;
                }
                agent.isStopped = false;
                lastProgressTime = Time.time;
            }
        }

        public bool TryMoveTo(Vector3 worldDestination)
        {
            issuedDestination = worldDestination;
            if (agent == null || !EnsureOnNavMesh())
            {

                return false;
            }
            bool found = NavMesh.SamplePosition(worldDestination, out NavMeshHit hit, destinationSampleRadius, QueryFilter);
            Vector3 correction = found ? hit.position - worldDestination : Vector3.zero;
            if (!found || new Vector2(correction.x, correction.z).magnitude > maxHorizontalCorrection ||
                Mathf.Abs(correction.y) > maxVerticalCorrection)
            {
                Stop();

                return false;
            }
            if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete)
            {
                Stop();

                return false;
            }
            bool starting = !hasIssuedDestination || agent.isStopped;
            agent.isStopped = false;
            bool accepted = agent.SetDestination(hit.position);
            if (!accepted) Stop();
            else
            {
                hasIssuedDestination = true;
                issuedDestination = hit.position;
                // Frequent Chase destination refreshes must not reset the obstruction timer.
                if (starting) { lastPosition = transform.position; lastProgressTime = Time.time; rotationOnlySince = -1f; }
            }
            return accepted;
        }

        public void Stop()
        {
            hasIssuedDestination = false;
            rotationOnlySince = -1f;
            if (agent == null) return;
            if (!agent.isOnNavMesh) return;
            agent.isStopped = true;
            agent.ResetPath();
            if (IsRootMotionDriven) agent.nextPosition = transform.position;

        }

        public void EnableRootMotion()
        {
            if (agent == null) agent = GetComponent<NavMeshAgent>();
            IsRootMotionDriven = true;
            agent.updatePosition = false;
            agent.updateRotation = false;
            if (agent.isOnNavMesh)
            {
                agent.nextPosition = transform.position;
                agent.velocity = Vector3.zero;
            }
            if (ignorePhysicalCollisions) DisablePhysicalCollisions();
        }

        public void EnableCollisionPassThrough()
        {
            ignorePhysicalCollisions = true;
            DisablePhysicalCollisions();
        }

        private void DisablePhysicalCollisions()
        {
            // Actor-local policy: never change the player's colliders or the world's layer collision matrix.
            actorColliders = GetComponentsInChildren<Collider>(true);
            actorBodies = GetComponentsInChildren<Rigidbody>(true);
            actorObstacles = GetComponentsInChildren<NavMeshObstacle>(true);
            EnforceCollisionPolicy();
        }

        private void EnforceCollisionPolicy()
        {
            if (actorColliders == null || actorBodies == null || actorObstacles == null) { DisablePhysicalCollisions(); return; }
            foreach (var collider in actorColliders) if (collider != null) collider.enabled = false;
            foreach (var body in actorBodies)
            {
                if (body == null) continue;
                body.isKinematic = true;
                body.useGravity = false;
                body.detectCollisions = false;
            }
            foreach (var obstacle in actorObstacles) if (obstacle != null) obstacle.enabled = false;
        }

        private NavMeshQueryFilter QueryFilter => new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };

        /// <summary>The Animator owns displacement; navigation only constrains it to the walkable surface.</summary>
        public void ApplyRootMotion(Vector3 displacement, Quaternion rotation)
        {
            if (!IsRootMotionDriven || !IsMoving || Time.deltaTime <= 0f) return;
            bool rotatingInPlace = Vector3.ProjectOnPlane(displacement, Vector3.up).sqrMagnitude < 0.000001f &&
                Quaternion.Angle(transform.rotation, rotation) > 0.05f;
            if (rotatingInPlace) { if (rotationOnlySince < 0f) rotationOnlySince = Time.time; }
            else rotationOnlySince = -1f;
            transform.rotation = rotation;
            displacement.y = 0f; // Height comes from the baked ramp/stair surface, not cumulative clip Y.
            // Let Unity traverse the current connected polygon corridor and resolve its surface height.
            // Repeated nearest-surface queries can choose a different tread/floor and reject a valid stride.
            // Suppress simulated forward velocity; only the authored root offset advances this agent.
            // Do not reset nextPosition here: that can discard a native move consumed on the next tick.
            agent.velocity = Vector3.zero;
            agent.Move(displacement);
            transform.position = agent.nextPosition;
        }


        private bool EnsureOnNavMesh()
        {
            if (agent.isOnNavMesh) return true;
            if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, agentRecoveryRadius, QueryFilter)) return false;
            return agent.Warp(hit.position);
        }
    }
}
