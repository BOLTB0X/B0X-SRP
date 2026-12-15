using UnityEngine;

/// <summary>
/// YBot NPC의 CharacterController 이동, 배회, 장애물 회피, 충돌, Ground 이탈 정리를 담당한다.
/// </summary>
[RequireComponent(typeof(YBotNPC))]
public class YBotNPCMovement : MonoBehaviour
{
    [Header("Collision and Ground")]
    [SerializeField] private string groundTag = "Ground";
    [SerializeField, Min(0f)] private float groundLossDestroyDelay = 0.5f;

    [Header("Wander and Avoidance")]
    [SerializeField, Min(0f)] private float walkSpeed = 1f;
    [SerializeField, Min(0f)] private float runSpeed = 1f;
    [SerializeField, Min(1f)] private float turnSpeed = 360f;
    [SerializeField, Min(0.1f)] private float obstacleCheckDistance = 1.5f;
    [SerializeField, Min(0.05f)] private float obstacleProbeRadius = 0.25f;
    [SerializeField, Range(30f, 120f)] private float avoidanceTurnAngle = 75f;
    [SerializeField, Min(0f)] private float avoidanceCooldown = 0.75f;
    [SerializeField, Min(0.1f)] private float wanderIntervalMin = 2f;
    [SerializeField, Min(0.1f)] private float wanderIntervalMax = 5f;
    [SerializeField] private LayerMask obstacleLayers = ~0;

    private YBotNPC npc;
    private YBotCombat combat;
    private CharacterController characterController;
    private float verticalVelocity;
    private float groundLossTimer;
    private bool groundContactThisMove;
    private Vector3 moveDirection;
    private Vector3 desiredDirection;
    private float nextWanderTime;
    private float avoidanceTimer;
    private Transform chaseTarget;
    private float chaseStopDistance;
    private bool movementPaused;
    private readonly RaycastHit[] obstacleHitBuffer = new RaycastHit[8];

    private void Awake()
    {
        npc = GetComponent<YBotNPC>();
        combat = GetComponent<YBotCombat>();
        characterController = GetComponent<CharacterController>();
        if (characterController == null)
        {
            characterController = gameObject.AddComponent<CharacterController>();
            characterController.height = 2f;
            characterController.radius = 0.5f;
            characterController.center = new Vector3(0f, 1f, 0f);
            characterController.stepOffset = 0.3f;
        }

        moveDirection = Flatten(transform.forward).normalized;
        if (moveDirection.sqrMagnitude < 0.001f)
            moveDirection = Vector3.forward;
        desiredDirection = moveDirection;
        ScheduleNextWander();
    }

    public void SetChaseTarget(Transform target, float stopDistance)
    {
        chaseTarget = target;
        chaseStopDistance = Mathf.Max(0f, stopDistance);
    }

    public void ClearChaseTarget()
    {
        chaseTarget = null;
    }

    public void SetMovementPaused(bool paused)
    {
        movementPaused = paused;
        if (paused)
            desiredDirection = moveDirection;
    }

    public bool IsInChaseRange()
    {
        if (chaseTarget == null)
            return false;

        Vector3 flatOffset = chaseTarget.position - transform.position;
        flatOffset.y = 0f;
        return flatOffset.magnitude <= chaseStopDistance;
    }

    private void Update()
    {
        if (npc == null || characterController == null || !characterController.enabled)
            return;

        if (combat == null)
            combat = GetComponent<YBotCombat>();

        if (characterController.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        else
            verticalVelocity += Physics.gravity.y * Time.deltaTime;

        Vector3 horizontalVelocity = combat != null && combat.IsReacting
            ? Vector3.zero
            : UpdateWanderAndAvoidance(Time.deltaTime);
        groundContactThisMove = false;
        characterController.Move((horizontalVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);

        if (groundContactThisMove)
        {
            groundLossTimer = 0f;
            return;
        }

        groundLossTimer += Time.deltaTime;
        if (groundLossTimer >= groundLossDestroyDelay)
            Destroy(gameObject);
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (!hit.collider.CompareTag(groundTag))
            return;

        float minimumGroundNormalY = Mathf.Cos(characterController.slopeLimit * Mathf.Deg2Rad);
        if (hit.normal.y >= minimumGroundNormalY)
            groundContactThisMove = true;
    }

    private Vector3 UpdateWanderAndAvoidance(float deltaTime)
    {
        if (movementPaused)
            return Vector3.zero;

        if (npc.Type == YBotNPCType.Idle)
            return Vector3.zero;

        if (chaseTarget != null)
        {
            Vector3 toTarget = chaseTarget.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            if (distance <= chaseStopDistance)
                return Vector3.zero;

            Vector3 targetDirection = toTarget.normalized;
            if (TryFindObstacle(targetDirection, out RaycastHit nearestHit))
            {
                Vector3 leftDirection = Quaternion.AngleAxis(-avoidanceTurnAngle, Vector3.up) * targetDirection;
                Vector3 rightDirection = Quaternion.AngleAxis(avoidanceTurnAngle, Vector3.up) * targetDirection;
                float leftClearance = GetClearance(leftDirection);
                float rightClearance = GetClearance(rightDirection);
                desiredDirection = leftClearance > rightClearance ? leftDirection : rightDirection;
            }
            else
            {
                desiredDirection = targetDirection;
            }

            moveDirection = Vector3.RotateTowards(
                moveDirection,
                desiredDirection,
                turnSpeed * Mathf.Deg2Rad * deltaTime,
                0f).normalized;

            if (moveDirection.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(moveDirection, Vector3.up);

            float chaseSpeed = npc.Type == YBotNPCType.Run ? runSpeed : walkSpeed;
            return moveDirection * chaseSpeed;
        }

        if (avoidanceTimer > 0f)
        {
            avoidanceTimer -= deltaTime;
        }
        else if (TryFindObstacle(moveDirection, out _))
        {
            Vector3 leftDirection = Quaternion.AngleAxis(-avoidanceTurnAngle, Vector3.up) * moveDirection;
            Vector3 rightDirection = Quaternion.AngleAxis(avoidanceTurnAngle, Vector3.up) * moveDirection;
            float leftClearance = GetClearance(leftDirection);
            float rightClearance = GetClearance(rightDirection);

            if (Mathf.Approximately(leftClearance, rightClearance))
                desiredDirection = Random.value < 0.5f ? leftDirection : rightDirection;
            else
                desiredDirection = leftClearance > rightClearance ? leftDirection : rightDirection;

            avoidanceTimer = avoidanceCooldown;
            ScheduleNextWander();
        }
        else if (Time.time >= nextWanderTime)
        {
            float randomTurn = Random.Range(-120f, 120f);
            desiredDirection = Quaternion.AngleAxis(randomTurn, Vector3.up) * desiredDirection;
            ScheduleNextWander();
        }

        moveDirection = Vector3.RotateTowards(
            moveDirection,
            desiredDirection,
            turnSpeed * Mathf.Deg2Rad * deltaTime,
            0f).normalized;

        if (moveDirection.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(moveDirection, Vector3.up);

        float speed = npc.Type == YBotNPCType.Run ? runSpeed : walkSpeed;
        return moveDirection * speed;
    }

    private bool TryFindObstacle(Vector3 direction, out RaycastHit nearestHit)
    {
        nearestHit = default;
        if (direction.sqrMagnitude < 0.001f)
            return false;

        Vector3 origin = transform.position + Vector3.up * (characterController.height * 0.5f);
        int hitCount = Physics.SphereCastNonAlloc(
            origin,
            obstacleProbeRadius,
            direction.normalized,
            obstacleHitBuffer,
            obstacleCheckDistance,
            obstacleLayers,
            QueryTriggerInteraction.Ignore);

        float nearestDistance = float.PositiveInfinity;
        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = obstacleHitBuffer[i].collider;
            if (hitCollider == null || hitCollider.transform == transform || hitCollider.transform.IsChildOf(transform))
                continue;
            if (hitCollider.CompareTag(groundTag))
                continue;

            if (obstacleHitBuffer[i].distance < nearestDistance)
            {
                nearestDistance = obstacleHitBuffer[i].distance;
                nearestHit = obstacleHitBuffer[i];
            }
        }

        return nearestHit.collider != null;
    }

    private float GetClearance(Vector3 direction)
    {
        return TryFindObstacle(direction, out RaycastHit hit)
            ? hit.distance
            : obstacleCheckDistance;
    }

    private void ScheduleNextWander()
    {
        float minimum = Mathf.Min(wanderIntervalMin, wanderIntervalMax);
        float maximum = Mathf.Max(wanderIntervalMin, wanderIntervalMax);
        nextWanderTime = Time.time + Random.Range(minimum, maximum);
    }

    private static Vector3 Flatten(Vector3 direction)
    {
        direction.y = 0f;
        return direction;
    }
}
