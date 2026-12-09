using UnityEngine;

/// <summary>NPC 체력과 피해 처리를 제공한다.</summary>
[RequireComponent(typeof(YBotNPC))]
public class YBotNPCHealth : MonoBehaviour
{
    [SerializeField, Min(1f)] private float maximumHealth = 100f;
    [SerializeField, Min(0.5f)] private float healthBarHeight = 2.25f;

    private float currentHealth;
    private bool isDead;

    public float CurrentHealth => currentHealth;
    public float MaximumHealth => maximumHealth;
    public float HealthRatio => maximumHealth > 0f ? currentHealth / maximumHealth : 0f;
    public float HealthBarHeight => healthBarHeight;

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

    /// <summary>공격 코드에서 호출해 NPC에 피해를 준다.</summary>
    public void TakeDamage(float damage)
    {
        if (isDead || damage <= 0f)
            return;

        currentHealth = Mathf.Max(0f, currentHealth - damage);
        if (NPCStatusHUD.Instance != null)
            NPCStatusHUD.Instance.UpdateHealthBar(this);

        if (currentHealth <= 0f)
        {
            isDead = true;
            NPCGameStats.RegisterKill();
            Destroy(gameObject);
        }
    }
}
