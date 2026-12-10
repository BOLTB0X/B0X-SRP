using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// YBot 전투 애니메이션 요청을 Animator 파라미터로 전달
/// 입력이나 NPC 판단은 호출자가 담당
/// </summary>
public class YBotCombat : MonoBehaviour
{
    public enum AttackType
    {
        Punch = 1,
        Kick = 2
    }

    public enum PunchHandSide
    {
        Right,
        Left
    }

    [Header("Animator Parameters")]
    [SerializeField] private string isFightingParameter = "IsFighting";
    [SerializeField] private string attackParameter = "Attack";
    [SerializeField] private string hitParameter = "Hit";
    [SerializeField] private string fightingIdleState = "Fighting Idle";

    [Header("Animator States")]
    [SerializeField] private string punchState = "Punching";
    [SerializeField] private string kickState = "Kicking";
    [SerializeField] private string reactionState = "Reaction";
    [SerializeField, Min(0f)] private float attackExitBlendTime = 0.2f;
    [Header("Punch Hand")]
    [SerializeField] private PunchHandSide punchHandSide = PunchHandSide.Left;

    [Header("Punch Soft Targeting")]
    [SerializeField, Min(0.1f)] private float targetSearchRadius = 2.5f;
    [SerializeField, Range(1f, 180f)] private float targetSearchAngle = 100f;
    [SerializeField, Min(0f)] private float targetSearchHeight = 1f;
    [SerializeField, Min(0f)] private float targetTurnDuration = 0.25f;
    [SerializeField, Min(0f)] private float targetTurnSpeed = 720f;

    [Header("Combat Pose Alignment")]
    [Tooltip("공격 포즈의 시각적 정면이 모델 로컬 +Z에서 벗어난 각도. 오른쪽으로 30도 향하면 +30을 입력")]
    [SerializeField, Range(-180f, 180f)] private float combatPoseYawOffset;

    [Header("Attack Hit Detection")]
    [SerializeField, Min(0f)] private float punchDamage = 20f;
    [SerializeField, Min(0f)] private float kickDamage = 30f;
    [SerializeField, Range(0f, 1f)] private float punchHitTime = 0.42f;
    [SerializeField, Range(0f, 1f)] private float kickHitTime = 0.5f;
    [SerializeField] private Transform punchHitPoint;
    [SerializeField] private Transform kickHitPoint;
    [SerializeField, Min(0.01f)] private float punchHitRadius = 0.16f;
    [SerializeField, Min(0.01f)] private float kickHitRadius = 0.22f;
    [SerializeField] private LayerMask hittableLayers = ~0;

    [Header("Safety")]
    [SerializeField, Min(0.5f)] private float attackStartTimeout = 2f;

    private Animator animator;
    private int isFightingHash;
    private int attackHash;
    private int hitHash;
    private int punchStateHash;
    private int kickStateHash;
    private int reactionStateHash;
    private int fightingIdleStateHash;
    private AttackType? activeAttack;
    private float attackRequestedAt;
    private float attackEndRequestedAt;
    private bool attackStateEntered;
    private bool attackEndRequested;
    private bool hitApplied;
    private bool hasLockedAttackTarget;
    private bool poseOffsetApplied;
    private bool hasPendingFacingRestore;
    private YBotNPCHealth lockedAttackTarget;
    private Vector3 attackStartFacing;
    private Vector3 restoreFacing;
    private Quaternion restoreStartRotation;
    private Quaternion restoreTargetRotation;
    private float restoreStartedAt;
    private AttackType? pendingAttackHit;
    private readonly Collider[] hitBuffer = new Collider[16];
    private readonly Collider[] attackTargetBuffer = new Collider[16];
    private readonly HashSet<YBotNPCHealth> damagedTargets = new();

    public bool IsBusy => activeAttack.HasValue;
    public AvatarIKGoal PunchIKGoal => punchHandSide == PunchHandSide.Left
        ? AvatarIKGoal.LeftHand
        : AvatarIKGoal.RightHand;
    public bool IsReacting
    {
        get
        {
            if (animator == null || !animator.isActiveAndEnabled)
                return false;

            if (animator.GetCurrentAnimatorStateInfo(0).shortNameHash == reactionStateHash)
                return true;

            return animator.IsInTransition(0) &&
                   animator.GetNextAnimatorStateInfo(0).shortNameHash == reactionStateHash;
        }
    }

    public void Initialize(Animator targetAnimator)
    {
        animator = targetAnimator;
        isFightingHash = Animator.StringToHash(isFightingParameter);
        attackHash = Animator.StringToHash(attackParameter);
        hitHash = Animator.StringToHash(hitParameter);
        punchStateHash = Animator.StringToHash(punchState);
        kickStateHash = Animator.StringToHash(kickState);
        reactionStateHash = Animator.StringToHash(reactionState);

        if (animator == null)
        {
            Debug.LogError("YBotCombat: Animator 없음", this);
            return;
        }

        if (animator.runtimeAnimatorController == null)
        {
            Debug.LogError("YBotCombat: Animator Controller 없음", animator);
            return;
        }

        string idleStatePath = fightingIdleState.Contains(".")
            ? fightingIdleState
            : $"{animator.GetLayerName(0)}.{fightingIdleState}";
        fightingIdleStateHash = Animator.StringToHash(idleStatePath);

        if (animator.isHuman && animator.avatar != null)
        {
            if (punchHitPoint == null)
                punchHitPoint = animator.GetBoneTransform(
                    punchHandSide == PunchHandSide.Left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (kickHitPoint == null)
                kickHitPoint = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        }

        if (punchHitPoint == null)
            Debug.LogError("YBotCombat: Punch Hit Point를 지정하거나 선택한 펀치 손의 Humanoid 본을 사용해야함", animator);
        if (kickHitPoint == null)
            Debug.LogError("YBotCombat: Kick Hit Point를 지정하거나 Humanoid 오른발 본을 사용해야 함", animator);

        ValidateParameter(isFightingParameter, AnimatorControllerParameterType.Bool);
        ValidateParameter(attackParameter, AnimatorControllerParameterType.Int);
        ValidateParameter(hitParameter, AnimatorControllerParameterType.Trigger);
        ValidateState(punchState, punchStateHash);
        ValidateState(kickState, kickStateHash);
        ValidateState(reactionState, reactionStateHash);
        ValidateState(idleStatePath, fightingIdleStateHash);
    }

    /// <summary>요청한 공격을 시작하고 Fighting Idle 상태로 진입하도록 한다.</summary>
    public bool TryAttack(AttackType attackType)
    {
        if (animator == null || !animator.isActiveAndEnabled || IsBusy)
            return false;

        int attackStateHash = attackType == AttackType.Punch ? punchStateHash : kickStateHash;
        if (animator.runtimeAnimatorController == null || !animator.HasState(0, attackStateHash))
        {
            Debug.LogError($"YBotCombat: 공격 상태 '{attackType}' 없음", animator);
            return false;
        }

        attackStartFacing = GetPlanarForward();
        lockedAttackTarget = attackType == AttackType.Punch ? FindSoftTarget() : null;
        hasLockedAttackTarget = lockedAttackTarget != null;
        poseOffsetApplied = false;
        hasPendingFacingRestore = false;

        animator.SetBool(isFightingHash, true);
        animator.SetInteger(attackHash, (int)attackType);
        activeAttack = attackType;
        attackRequestedAt = Time.time;
        attackStateEntered = false;
        attackEndRequested = false;
        hitApplied = false;
        pendingAttackHit = null;
        damagedTargets.Clear();
        return true;
    }

    public void TickSoftTargeting(bool hasMovementInput)
    {
        if (activeAttack == AttackType.Punch &&
            Time.time - attackRequestedAt < targetTurnDuration)
        {
            Vector3 desiredFacing = lockedAttackTarget != null
                ? lockedAttackTarget.transform.position - transform.position
                : attackStartFacing;
            desiredFacing.y = 0f;

            if (desiredFacing.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRotation =
                    Quaternion.LookRotation(desiredFacing.normalized, Vector3.up) *
                    Quaternion.Euler(0f, -combatPoseYawOffset, 0f);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    targetRotation,
                    targetTurnSpeed * Time.deltaTime
                );
                poseOffsetApplied |= Mathf.Abs(combatPoseYawOffset) > 0.001f;
            }
            return;
        }

        if (!hasPendingFacingRestore)
            return;

        if (hasMovementInput)
        {
            hasPendingFacingRestore = false;
            return;
        }

        float restoreDuration = attackExitBlendTime;
        float progress = restoreDuration <= 0f
            ? 1f
            : Mathf.Clamp01((Time.time - restoreStartedAt) / restoreDuration);
        transform.rotation = Quaternion.Slerp(
            restoreStartRotation,
            restoreTargetRotation,
            Mathf.SmoothStep(0f, 1f, progress)
        );
        if (progress >= 1f)
            hasPendingFacingRestore = false;
    }

    private YBotNPCHealth FindSoftTarget()
    {
        Vector3 searchOrigin = transform.position + Vector3.up * targetSearchHeight;
        int targetCount = Physics.OverlapSphereNonAlloc(
            searchOrigin,
            targetSearchRadius,
            attackTargetBuffer,
            hittableLayers,
            QueryTriggerInteraction.Ignore
        );

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        float minimumDot = Mathf.Cos(targetSearchAngle * 0.5f * Mathf.Deg2Rad);
        float nearestDistanceSquared = targetSearchRadius * targetSearchRadius;
        YBotNPCHealth nearestTarget = null;

        for (int i = 0; i < targetCount; i++)
        {
            Collider candidateCollider = attackTargetBuffer[i];
            if (candidateCollider == null)
                continue;

            YBotNPCHealth candidate = candidateCollider.GetComponentInParent<YBotNPCHealth>();
            if (candidate == null || candidate.transform == transform ||
                candidate.transform.IsChildOf(transform))
                continue;

            Vector3 direction = candidate.transform.position - transform.position;
            direction.y = 0f;
            float distanceSquared = direction.sqrMagnitude;
            if (distanceSquared <= 0.0001f || distanceSquared > nearestDistanceSquared)
                continue;

            if (Vector3.Dot(forward, direction.normalized) < minimumDot)
                continue;

            nearestDistanceSquared = distanceSquared;
            nearestTarget = candidate;
        }

        return nearestTarget;
    }

    private Vector3 GetPlanarForward()
    {
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        return forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
    }

    /// <summary>피해를 받은 NPC의 Reaction 상태를 시작한다.</summary>
    public void ReceiveHit()
    {
        if (animator == null || !animator.isActiveAndEnabled)
            return;

        if (IsBusy)
            FinishAttack();

        animator.ResetTrigger(hitHash);
        animator.SetTrigger(hitHash);
    }

    private void Update()
    {
        if (!activeAttack.HasValue || animator == null || !animator.isActiveAndEnabled)
            return;

        int activeStateHash = activeAttack.Value == AttackType.Punch ? punchStateHash : kickStateHash;
        AnimatorStateInfo currentState = animator.GetCurrentAnimatorStateInfo(0);
        bool isCurrentAttack = currentState.shortNameHash == activeStateHash;
        bool isNextAttack = animator.IsInTransition(0) &&
                            animator.GetNextAnimatorStateInfo(0).shortNameHash == activeStateHash;

        if (isCurrentAttack || isNextAttack)
            attackStateEntered = true;

        if (isCurrentAttack && !hitApplied && !pendingAttackHit.HasValue &&
            currentState.normalizedTime >= GetHitTime(activeAttack.Value))
            pendingAttackHit = activeAttack.Value;

        if (isCurrentAttack && currentState.normalizedTime >= 1f && !attackEndRequested)
        {
            RequestAttackEnd();
            return;
        }

        if (attackStateEntered && !isCurrentAttack && !isNextAttack)
        {
            FinishAttack();
            return;
        }

        if (attackEndRequested && Time.time - attackEndRequestedAt >= attackStartTimeout)
        {
            Debug.LogWarning("YBotCombat: 공격 종료 전이가 완료되지 않아 Attack 파라미터를 초기화", this);
            FinishAttack();
            return;
        }

        // Controller 전이가 잘못 연결되어도 공격 입력이 영구 잠금 상태로 남지 않게
        if (!attackStateEntered && Time.time - attackRequestedAt >= attackStartTimeout)
        {
            Debug.LogWarning("YBotCombat: 공격 상태로 전이되지 않아 Attack 파라미터를 초기화", this);
            FinishAttack();
        }
    }

    private void LateUpdate()
    {
        if (!pendingAttackHit.HasValue)
            return;

        AttackType attackType = pendingAttackHit.Value;
        pendingAttackHit = null;
        ApplyAttackHit(attackType);
    }

    private void RequestAttackEnd()
    {
        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetInteger(attackHash, 0);
            animator.SetBool(isFightingHash, false);
            if (animator.HasState(0, fightingIdleStateHash))
                animator.CrossFadeInFixedTime(fightingIdleStateHash, attackExitBlendTime, 0);
        }

        attackEndRequested = true;
        attackEndRequestedAt = Time.time;
    }

    private void FinishAttack()
    {
        if (poseOffsetApplied)
        {
            restoreFacing = lockedAttackTarget != null
                ? lockedAttackTarget.transform.position - transform.position
                : attackStartFacing;
            restoreFacing.y = 0f;

            if (restoreFacing.sqrMagnitude > 0.0001f)
            {
                restoreStartRotation = transform.rotation;
                restoreTargetRotation = Quaternion.LookRotation(
                    restoreFacing.normalized,
                    Vector3.up
                );
                restoreStartedAt = Time.time;
                hasPendingFacingRestore = true;
            }
        }

        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetInteger(attackHash, 0);
            animator.SetBool(isFightingHash, false);
        }

        activeAttack = null;
        lockedAttackTarget = null;
        hasLockedAttackTarget = false;
        poseOffsetApplied = false;
        attackStateEntered = false;
        attackEndRequested = false;
        pendingAttackHit = null;
    }

    private float GetHitTime(AttackType attackType)
    {
        return attackType == AttackType.Punch ? punchHitTime : kickHitTime;
    }

    private void ApplyAttackHit(AttackType attackType)
    {
        hitApplied = true;
        Transform hitPoint = attackType == AttackType.Punch ? punchHitPoint : kickHitPoint;
        if (hitPoint == null)
        {
            Debug.LogError($"YBotCombat: {attackType} Hit Point가 지정되지 않았습니다.", this);
            return;
        }

        float radius = attackType == AttackType.Punch ? punchHitRadius : kickHitRadius;
        int hitCount = Physics.OverlapSphereNonAlloc(
            hitPoint.position,
            radius,
            hitBuffer,
            hittableLayers,
            QueryTriggerInteraction.Ignore);
        float damage = attackType == AttackType.Punch ? punchDamage : kickDamage;

        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = hitBuffer[i];
            if (hitCollider == null)
                continue;

            YBotNPCHealth targetHealth = hitCollider.GetComponentInParent<YBotNPCHealth>();
            if (targetHealth == null || targetHealth.transform == transform ||
                targetHealth.transform.IsChildOf(transform) ||
                (hasLockedAttackTarget && targetHealth != lockedAttackTarget) ||
                !damagedTargets.Add(targetHealth))
                continue;

            Vector3 impactPoint = hitCollider.ClosestPoint(hitPoint.position);
            targetHealth.TakeDamage(damage, impactPoint, transform.forward);
        }
    }

    public bool TryGetPunchIKTarget(
        Vector3 handPosition,
        float maxReach,
        float surfaceOffset,
        out Vector3 targetPosition,
        out Quaternion targetRotation)
    {
        targetPosition = default;
        targetRotation = Quaternion.identity;

        if (activeAttack != AttackType.Punch || hitApplied || animator == null ||
            !animator.isActiveAndEnabled || !hasLockedAttackTarget ||
            lockedAttackTarget == null)
            return false;

        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        if (state.shortNameHash != punchStateHash ||
            state.normalizedTime < punchHitTime - 0.18f ||
            state.normalizedTime > punchHitTime + 0.12f)
            return false;

        int targetCount = Physics.OverlapSphereNonAlloc(
            handPosition,
            maxReach,
            attackTargetBuffer,
            hittableLayers,
            QueryTriggerInteraction.Ignore);

        float nearestDistance = maxReach;
        Vector3 nearestPoint = default;
        Vector3 nearestNormal = default;
        bool foundTarget = false;

        for (int i = 0; i < targetCount; i++)
        {
            Collider targetCollider = attackTargetBuffer[i];
            if (targetCollider == null)
                continue;

            YBotNPCHealth targetHealth = targetCollider.GetComponentInParent<YBotNPCHealth>();
            if (targetHealth == null || targetHealth != lockedAttackTarget ||
                targetHealth.transform == transform || targetHealth.transform.IsChildOf(transform) ||
                damagedTargets.Contains(targetHealth))
                continue;

            Vector3 point = targetCollider.ClosestPoint(handPosition);
            Vector3 directionToTarget = point - transform.position;
            if (Vector3.Dot(transform.forward, directionToTarget.normalized) <= 0f)
                continue;

            Vector3 normal = handPosition - point;
            float distance = normal.magnitude;
            if (distance >= nearestDistance)
                continue;

            nearestDistance = distance;
            nearestPoint = point;
            nearestNormal = distance > 0.001f ? normal / distance : -transform.forward;
            foundTarget = true;
        }

        if (!foundTarget)
            return false;

        targetPosition = nearestPoint + nearestNormal * surfaceOffset;
        targetRotation = Quaternion.LookRotation(-nearestNormal, Vector3.up);
        return true;
    }

    private void ValidateParameter(string parameterName, AnimatorControllerParameterType expectedType)
    {
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.name != parameterName)
                continue;

            if (parameter.type != expectedType)
                Debug.LogError($"YBotCombat: '{parameterName}' 파라미터 타입은 {expectedType}이어야 합니다.", animator);
            return;
        }

        Debug.LogError($"YBotCombat: Animator 파라미터 '{parameterName}' 없음", animator);
    }

    private void ValidateState(string stateName, int stateHash)
    {
        if (!animator.HasState(0, stateHash))
            Debug.LogError($"YBotCombat: Animator 상태 '{stateName}' 없음", animator);
    }
}
