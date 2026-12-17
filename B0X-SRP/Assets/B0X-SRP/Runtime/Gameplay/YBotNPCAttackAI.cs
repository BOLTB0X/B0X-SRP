using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Walk/Run NPC가 플레이어를 발견하면 가까이서 펀치와 킥을 번갈아 시도한다.</summary>
[RequireComponent(typeof(YBotNPC))]
public class YBotNPCAttackAI : MonoBehaviour
{
    [SerializeField, Min(0.5f)] private float detectionRange = 8f;
    [SerializeField, Range(1f, 180f)] private float detectionAngle = 120f;
    [Tooltip("NPC가 멈추고 공격을 시작하는 플레이어와의 거리")]
    [SerializeField, Min(0.5f)] private float attackRange = 1.8f;
    [SerializeField, Min(0f)] private float attackCooldown = 1.1f;
    [SerializeField, Min(0f)] private float punchDamage = 8f;
    [SerializeField, Min(0f)] private float kickDamage = 12f;
    [SerializeField, Range(0f, 1f)] private float punchHitTime = 0.42f;
    [SerializeField, Range(0f, 1f)] private float kickHitTime = 0.5f;
    [SerializeField, Min(0.05f)] private float punchHitRadius = 0.45f;
    [SerializeField, Min(0.05f)] private float kickHitRadius = 0.55f;
    [Tooltip("공격 애니메이션의 타격 시점에 피해를 줄 수 있는 최대 거리")]
    [SerializeField, Min(0.5f)] private float hitReach = 2.1f;
    [Tooltip("플레이어 몸통 판정 구체의 반지름")]
    [SerializeField, Min(0.05f)] private float targetHitRadius = 0.65f;
    [SerializeField] private string punchState = "Punching";
    [SerializeField] private string kickState = "Kicking";
    [SerializeField] private string attackParameter = "Attack";

    private YBotNPC npc;
    private YBotNPCMovement movement;
    private Animator animator;
    private YBotPlayerHealth player;
    private B0XServerClient serverClient;
    private string serverAttackerId;
    private bool attacking;
    private bool kickNext = true;
    private bool hitApplied;
    private float nextAttackTime;
    private float attackDuration = 3f;
    private float attackStartedAt;
    private Transform punchBone;
    private Transform kickBone;
    private int activeStateHash;
    private int attackParameterHash;
    private bool playerDetected;

    public void ConfigureAttackDistances(float startRange, float maxHitReach)
    {
        attackRange = Mathf.Max(0.5f, startRange);
        hitReach = Mathf.Max(0.5f, maxHitReach);
    }

    private void Awake()
    {
        npc = GetComponent<YBotNPC>();
        movement = GetComponent<YBotNPCMovement>();
        animator = GetComponentInChildren<Animator>();
        serverClient = FindAnyObjectByType<B0XServerClient>();
        serverAttackerId = Guid.NewGuid().ToString("N");
        attackParameterHash = Animator.StringToHash(attackParameter);
        if (animator != null && animator.isHuman)
        {
            punchBone = animator.GetBoneTransform(HumanBodyBones.RightHand);
            kickBone = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        }
    }

    private void Update()
    {
        if (npc == null || (npc.Type != YBotNPCType.Walk && npc.Type != YBotNPCType.Run)) return;
        if (player == null) player = FindAnyObjectByType<YBotPlayerHealth>();
        if (player == null || player.CurrentHealth <= 0f || animator == null)
        {
            if (movement != null)
            {
                movement.ClearChaseTarget();
                movement.SetMovementPaused(true);
            }
            npc?.SetFightingIdle(false);
            return;
        }

        Vector3 toPlayer = player.transform.position - transform.position;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;

        if (!playerDetected)
        {
            bool inDetectionRange = distance <= detectionRange && distance > 0.01f;
            bool inDetectionAngle = Vector3.Angle(transform.forward, toPlayer) <= detectionAngle * 0.5f;
            if (!inDetectionRange || !inDetectionAngle)
                return;

            playerDetected = true;
        }

        if (movement != null)
            movement.SetChaseTarget(player.transform, attackRange);

        if (distance <= attackRange)
        {
            if (movement != null)
            {
                movement.ClearChaseTarget();
                movement.SetMovementPaused(true);
            }
            if (distance > 0.001f)
                transform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
            npc.SetFightingIdle(true);
        }
        else
        {
            if (movement != null)
                movement.SetMovementPaused(false);
            npc.SetFightingIdle(false);
        }

        if (attacking)
        {
            if (distance > 0.001f) transform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (!hitApplied && state.shortNameHash == activeStateHash && state.normalizedTime >= (kickNext ? kickHitTime : punchHitTime))
                ApplyHit();
            bool attackAnimationFinished = state.shortNameHash == activeStateHash &&
                                           !animator.IsInTransition(0) &&
                                           state.normalizedTime >= 1f;
            bool attackTimedOut = Time.time - attackStartedAt >= attackDuration;
            if (attackAnimationFinished || attackTimedOut)
            {
                attacking = false;
                if (animator != null)
                    animator.SetInteger(attackParameterHash, 0);
                if (movement != null) movement.enabled = true;
                bool stayInCombat = distance <= attackRange;
                if (movement != null)
                    movement.SetMovementPaused(stayInCombat);
                if (stayInCombat)
                    npc.PlayFightingIdle();
                else
                    npc.SetFightingIdle(false);
                nextAttackTime = Time.time + attackCooldown;
            }
            return;
        }

        if (distance > attackRange || Time.time < nextAttackTime) return;
        StartAttack(toPlayer.normalized);
    }

    private void StartAttack(Vector3 direction)
    {
        bool useKick = !kickNext;
        string stateName = useKick ? kickState : punchState;
        activeStateHash = Animator.StringToHash(stateName);
        if (!animator.HasState(0, activeStateHash))
        {
            Debug.LogWarning($"YBotNPCAttackAI: Animator 상태 '{stateName}'를 찾지 못했습니다.", animator);
            return;
        }

        kickNext = useKick;
        transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        animator.SetInteger(attackParameterHash, useKick ? 2 : 1);
        attacking = true;
        hitApplied = false;
        attackStartedAt = Time.time;
        // Animation exit is driven by normalizedTime; this is only a failsafe for a broken transition.
        attackDuration = 3f;
        if (movement != null) movement.enabled = false;
    }

    private void ApplyHit()
    {
        hitApplied = true;
        bool isKick = kickNext;
        Vector3 attackOrigin = isKick && kickBone != null
            ? kickBone.position
            : !isKick && punchBone != null
                ? punchBone.position
                : transform.position + Vector3.up * 1f;

        if (serverClient == null)
            serverClient = FindAnyObjectByType<B0XServerClient>();
        if (serverClient != null)
        {
            RequestServerPlayerHit(serverClient, isKick, attackOrigin);
            return;
        }

        Vector3 toPlayer = player.transform.position - transform.position;
        toPlayer.y = 0f;
        float playerDistance = toPlayer.magnitude;
        if (playerDistance > hitReach)
            return;

        // Attack animations and NPC roots can have different forward offsets. Use a
        // forgiving front arc, then check whether the target body is near the limb.
        if (Vector3.Dot(transform.forward, toPlayer.normalized) < 0.15f)
            return;

        Vector3 targetCenter = player.transform.position + Vector3.up;
        float limbRadius = isKick ? kickHitRadius : punchHitRadius;
        float contactRadius = targetHitRadius + limbRadius;
        if ((targetCenter - attackOrigin).sqrMagnitude > contactRadius * contactRadius &&
            playerDistance > attackRange)
            return;

        Collider[] hits = Physics.OverlapSphere(
            targetCenter,
            targetHitRadius,
            ~0,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null || hits[i].transform.IsChildOf(transform)) continue;
            YBotPlayerHealth health = hits[i].GetComponentInParent<YBotPlayerHealth>();
            if (health != null && health == player)
            {
                Vector3 playerDirection = player.transform.position - transform.position;
                playerDirection.y = 0f;
                if (playerDirection.magnitude <= hitReach)
                {
                    health.TakeDamage(isKick ? kickDamage : punchDamage);
                    YBotCombat playerCombat = player.GetComponent<YBotCombat>();
                    if (playerCombat != null)
                        playerCombat.ReceiveHit();
                }
                break;
            }
        }
    }

    private void RequestServerPlayerHit(B0XServerClient client, bool isKick, Vector3 attackOrigin)
    {
        YBotPlayerHealth hitPlayer = player;
        Vector3 playerPosition = hitPlayer.transform.position;
        Vector3 playerCenter = playerPosition + Vector3.up;
        Collider[] playerColliders = hitPlayer.GetComponentsInChildren<Collider>();
        var targetPoints = new List<Vector3>(playerColliders.Length);
        foreach (Collider playerCollider in playerColliders)
        {
            if (playerCollider == null || !playerCollider.enabled ||
                !playerCollider.gameObject.activeInHierarchy || playerCollider.isTrigger)
                continue;

            targetPoints.Add(playerCollider.ClosestPoint(playerCenter));
        }

        client.RequestPlayerHit(
            isKick ? "NpcKick" : "NpcPunch",
            serverAttackerId,
            transform.position,
            transform.forward,
            attackOrigin,
            playerPosition,
            playerCenter,
            hitReach,
            attackRange,
            isKick ? kickHitRadius : punchHitRadius,
            targetHitRadius,
            hitPlayer.MaximumHealth,
            targetPoints.ToArray(),
            response =>
            {
                if (response == null || !response.Accepted)
                {
                    Debug.LogWarning($"YBotNPCAttackAI: 서버 피격 판정 거부: {response?.Message ?? "응답 없음"}", this);
                    return;
                }

                if (!response.PlayerHit || hitPlayer == null)
                    return;

                hitPlayer.ApplyServerHealth(response.Health);
                YBotCombat playerCombat = hitPlayer.GetComponent<YBotCombat>();
                if (playerCombat != null)
                    playerCombat.ReceiveHit();
            });
    }
}
