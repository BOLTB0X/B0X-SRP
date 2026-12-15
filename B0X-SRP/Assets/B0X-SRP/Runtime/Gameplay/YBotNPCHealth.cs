using System;
using System.Collections;
using UnityEngine;

/// <summary>NPC 체력과 피해 처리를 제공한다.</summary>
[RequireComponent(typeof(YBotNPC))]
public class YBotNPCHealth : MonoBehaviour
{
    [SerializeField, Min(1f)] private float maximumHealth = 100f;
    [SerializeField, Min(0.5f)] private float healthBarHeight = 2.25f;

    [Header("Hit Effect")]
    [SerializeField] private GameObject hitEffectPrefab;
    [SerializeField, Min(0.1f)] private float hitEffectLifetime = 3.0f;
    [SerializeField, Min(0.01f)] private float hitEffectScale = 1.0f;
    [SerializeField] private bool alignHitEffectToAttack = false;

    private float currentHealth;
    private bool isDead;
    private string networkId;

    public float CurrentHealth => currentHealth;
    public float MaximumHealth => maximumHealth;
    public float HealthRatio => maximumHealth > 0f ? currentHealth / maximumHealth : 0f;
    public float HealthBarHeight => healthBarHeight;
    public string NetworkId
    {
        get
        {
            if (string.IsNullOrEmpty(networkId))
                networkId = Guid.NewGuid().ToString("N");
            return networkId;
        }
    }

    public void SetHitEffectPrefab(GameObject prefab)
    {
        hitEffectPrefab = prefab;
    }

    public void ConfigureHitEffect(GameObject prefab, float lifetime, float scale, bool alignToAttack)
    {
        hitEffectPrefab = prefab;
        hitEffectLifetime = Mathf.Max(0.1f, lifetime);
        hitEffectScale = Mathf.Max(0.01f, scale);
        alignHitEffectToAttack = alignToAttack;
    }

    private void Awake()
    {
        currentHealth = maximumHealth;
        if (NPCStatusHUD.Instance != null)
            NPCStatusHUD.Instance.RegisterHealthBar(this);
    }

    private void OnDestroy()
    {
        if (NPCStatusHUD.Instance != null)
            NPCStatusHUD.Instance.UnregisterHealthBar(this);
    }

    /// <summary>공격 코드에서 호출해 NPC에 피해</summary>
    public void TakeDamage(float damage)
    {
        Vector3 defaultImpactPoint = transform.position + Vector3.up * (healthBarHeight * 0.45f);
        TakeDamage(damage, defaultImpactPoint, Vector3.forward);
    }

    /// <summary>피해량과 함께 실제 타격 위치/방향을 전달</summary>
    public void TakeDamage(float damage, Vector3 impactPoint, Vector3 attackDirection)
    {
        if (isDead || damage <= 0f)
            return;

        ApplyHealthResult(currentHealth - damage, impactPoint, attackDirection);
    }

    /// <summary>서버가 계산한 절대 체력을 적용한다. 서버 판정 응답을 받은 뒤 호출한다.</summary>
    public void ApplyServerHealth(float authoritativeHealth, Vector3 impactPoint, Vector3 attackDirection)
    {
        if (isDead || authoritativeHealth >= currentHealth)
            return;

        ApplyHealthResult(authoritativeHealth, impactPoint, attackDirection);
    }

    private void ApplyHealthResult(float newHealth, Vector3 impactPoint, Vector3 attackDirection)
    {
        if (isDead)
            return;

        SpawnHitEffect(impactPoint, attackDirection);

        currentHealth = Mathf.Clamp(newHealth, 0f, maximumHealth);
        if (NPCStatusHUD.Instance != null)
            NPCStatusHUD.Instance.UpdateHealthBar(this);

        if (currentHealth <= 0f)
        {
            isDead = true;
            NPCGameStats.RegisterKill();

            YBotNPC npc = GetComponent<YBotNPC>();
            YBotNPCMovement movement = GetComponent<YBotNPCMovement>();
            if (movement != null)
                movement.enabled = false;

            CharacterController characterController = GetComponent<CharacterController>();
            if (characterController != null)
                characterController.enabled = false;

            if (npc != null && npc.PlayDeathAnimation())
                StartCoroutine(DestroyAfterDeathAnimation(npc));
            else
                Destroy(gameObject);

            return;
        }

        YBotCombat combat = GetComponent<YBotCombat>();
        if (combat != null)
            combat.ReceiveHit();
    }

    private IEnumerator DestroyAfterDeathAnimation(YBotNPC npc)
    {
        yield return npc.WaitForDeathAnimation();
        Destroy(gameObject);
    }

    private void SpawnHitEffect(Vector3 position, Vector3 attackDirection)
    {
        if (hitEffectPrefab == null)
            return;

        Quaternion effectRotation = hitEffectPrefab.transform.rotation;
        Vector3 flatDirection = attackDirection;
        flatDirection.y = 0f;
        if (alignHitEffectToAttack && flatDirection.sqrMagnitude > 0.0001f)
            effectRotation = Quaternion.LookRotation(flatDirection.normalized, Vector3.up) * effectRotation;

        GameObject effect = Instantiate(hitEffectPrefab, position, effectRotation);
        effect.transform.localScale *= hitEffectScale;

        ParticleSystem[] particleSystems = effect.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particleSystems.Length; i++)
        {
            ParticleSystem.MainModule main = particleSystems[i].main;
            if (!main.playOnAwake)
                particleSystems[i].Play(true);
        }

        Destroy(effect, hitEffectLifetime);
    }
}
