using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// YBot 전투 애니메이션 요청을 Animator 파라미터로 전달
/// 입력이나 NPC 판단은 호출자가 담당
/// </summary>
public class YBotCombat : MonoBehaviour
{
    private const int FinalHookComboStep = 4;

    public enum AttackType
    {
        Punch = 1,
        Kick = 2,
        HurricaneKick = 3
    }

    public enum PunchHandSide
    {
        Right,
        Left
    }

    [Header("Animator Parameters")]
    [SerializeField] private string isFightingParameter = "IsFighting";
    [SerializeField] private string attackParameter = "Attack";
    [SerializeField] private string punchComboStepParameter = "PunchComboStep";
    [SerializeField] private string hitParameter = "Hit";
    [SerializeField] private string fightingIdleState = "Fighting Idle";

    [Header("Animator States")]
    [SerializeField] private string punchState = "Punching";
    [SerializeField] private string rightPunchState = "Punching2";
    [SerializeField] private string hookPunchState = "Hook Punch";
    [SerializeField] private string kickState = "Kicking";
    [SerializeField] private string hurricaneKickState = "Hurricane Kick";
    [SerializeField] private string reactionState = "Reaction";
    [SerializeField, Min(0f)] private float attackExitBlendTime = 0.2f;

    [Header("Hurricane Kick Spin")]
    [Tooltip("허리케인 킥 애니메이션 한 번 재생하는 동안 회전할 각도")]
    [SerializeField, Min(0f)] private float hurricaneKickRotationPerCycle = 720f;
    [Header("Punch Hand")]
    [SerializeField] private PunchHandSide punchHandSide = PunchHandSide.Left;

    [Header("Soft Targeting (Punch / Kick)")]
    [SerializeField, Min(0.1f)] private float targetSearchRadius = 2.5f;
    [SerializeField, Range(1f, 180f)] private float targetSearchAngle = 100f;
    [SerializeField, Min(0f)] private float targetSearchHeight = 1f;
    [SerializeField, Min(0f)] private float targetTurnDuration = 0.25f;
    [SerializeField, Min(0f)] private float targetTurnSpeed = 720f;

    [Header("Punch Combo")]
    [SerializeField, Min(0.1f)] private float comboSequenceTimeout = 2f;
    [SerializeField] private PunchHandSide hookPunchHandSide = PunchHandSide.Right;

    [Header("Punch Combo Yaw")]
    [Tooltip("Fighting Idle 상태에서 사용할 타겟 방향 보정 각도")]
    [SerializeField, Range(-180f, 180f)] private float fightingIdlePoseYawOffset = -50f;
    [Tooltip("Punching2 상태에서 사용할 타겟 방향 보정 각도")]
    [SerializeField, Range(-180f, 180f)] private float rightPunchPoseYawOffset = -50f;
    [Tooltip("Hook Punch 상태에서 사용할 타겟 방향 보정 각도")]
    [SerializeField, Range(-180f, 180f)] private float hookPunchPoseYawOffset = -50f;

    [Header("Combat Pose Alignment")]
    [Tooltip("펀치 포즈의 시각적 정면이 모델 로컬 +Z에서 벗어난 각도")]
    [SerializeField, Range(-180f, 180f)] private float combatPoseYawOffset = -50.0f;
    [Tooltip("킥 포즈의 시각적 정면이 모델 로컬 +Z에서 벗어난 각도")]
    [SerializeField, Range(-180f, 180f)] private float kickPoseYawOffset = -30.0f;

    [Header("Attack Hit Detection")]
    [SerializeField, Min(0f)] private float punchDamage = 5f;
    [SerializeField, Min(0f)] private float kickDamage = 8f;
    [SerializeField, Min(0f)] private float hurricaneKickDamage = 10f;
    [SerializeField, Range(0f, 1f)] private float punchHitTime = 0.42f;
    [SerializeField, Range(0f, 1f)] private float rightPunchHitTime = 0.42f;
    [SerializeField, Range(0f, 1f)] private float hookPunchHitTime = 0.42f;
    [SerializeField, Range(0f, 1f)] private float kickHitTime = 0.5f;
    [SerializeField, Range(0f, 1f)] private float hurricaneKickHitTime = 0.35f;
    [SerializeField] private Transform punchHitPoint;
    [SerializeField] private Transform rightPunchHitPoint;
    [SerializeField] private Transform hookPunchHitPoint;
    [SerializeField] private Transform kickHitPoint;
    [SerializeField] private Transform hurricaneKickHitPoint;
    [SerializeField, Min(0.01f)] private float punchHitRadius = 0.16f;
    [SerializeField, Min(0.01f)] private float hookPunchHitRadius = 0.24f;
    [SerializeField, Min(0.01f)] private float kickHitRadius = 0.22f;
    [SerializeField, Min(0.01f)] private float hurricaneKickHitRadius = 0.42f;
    [Header("Attack Audio")]
    [SerializeField] private AudioSource attackAudioSource;
    [SerializeField] private AudioClip hookPunchHitSound;
    [SerializeField, Range(0f, 1f)] private float hookPunchHitVolume = 1f;
    [SerializeField] private AudioClip kickHitSound;
    [SerializeField, Range(0f, 1f)] private float kickHitVolume = 0.8f;
    [SerializeField] private AudioClip incomingHitSound;
    [SerializeField, Range(0f, 1f)] private float incomingHitVolume = 0.3f;
    [SerializeField] private LayerMask hittableLayers = ~0;

    [Header("Safety")]
    [SerializeField, Min(0.5f)] private float attackStartTimeout = 2f;

    private Animator animator;
    private int isFightingHash;
    private int attackHash;
    private int punchComboStepHash;
    private int hitHash;
    private int punchStateHash;
    private int rightPunchStateHash;
    private int hookPunchStateHash;
    private int kickStateHash;
    private int hurricaneKickStateHash;
    private int reactionStateHash;
    private int fightingIdleStateHash;
    private AttackType? activeAttack;
    private int punchComboStep;
    private int activePunchAnimationStep;
    private int pendingComboInputs;
    private int pendingPunchComboStep;
    private bool hasPunchComboStepParameter;
    private bool keepFightingStance;
    private float? runtimeKickPoseYawOverride;
    private float attackRequestedAt;
    private float attackStateRequestedAt;
    private float lastPunchComboInputAt;
    private float attackEndRequestedAt;
    private bool attackStateEntered;
    private bool attackEndRequested;
    private bool hitApplied;
    private bool hasLockedAttackTarget;
    private bool poseOffsetApplied;
    private bool hasPendingFacingRestore;
    private YBotNPCHealth lockedAttackTarget;
    private B0XServerClient serverClient;
    private bool warnedMissingServerClient;
    private Vector3 attackStartFacing;
    private Quaternion attackStartRotation;
    private Quaternion restoreStartRotation;
    private Quaternion restoreTargetRotation;
    private float restoreStartedAt;
    private AttackType? pendingAttackHit;
    private readonly Collider[] hitBuffer = new Collider[16];
    private readonly Collider[] attackTargetBuffer = new Collider[16];
    private readonly HashSet<YBotNPCHealth> damagedTargets = new();

    public bool IsBusy => activeAttack.HasValue;
    public bool IsPunchActive => activeAttack == AttackType.Punch;
    public int PunchIKStep => activeAttack == AttackType.Punch
        ? activePunchAnimationStep > 0 ? activePunchAnimationStep : punchComboStep
        : 0;

    public void SetKickPoseYawOffset(float yawOffset)
    {
        runtimeKickPoseYawOverride = Mathf.Clamp(yawOffset, -180f, 180f);
    }

    public void ClearKickPoseYawOffsetOverride()
    {
        runtimeKickPoseYawOverride = null;
    }

    public AvatarIKGoal PunchIKGoal
    {
        get
        {
            PunchHandSide handSide = activeAttack == AttackType.Punch &&
                                     PunchIKStep == 2
                ? PunchHandSide.Right
                    : activeAttack == AttackType.Punch && PunchIKStep == FinalHookComboStep
                    ? hookPunchHandSide
                    : punchHandSide;
            return handSide == PunchHandSide.Left ? AvatarIKGoal.LeftHand : AvatarIKGoal.RightHand;
        }
    }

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
        serverClient = FindAnyObjectByType<B0XServerClient>();
        EnsureAttackAudioSource();
        isFightingHash = Animator.StringToHash(isFightingParameter);
        attackHash = Animator.StringToHash(attackParameter);
        punchComboStepHash = Animator.StringToHash(punchComboStepParameter);
        hitHash = Animator.StringToHash(hitParameter);
        punchStateHash = Animator.StringToHash(punchState);
        rightPunchStateHash = Animator.StringToHash(rightPunchState);
        hookPunchStateHash = Animator.StringToHash(hookPunchState);
        kickStateHash = Animator.StringToHash(kickState);
        hurricaneKickStateHash = Animator.StringToHash(hurricaneKickState);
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

        hasPunchComboStepParameter = false;
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.name != punchComboStepParameter)
                continue;

            if (parameter.type != AnimatorControllerParameterType.Int)
                Debug.LogError($"YBotCombat: '{punchComboStepParameter}' 파라미터 타입은 Int여야 합니다.", animator);
            else
                hasPunchComboStepParameter = true;
            break;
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
            if (rightPunchHitPoint == null)
                rightPunchHitPoint = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hookPunchHitPoint == null)
                hookPunchHitPoint = animator.GetBoneTransform(
                    hookPunchHandSide == PunchHandSide.Left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (kickHitPoint == null)
                kickHitPoint = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            if (hurricaneKickHitPoint == null)
                hurricaneKickHitPoint = kickHitPoint;
        }

        if (punchHitPoint == null)
            Debug.LogError("YBotCombat: Punch Hit Point를 지정하거나 선택한 펀치 손의 Humanoid 본을 사용해야함", animator);
        if (rightPunchHitPoint == null)
            Debug.LogError("YBotCombat: Right Punch Hit Point를 지정하거나 Humanoid 오른손 본을 사용해야 함", animator);
        if (hookPunchHitPoint == null)
            Debug.LogError("YBotCombat: Hook Punch Hit Point를 지정하거나 훅에 사용하는 손의 Humanoid 본을 사용해야 함", animator);
        if (kickHitPoint == null)
            Debug.LogError("YBotCombat: Kick Hit Point를 지정하거나 Humanoid 왼발 본을 사용해야 함", animator);

        ValidateParameter(isFightingParameter, AnimatorControllerParameterType.Bool);
        ValidateParameter(attackParameter, AnimatorControllerParameterType.Int);
        ValidateParameter(hitParameter, AnimatorControllerParameterType.Trigger);
        ValidateState(punchState, punchStateHash);
        ValidateState(kickState, kickStateHash);
        ValidateState(reactionState, reactionStateHash);
        ValidateState(idleStatePath, fightingIdleStateHash);
    }

    /// <summary>요청한 공격을 시작하고 Fighting Idle 상태로 진입</summary>
    public bool TryAttack(AttackType attackType)
    {
        if (animator == null || !animator.isActiveAndEnabled)
            return false;

        if (activeAttack == AttackType.Punch && attackType == AttackType.Punch)
            return TryAdvancePunchCombo();
        if (IsBusy)
            return false;

        if (attackType == AttackType.Punch && !hasPunchComboStepParameter)
        {
            Debug.LogError($"YBotCombat: Animator 파라미터 '{punchComboStepParameter}' 없음 또는 Int가 아님", animator);
            return false;
        }

        int attackStateHash = GetAttackStateHash(attackType);
        if (animator.runtimeAnimatorController == null || !HasAnimatorState(GetAttackStateName(attackType), attackStateHash))
        {
            Debug.LogError($"YBotCombat: 공격 상태 '{attackType}' 없음", animator);
            return false;
        }

        attackStartFacing = GetPlanarForward();
        attackStartRotation = transform.rotation;
        lockedAttackTarget = FindSoftTarget();
        hasLockedAttackTarget = lockedAttackTarget != null;
        punchComboStep = attackType == AttackType.Punch ? 1 : 0;
        activePunchAnimationStep = 0;
        pendingComboInputs = 0;
        poseOffsetApplied = false;
        hasPendingFacingRestore = false;

        animator.SetBool(isFightingHash, true);
        if (attackType == AttackType.Punch)
        {
            animator.SetInteger(attackHash, 0);
            animator.SetInteger(punchComboStepHash, 0);
            animator.SetInteger(punchComboStepHash, punchComboStep);
            lastPunchComboInputAt = Time.time;
        }
        else
            animator.SetInteger(attackHash, (int)attackType);

        // 공격 상태를 즉시 시작해 일반 공격과 같은 단일 실행 흐름을 사용
        if (attackType == AttackType.HurricaneKick)
        {
            GetComponent<YBotMovement>()?.StopHorizontal();
            animator.SetInteger(attackHash, (int)AttackType.HurricaneKick);
            animator.SetBool(isFightingHash, true);
            animator.CrossFadeInFixedTime(hurricaneKickStateHash, 0.05f, 0, 0f);
        }

        activeAttack = attackType;
        attackRequestedAt = Time.time;
        attackStateRequestedAt = attackRequestedAt;
        attackStateEntered = false;
        attackEndRequested = false;
        hitApplied = false;
        pendingAttackHit = null;
        pendingPunchComboStep = 0;
        damagedTargets.Clear();
        return true;
    }

    private bool TryAdvancePunchCombo()
    {
        if (attackEndRequested || punchComboStep < 1 ||
            punchComboStep >= FinalHookComboStep ||
            Time.time - lastPunchComboInputAt > comboSequenceTimeout)
            return false;

        int maxPendingInputs = FinalHookComboStep - punchComboStep;
        if (pendingComboInputs >= maxPendingInputs)
            return false;

        pendingComboInputs++;
        lastPunchComboInputAt = Time.time;
        return true;
    }

    public void TickSoftTargeting(bool hasMovementInput)
    {
        // 허리케인 킥은 타겟 방향 보정을 하지 않고 공격 중 회전도 Update에서 직접 제어한다.
        if (activeAttack == AttackType.HurricaneKick && !attackEndRequested)
            return;

        // 대기 자세에서도 같은 타겟 방향 기준을 유지해 콤보 사이 회전이 튀지 않게 한다.
        if (!activeAttack.HasValue && keepFightingStance && !hasMovementInput)
        {
            // FinishAttack에서 공격 타겟 참조를 정리하므로 대기 중에는 주변 타겟을 다시 찾는다.
            YBotNPCHealth idleTarget = FindSoftTarget();
            if (idleTarget != null)
                lockedAttackTarget = idleTarget;

            if (lockedAttackTarget == null)
                return;

            Vector3 idleFacing = lockedAttackTarget.transform.position - transform.position;
            idleFacing.y = 0f;
            if (idleFacing.sqrMagnitude > 0.0001f)
            {
                Quaternion idleRotation = Quaternion.LookRotation(idleFacing.normalized, Vector3.up) *
                    Quaternion.Euler(0f, -fightingIdlePoseYawOffset, 0f);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, idleRotation, targetTurnSpeed * Time.deltaTime);
            }
        }
        if (!attackEndRequested &&
            (activeAttack == AttackType.Punch || activeAttack == AttackType.Kick) &&
            Time.time - attackRequestedAt < targetTurnDuration)
        {
            Vector3 desiredFacing = lockedAttackTarget != null
                ? lockedAttackTarget.transform.position - transform.position
                : attackStartFacing;
            desiredFacing.y = 0f;

            if (desiredFacing.sqrMagnitude > 0.0001f)
            {
                float poseYawOffset = GetActivePoseYawOffset();
                Quaternion targetRotation =
                    Quaternion.LookRotation(desiredFacing.normalized, Vector3.up) *
                    Quaternion.Euler(0f, -poseYawOffset, 0f);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    targetRotation,
                    targetTurnSpeed * Time.deltaTime
                );
                poseOffsetApplied |= Quaternion.Angle(attackStartRotation, transform.rotation) > 0.1f;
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
        {
            hasPendingFacingRestore = false;
            poseOffsetApplied = false;
        }
    }

    private void EnsureAttackAudioSource()
    {
        if (attackAudioSource != null)
            return;

        // 발걸음 AudioSource와 분리해 이동음이 타격 원샷을 중단시키지 않게 한다.
        attackAudioSource = gameObject.AddComponent<AudioSource>();
        attackAudioSource.playOnAwake = false;
        attackAudioSource.loop = false;
        attackAudioSource.spatialBlend = 0f;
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

            Vector3 targetPoint = candidateCollider.ClosestPoint(searchOrigin);
            if ((targetPoint - searchOrigin).sqrMagnitude <= 0.0001f)
                targetPoint = candidate.transform.position;

            Vector3 direction = targetPoint - transform.position;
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

    private bool HasNearbyTarget()
    {
        float targetSearchRadiusSquared = targetSearchRadius * targetSearchRadius;
        if (lockedAttackTarget != null)
        {
            Vector3 lockedTargetOffset = lockedAttackTarget.transform.position - transform.position;
            lockedTargetOffset.y = 0f;
            if (lockedTargetOffset.sqrMagnitude <= targetSearchRadiusSquared)
                return true;
        }

        Vector3 searchOrigin = transform.position + Vector3.up * targetSearchHeight;
        int targetCount = Physics.OverlapSphereNonAlloc(
            searchOrigin,
            targetSearchRadius,
            attackTargetBuffer,
            hittableLayers,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < targetCount; i++)
        {
            Collider candidateCollider = attackTargetBuffer[i];
            if (candidateCollider == null)
                continue;

            YBotNPCHealth candidate = candidateCollider.GetComponentInParent<YBotNPCHealth>();
            if (candidate == null || candidate.transform == transform ||
                candidate.transform.IsChildOf(transform))
                continue;

            Vector3 offset = candidate.transform.position - transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude <= targetSearchRadiusSquared)
                return true;
        }

        return false;
    }

    private Vector3 GetPlanarForward()
    {
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        return forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
    }

    private float GetActivePoseYawOffset()
    {
        if (!activeAttack.HasValue && keepFightingStance)
            return fightingIdlePoseYawOffset;
        if (activeAttack == AttackType.Kick || activeAttack == AttackType.HurricaneKick)
            return runtimeKickPoseYawOverride ?? kickPoseYawOffset;

        return activePunchAnimationStep switch
        {
            2 => rightPunchPoseYawOffset,
            FinalHookComboStep => hookPunchPoseYawOffset,
            _ => combatPoseYawOffset
        };
    }

    /// <summary>피해를 받은 NPC의 Reaction 상태를 시작</summary>
    public void ReceiveHit()
    {
        if (GetComponent<YBotPlayerHealth>() != null)
            PlayIncomingHitSound();

        if (animator == null || !animator.isActiveAndEnabled)
            return;

        bool remainInFightingStance = keepFightingStance || IsBusy || animator.GetBool(isFightingHash);
        if (IsBusy)
            FinishAttack();

        keepFightingStance = remainInFightingStance;
        animator.SetBool(isFightingHash, remainInFightingStance);
        animator.ResetTrigger(hitHash);
        animator.SetTrigger(hitHash);
        Debug.Log(
            $"[B0X-HIT-ANIM] Hit trigger set; currentState={animator.GetCurrentAnimatorStateInfo(0).shortNameHash}, " +
            $"attackBusy={IsBusy}",
            this);
    }

    private void Update()
    {
        if (animator == null || !animator.isActiveAndEnabled)
            return;

        if (!activeAttack.HasValue)
        {
            if (keepFightingStance && !HasNearbyTarget())
            {
                keepFightingStance = false;
                animator.SetBool(isFightingHash, false);
            }
            return;
        }

        AnimatorStateInfo currentState = animator.GetCurrentAnimatorStateInfo(0);
        if (activeAttack == AttackType.HurricaneKick && !attackEndRequested &&
            currentState.shortNameHash == hurricaneKickStateHash)
            UpdateHurricaneKickSpin(currentState.normalizedTime);

        int currentPunchStateStep = activeAttack == AttackType.Punch
            ? attackEndRequested
                ? activePunchAnimationStep
                : GetPunchComboStepForState(currentState.shortNameHash)
            : 0;
        if (currentPunchStateStep > 0 && currentPunchStateStep != activePunchAnimationStep)
        {
            activePunchAnimationStep = currentPunchStateStep;
            attackRequestedAt = Time.time;
            hitApplied = false;
            damagedTargets.Clear();
        }

        if (activeAttack == AttackType.Punch && pendingComboInputs > 0 &&
            currentPunchStateStep == punchComboStep &&
            currentPunchStateStep < FinalHookComboStep &&
            hitApplied && !animator.IsInTransition(0))
        {
            int nextComboStep = currentPunchStateStep + 1;
            int nextStateHash = GetPunchStateHash(nextComboStep);
            if (!animator.HasState(0, nextStateHash))
            {
                Debug.LogError(
                    $"YBotCombat: 콤보 상태 '{GetPunchStateName(nextComboStep)}' 없음",
                    animator);
                pendingComboInputs = 0;
                RequestAttackEnd();
                return;
            }

            pendingComboInputs--;
            punchComboStep = nextComboStep;
            animator.SetInteger(punchComboStepHash, punchComboStep);
            attackStateEntered = false;
            attackStateRequestedAt = Time.time;
            return;
        }

        if (activeAttack == AttackType.Punch &&
            punchComboStep < FinalHookComboStep &&
            Time.time - lastPunchComboInputAt >= comboSequenceTimeout && !attackEndRequested)
        {
            pendingComboInputs = 0;
            RequestAttackEnd();
            return;
        }

        int activeStateHash = GetActiveAttackStateHash();
        bool isCurrentAttack = currentState.shortNameHash == activeStateHash;
        bool isNextAttack = animator.IsInTransition(0) &&
                            animator.GetNextAnimatorStateInfo(0).shortNameHash == activeStateHash;

        if (isCurrentAttack || isNextAttack)
            attackStateEntered = true;

        int hitComboStep = activeAttack == AttackType.Punch
            ? currentPunchStateStep
            : 0;
        bool isHitState = activeAttack == AttackType.Punch
            ? hitComboStep > 0
            : isCurrentAttack;
        float hitTime = activeAttack == AttackType.Punch
            ? GetHitTime(AttackType.Punch, hitComboStep)
            : GetHitTime(activeAttack.Value);

        float normalizedHitTime = currentState.normalizedTime;
        if (isHitState && !hitApplied && !pendingAttackHit.HasValue &&
            normalizedHitTime >= hitTime)
        {
            pendingAttackHit = activeAttack.Value;
            pendingPunchComboStep = activeAttack == AttackType.Punch ? hitComboStep : 0;
        }

        bool isLastPunchState = activeAttack != AttackType.Punch ||
                                currentPunchStateStep == punchComboStep;
        if (isCurrentAttack &&
            isLastPunchState &&
            currentState.normalizedTime >= 1f &&
            !attackEndRequested)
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
        if (!attackStateEntered && Time.time - attackStateRequestedAt >= attackStartTimeout)
        {
            AnimatorStateInfo failedCurrentState = animator.GetCurrentAnimatorStateInfo(0);
            int nextStateHash = animator.IsInTransition(0)
                ? animator.GetNextAnimatorStateInfo(0).shortNameHash
                : 0;
            int comboStep = hasPunchComboStepParameter
                ? animator.GetInteger(punchComboStepHash)
                : 0;
            Debug.LogWarning(
                $"YBotCombat: 공격 상태 진입 실패. Current={failedCurrentState.shortNameHash}, " +
                $"Next={nextStateHash}, Attack={animator.GetInteger(attackHash)}, PunchComboStep={comboStep}",
                this);
            FinishAttack();
        }
    }

    private void LateUpdate()
    {
        if (!pendingAttackHit.HasValue)
            return;

        AttackType attackType = pendingAttackHit.Value;
        int comboStep = pendingPunchComboStep;
        pendingAttackHit = null;
        pendingPunchComboStep = 0;
        ApplyAttackHit(attackType, comboStep);
    }

    private void RequestAttackEnd()
    {
        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetInteger(attackHash, 0);
            keepFightingStance = HasNearbyTarget();
            animator.SetBool(isFightingHash, keepFightingStance);
            if (activeAttack == AttackType.Punch)
            {
                animator.SetInteger(punchComboStepHash, 0);
                pendingComboInputs = 0;
            }
            else if (animator.HasState(0, fightingIdleStateHash))
                animator.CrossFadeInFixedTime(fightingIdleStateHash, attackExitBlendTime, 0);
        }

        BeginFacingRestore();
        attackEndRequested = true;
        attackEndRequestedAt = Time.time;
    }

    private void FinishAttack()
    {
        if (!attackEndRequested)
            BeginFacingRestore();

        bool remainInFightingStance = attackEndRequested && keepFightingStance;
        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetInteger(attackHash, 0);
            animator.SetBool(isFightingHash, remainInFightingStance);
            if (activeAttack == AttackType.Punch && hasPunchComboStepParameter)
                animator.SetInteger(punchComboStepHash, 0);
        }

        activeAttack = null;
        punchComboStep = 0;
        activePunchAnimationStep = 0;
        pendingComboInputs = 0;
        keepFightingStance = remainInFightingStance;
        lockedAttackTarget = null;
        hasLockedAttackTarget = false;
        poseOffsetApplied = false;
        attackStateEntered = false;
        attackEndRequested = false;
        pendingAttackHit = null;
        pendingPunchComboStep = 0;
    }

    private void UpdateHurricaneKickSpin(float normalizedTime)
    {
        float progress = Mathf.Clamp01(normalizedTime);
        float rotation = progress * hurricaneKickRotationPerCycle;
        if (rotation <= 0f)
            return;

        transform.rotation = Quaternion.AngleAxis(rotation, Vector3.up) * attackStartRotation;
        poseOffsetApplied = true;
    }

    private void BeginFacingRestore()
    {
        if (!poseOffsetApplied)
            return;

        restoreStartRotation = transform.rotation;
        restoreTargetRotation = attackStartRotation;
        restoreStartedAt = Time.time;
        hasPendingFacingRestore = true;
    }

    private float GetHitTime(AttackType attackType)
    {
        return GetHitTime(attackType, punchComboStep);
    }

    private float GetHitTime(AttackType attackType, int comboStep)
    {
        return attackType switch
        {
            AttackType.Kick => kickHitTime,
            AttackType.HurricaneKick => hurricaneKickHitTime,
            _ => comboStep switch
            {
                2 => rightPunchHitTime,
                FinalHookComboStep => hookPunchHitTime,
                _ => punchHitTime
            }
        };
    }

    private int GetActiveAttackStateHash()
    {
        if (activeAttack == AttackType.Kick || activeAttack == AttackType.HurricaneKick)
            return GetAttackStateHash(activeAttack.Value);

        if (attackEndRequested && activePunchAnimationStep > 0)
            return GetPunchStateHash(activePunchAnimationStep);

        return GetPunchStateHash(punchComboStep);
    }

    private int GetAttackStateHash(AttackType attackType)
    {
        return attackType switch
        {
            AttackType.Kick => kickStateHash,
            AttackType.HurricaneKick => hurricaneKickStateHash,
            _ => punchStateHash
        };
    }

    private string GetAttackStateName(AttackType attackType)
    {
        return attackType switch
        {
            AttackType.Kick => kickState,
            AttackType.HurricaneKick => hurricaneKickState,
            _ => punchState
        };
    }

    private int GetPunchStateHash(int comboStep)
    {
        return comboStep switch
        {
            2 => rightPunchStateHash,
            FinalHookComboStep => hookPunchStateHash,
            _ => punchStateHash
        };
    }

    private int GetPunchComboStepForState(int stateHash)
    {
        if (stateHash == hookPunchStateHash)
            return FinalHookComboStep;
        if (stateHash == rightPunchStateHash)
            return 2;
        // The left-punch state is reused for combo steps 1 and 3.
        if (stateHash == punchStateHash)
            return punchComboStep >= 3 ? 3 : 1;
        return 0;
    }

    private string GetPunchStateName(int comboStep)
    {
        return comboStep switch
        {
            2 => rightPunchState,
            FinalHookComboStep => hookPunchState,
            _ => punchState
        };
    }

    private Transform GetPunchHitPoint(int comboStep)
    {
        return comboStep switch
        {
            2 => rightPunchHitPoint,
            FinalHookComboStep => hookPunchHitPoint,
            _ => punchHitPoint
        };
    }

    private void ApplyAttackHit(AttackType attackType, int comboStep = 0)
    {
        hitApplied = true;
        Transform hitPoint = attackType switch
        {
            AttackType.Punch => GetPunchHitPoint(comboStep),
            AttackType.HurricaneKick => hurricaneKickHitPoint != null ? hurricaneKickHitPoint : kickHitPoint,
            _ => kickHitPoint
        };
        if (hitPoint == null)
        {
            Debug.LogError($"YBotCombat: {attackType} Hit Point가 지정되지 않았습니다.", this);
            return;
        }

        float radius = attackType switch
        {
            AttackType.Punch => comboStep == FinalHookComboStep ? hookPunchHitRadius : punchHitRadius,
            AttackType.HurricaneKick => hurricaneKickHitRadius,
            _ => kickHitRadius
        };
        float damage = attackType switch
        {
            AttackType.Punch => punchDamage,
            AttackType.HurricaneKick => hurricaneKickDamage,
            _ => kickDamage
        };

        if (serverClient == null)
            serverClient = FindAnyObjectByType<B0XServerClient>();

        if (serverClient != null)
        {
            RequestServerNpcHit(serverClient, attackType, hitPoint, radius, comboStep);
            return;
        }

        if (!warnedMissingServerClient)
        {
            Debug.LogWarning("YBotCombat: B0XServerClient가 없어 공격 판정을 로컬에서 처리합니다.", this);
            warnedMissingServerClient = true;
        }

        int hitCount = Physics.OverlapSphereNonAlloc(
            hitPoint.position,
            radius,
            hitBuffer,
            hittableLayers,
            QueryTriggerInteraction.Ignore);
        bool didHit = false;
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
            didHit = true;
        }

        if (didHit)
            PlayHitSound(attackType);
    }

    private void RequestServerNpcHit(
        B0XServerClient client,
        AttackType attackType,
        Transform hitPoint,
        float radius,
        int comboStep)
    {
        YBotNPCHealth[] npcTargets = FindObjectsByType<YBotNPCHealth>(FindObjectsSortMode.None);
        var snapshots = new List<B0XServerClient.NpcTargetSnapshot>();
        var targetsById = new Dictionary<string, YBotNPCHealth>();

        foreach (YBotNPCHealth target in npcTargets)
        {
            if (target == null || !target.isActiveAndEnabled ||
                target.transform == transform || target.transform.IsChildOf(transform) ||
                (hasLockedAttackTarget && target != lockedAttackTarget))
                continue;

            string targetId = target.NetworkId;
            targetsById[targetId] = target;
            Collider[] colliders = target.GetComponentsInChildren<Collider>();
            foreach (Collider targetCollider in colliders)
            {
                if (targetCollider == null || !targetCollider.enabled ||
                    !targetCollider.gameObject.activeInHierarchy || targetCollider.isTrigger)
                    continue;

                Vector3 surfacePoint = targetCollider.ClosestPoint(hitPoint.position);
                snapshots.Add(new B0XServerClient.NpcTargetSnapshot
                {
                    TargetId = targetId,
                    X = surfacePoint.x,
                    Y = surfacePoint.y,
                    Z = surfacePoint.z,
                    MaximumHealth = target.MaximumHealth
                });
            }
        }

        Vector3 attackDirection = transform.forward;
        int serverComboStep = attackType == AttackType.Punch
            ? activePunchAnimationStep > 0 ? activePunchAnimationStep : comboStep
            : 0;
        client.RequestNpcHit(
            attackType.ToString(),
            serverComboStep,
            hitPoint.position,
            radius,
            snapshots.ToArray(),
            response => ApplyServerNpcAttackResult(response, targetsById, attackDirection, attackType));
    }

    private void ApplyServerNpcAttackResult(
        B0XServerClient.NpcAttackResponse response,
        Dictionary<string, YBotNPCHealth> targetsById,
        Vector3 attackDirection,
        AttackType attackType)
    {
        if (response == null || !response.Accepted)
        {
            Debug.LogWarning($"YBotCombat: 서버 {attackType} 판정 거부: {response?.Message ?? "응답 없음"}", this);
            return;
        }

        bool didHit = false;
        if (response.Npcs != null)
        {
            foreach (B0XServerClient.NpcHealthResult result in response.Npcs)
            {
                if (result == null || !result.Hit || !targetsById.TryGetValue(result.TargetId, out YBotNPCHealth target) || target == null)
                    continue;

                Vector3 impactPoint = result.ImpactPoint == null
                    ? target.transform.position + Vector3.up
                    : new Vector3(result.ImpactPoint.X, result.ImpactPoint.Y, result.ImpactPoint.Z);
                target.ApplyServerHealth(result.Health, impactPoint, attackDirection);
                Debug.Log($"YBotCombat: 서버 판정 적중 NPC={target.name}, HP={result.Health:0}", target);
                didHit = true;
            }
        }

        if (didHit)
            PlayHitSound(attackType);
    }

    private void PlayHitSound(AttackType attackType)
    {
        if (attackAudioSource == null)
            EnsureAttackAudioSource();

        AudioClip clip = attackType == AttackType.Punch ? hookPunchHitSound : kickHitSound;
        float volume = attackType == AttackType.Punch ? hookPunchHitVolume : kickHitVolume;
        if (clip != null && volume > 0f)
            attackAudioSource.PlayOneShot(clip, volume);
    }

    private void PlayIncomingHitSound()
    {
        if (attackAudioSource == null)
            EnsureAttackAudioSource();

        AudioClip clip = incomingHitSound != null ? incomingHitSound : hookPunchHitSound;
        if (clip != null && incomingHitVolume > 0f)
            attackAudioSource.PlayOneShot(clip, incomingHitVolume);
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
        float hitTime = GetHitTime(AttackType.Punch, punchComboStep);
        if (state.shortNameHash != GetActiveAttackStateHash() ||
            state.normalizedTime < hitTime - 0.18f ||
            state.normalizedTime > hitTime + 0.12f)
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
        if (!HasAnimatorState(stateName, stateHash))
            Debug.LogError($"YBotCombat: Animator 상태 '{stateName}' 없음", animator);
    }

    private bool HasAnimatorState(string stateName, int shortNameHash)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return false;

        string fullPath = stateName.Contains(".")
            ? stateName
            : $"{animator.GetLayerName(0)}.{stateName}";
        return animator.HasState(0, Animator.StringToHash(fullPath)) ||
               animator.HasState(0, shortNameHash);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = transform.position + Vector3.up * targetSearchHeight;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude <= 0.0001f)
            forward = Vector3.forward;

        float halfAngle = targetSearchAngle * 0.5f;
        Vector3 leftBoundary = Quaternion.AngleAxis(-halfAngle, Vector3.up) * forward;
        Vector3 rightBoundary = Quaternion.AngleAxis(halfAngle, Vector3.up) * forward;

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(origin, targetSearchRadius);
        Gizmos.DrawLine(origin, origin + leftBoundary * targetSearchRadius);
        Gizmos.DrawLine(origin, origin + rightBoundary * targetSearchRadius);

        const int arcSegments = 24;
        Vector3 previousPoint = origin + leftBoundary * targetSearchRadius;
        for (int i = 1; i <= arcSegments; i++)
        {
            float angle = Mathf.Lerp(-halfAngle, halfAngle, (float)i / arcSegments);
            Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * forward;
            Vector3 point = origin + direction * targetSearchRadius;
            Gizmos.DrawLine(previousPoint, point);
            previousPoint = point;
        }

        if (Application.isPlaying && lockedAttackTarget != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(origin, lockedAttackTarget.transform.position);
        }
    }
}
