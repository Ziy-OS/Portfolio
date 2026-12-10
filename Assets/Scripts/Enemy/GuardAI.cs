using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class GuardAI : MonoBehaviour
{
    public enum AIState { Patrol, Chase, Investigate }

    [Header("References")]
    [Tooltip("Drag the player character's Transform here.")]
    public Transform player;
    public Transform playerDetectionPoint;
    public Animator guardAnimator;


    [Tooltip("Drag a few empty GameObjects here, placed around the scene as patrol points.")]
    public Transform[] waypoints;

    [Header("Vision Cone")]
    [Tooltip("How far this AI can see.")]
    public float visionRange = 10f;

    [Tooltip("The full width of the vision cone, in degrees.")]
    public float fieldOfView = 60f;

    private AIState state = AIState.Patrol;
    private NavMeshAgent agent;
    private int waypointIndex;

    public float losePlayerDelay = 2f;
    private float lastSeenTime;

    [Header("Detection Visual")]
    public Renderer guardRenderer;
    private MaterialPropertyBlock propertyBlock;

    [Header("Investigation")]
    public float investigateDuration = 5f;
    private Vector3 investigatePosition;
    private float investigateEndTime;


    // color
    private void SetDetectionTint(bool detected)
    {
        if (guardRenderer == null) return;

        guardRenderer.GetPropertyBlock(propertyBlock);

        Color tint = detected
            ? new Color(1f, 0.3f, 0.3f, 1f)
            : Color.white;

        propertyBlock.SetColor("_Color", tint);
        propertyBlock.SetColor("_BaseColor", tint);

        guardRenderer.SetPropertyBlock(propertyBlock);
    }

    private void OnEnable()
    {
        GrabbableObject.OnNoiseMade += InvestigateNoise;
    }

    private void OnDisable()
    {
        GrabbableObject.OnNoiseMade -= InvestigateNoise;
    }

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        propertyBlock = new MaterialPropertyBlock();

    } 

    private void Update()
    {
        Debug.Log("Current AI State: " + state);
        // ------------------------------------------------------------
        // TODO (one line):
        // Set state to AIState.Chase if CanSeePlayer() returns true,
        // otherwise AIState.Patrol. A ternary (the ?: pattern) does
        // exactly this in one line:
        //     state = condition ? valueIfTrue : valueIfFalse;
        //
        // Write your one line below this comment:

        //state = CanSeePlayer() ? AIState.Chase : AIState.Patrol;
        if (CanSeePlayer())
        {
            lastSeenTime = Time.time;

            state = AIState.Chase;

            SetDetectionTint(true);
        }
        else
        {
            if (state == AIState.Chase &&
                Time.time - lastSeenTime > losePlayerDelay)
            {
                state = AIState.Patrol;
                SetDetectionTint(false);
            }

            if (state == AIState.Investigate &&
                Time.time >= investigateEndTime)
            {
                state = AIState.Patrol;
                agent.isStopped = false;
                agent.ResetPath();

                //if (guardAnimator != null)
                    //guardAnimator.SetBool("IsWalking", true);
            }
        }

        if (state == AIState.Chase)
        {
            Chase();
        }
        else if (state == AIState.Investigate)
        {
            Investigate();
        }
        else
        {
            Patrol();
        }

        UpdateWalkingAnimation();
    }

    // This is the same as Lab 9 and doesn't need to change
    private void Chase()
    {
        agent.SetDestination(player.position);
        //guardAnimator.SetBool("IsWalking", true);
    }

    // Cycles through waypoints, advancing once close enough to the
    // current one. You don't need to write anything in this method.
    private void Patrol()
    {

        if (waypoints == null || waypoints.Length == 0) return;

        Transform target = waypoints[waypointIndex];

        if (target == null)
            return;

        //guardAnimator.SetBool("IsWalking", true);
        agent.SetDestination(target.position);

        if (!agent.pathPending && agent.remainingDistance < 0.5f)
        {
            waypointIndex = (waypointIndex + 1) % waypoints.Length;
        }
    }

    // setting up investigation
    private void InvestigateNoise(Vector3 noisePosition, float noiseRadius)
    {
        if (player == null)
            return;

        // Seeing the player takes priority over investigating noise.
        if (CanSeePlayer())
            return;

        float distance = Vector3.Distance(transform.position, noisePosition);

        if (distance > noiseRadius)
            return;

        investigatePosition = noisePosition;
        investigateEndTime = Time.time + investigateDuration;
        state = AIState.Investigate;
        agent.isStopped = false;
        agent.ResetPath();

        state = AIState.Investigate;

        SetDetectionTint(false);
    }

    private void Investigate()
    {
        agent.SetDestination(investigatePosition);

        // Once the guard reaches the noise location,
        // it waits until the investigation timer expires.
        if (!agent.pathPending &&
            agent.remainingDistance < 0.5f)
        {
            // if (!agent.isStopped)
            // {
                agent.isStopped = true;
            //     investigateEndTime = Time.time + investigateDuration;
            // }
        


            // stop walking
            //if (guardAnimator != null)
                //guardAnimator.SetBool("IsWalking", false);
        }
        else
        {
            agent.isStopped = false;

            //if (guardAnimator != null) 
                //guardAnimator.SetBool("IsWalking", true);
        }
    }

    private void UpdateWalkingAnimation()
    {
        if (guardAnimator == null) return;

        bool isWalking = agent.velocity.magnitude > 0.1f;

        guardAnimator.SetBool("IsWalking", isWalking);
    }

    // The vision cone: three checks, all of which must be true. The
    // distance check is done for you - the other two are below.
    private bool CanSeePlayer()
    {
        if (player == null) return false;

        //float distance = Vector3.Distance(transform.position, player.position);
        Vector3 targetPosition = playerDetectionPoint != null
        ? playerDetectionPoint.position
        : player.position;

        float distance = Vector3.Distance(transform.position, targetPosition);
        if (distance > visionRange) return false;

        Vector3 directionToPlayer =
        (targetPosition - transform.position).normalized;

        //Vector3 directionToPlayer = (player.position - transform.position).normalized;

        // ------------------------------------------------------------
        // TODO (two lines):
        // Calculate the angle between where this object is facing and
        // the direction to the player, then check whether that angle is
        // small enough to be inside the field of view.
        //
        // The method you want is:
        //     float angle = Vector3.Angle(a, b);
        //
        // The two vectors to compare are transform.forward and
        // directionToPlayer (declared just above).
        //
        // Then check: if that angle is greater than fieldOfView / 2f,
        // return false - the player is outside the cone.
        //
        // Write your two lines below this comment:

        float angle = Vector3.Angle(transform.forward, directionToPlayer);

        if (angle > fieldOfView / 2f) return false;


        // ------------------------------------------------------------

        // ------------------------------------------------------------
        // TODO (one if-statement):
        // Cast a ray from this object's position toward the player, out
        // to visionRange. If it hits something, and that something is
        // NOT the player, the view is blocked - return false.
        //
        // The method you want is:
        //     Physics.Raycast(origin, direction, out RaycastHit hit, maxDistance)
        //
        // After a successful raycast, hit.transform tells you what was
        // actually hit first - compare it to player.
        //
        // Write your check below this comment:

        if (Physics.Raycast(transform.position, directionToPlayer, out RaycastHit hit, visionRange)) //&& hit.transform != player)

        {
            if(hit.transform != player && !hit.transform.IsChildOf(player))
                return false;
        }





        // ------------------------------------------------------------

        return true;
    }

    // temp for debugging
    private void OnDrawGizmos()
    {
    // Draw the vision range
    Gizmos.color = Color.yellow;

    Gizmos.DrawWireSphere(transform.position, visionRange);

    // Calculate the left and right edges of the vision cone
    Vector3 leftBoundary = Quaternion.Euler(
        0, -fieldOfView / 2f, 0
    ) * transform.forward;

    Vector3 rightBoundary = Quaternion.Euler(
        0, fieldOfView / 2f, 0
    ) * transform.forward;

    // Draw the cone boundaries
    Gizmos.color = Color.red;

    Gizmos.DrawRay(
        transform.position,
        leftBoundary * visionRange
    );

    Gizmos.DrawRay(
        transform.position,
        rightBoundary * visionRange
    );

    // Draw the centre direction
    Gizmos.color = Color.green;

    Gizmos.DrawRay(
        transform.position,
        transform.forward * visionRange
    );
    }

}

