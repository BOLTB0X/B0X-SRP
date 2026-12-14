using UnityEngine;

/// <summary>Walk/Run NPC가 플레이어를 발견하면 가까이서 펀치와 킥을 번갈아 시도한다.</summary>
[RequireComponent(typeof(YBotNPC))]
public class YBotNPCAttackAI : MonoBehaviour
{
    [SerializeField, Min(0.5f)] private float detectionRange = 8f;
    [SerializeField, Range(1f, 180f)] private float detectionAngle = 120f;
    [SerializeField, Min(0.5f)] private float attackRange = 1.8f;
    [SerializeField, Min(0f)] private float attackCooldown = 1.1f;
    [SerializeField, Min(0f)] private float punchDamage = 8f;
    [SerializeField, Min(0f)] private float kickDamage = 12f;
    [SerializeField, Range(0f, 1f)] private float punchHitTime = 0.42f;
    [SerializeField, Range(0f, 1f)] private float kickHitTime = 0.5f;
    [SerializeField, Min(0.05f)] private float hitRadius = 0.45f;
    [SerializeField] private string punchState = "Punching";
    [SerializeField] private string kickState = "Kicking";

    private YBotNPC npc;
    private YBotNPCMovement movement;
    private Animator animator;
    private YBotPlayerHealth player;
    private bool attacking;
    private bool kickNext;
    private bool hitApplied;
    private float nextAttackTime;
    private float attackDuration = 0.8f;
    private float attackStartedAt;
    private Transform hitBone;
    private int activeStateHash;
    private bool playerDetected;

    private void Awake()
    {
        npc = GetComponent<YBotNPC>();
        movement = GetComponent<YBotNPCMovement>();
        animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.isHuman)
            hitBone = animator.GetBoneTransform(HumanBodyBones.RightHand);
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
            if (Time.time - attackStartedAt >= attackDuration)
            {
                attacking = false;
                if (movement != null) movement.enabled = true;
                bool stayInCombat = distance <= attackRange;
                if (movement != null)
                    movement.SetMovementPaused(stayInCombat);
                npc.SetFightingIdle(stayInCombat);
                nextAttackTime = Time.time + attackCooldown;
            }
            return;
        }

        if (distance > attackRange || Time.time < nextAttackTime) return;
        StartAttack(toPlayer.normalized);
    }

    private void StartAttack(Vector3 direction)
    {
        kickNext = !kickNext;
        string stateName = kickNext ? kickState : punchState;
        activeStateHash = Animator.StringToHash(stateName);
        if (!animator.HasState(0, activeStateHash)) return;
        transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        animator.Play(activeStateHash, 0, 0f);
        attacking = true;
        hitApplied = false;
        attackStartedAt = Time.time;
        attackDuration = 0.8f;
        if (movement != null) movement.enabled = false;
    }

    private void ApplyHit()
    {
        hitApplied = true;
        Vector3 center = hitBone != null ? hitBone.position : transform.position + Vector3.up;
        Collider[] hits = Physics.OverlapSphere(center, hitRadius, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null || hits[i].transform.IsChildOf(transform)) continue;
            YBotPlayerHealth health = hits[i].GetComponentInParent<YBotPlayerHealth>();
            if (health != null && health == player)
            {
                health.TakeDamage(kickNext ? kickDamage : punchDamage);
                break;
            }
        }
    }
}
