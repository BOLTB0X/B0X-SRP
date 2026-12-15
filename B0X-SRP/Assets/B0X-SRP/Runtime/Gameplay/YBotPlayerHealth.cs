using UnityEngine;

/// <summary>플레이어 YBot의 체력 데이터를 제공한다.</summary>
public class YBotPlayerHealth : MonoBehaviour
{
    [SerializeField, Min(1f)] private float maximumHealth = 100f;
    public float MaximumHealth => maximumHealth;
    public float CurrentHealth { get; private set; }
    public float HealthRatio => maximumHealth > 0f ? CurrentHealth / maximumHealth : 0f;

    private void Awake() => CurrentHealth = maximumHealth;

    public void TakeDamage(float damage)
    {
        if (damage <= 0f || CurrentHealth <= 0f) return;
        CurrentHealth = Mathf.Max(0f, CurrentHealth - damage);
        NPCStatusHUD.Instance?.UpdatePlayerHealth(this);
    }

    /// <summary>서버가 계산한 플레이어 체력을 반영한다.</summary>
    public void ApplyServerHealth(float authoritativeHealth)
    {
        CurrentHealth = Mathf.Clamp(authoritativeHealth, 0f, maximumHealth);
        NPCStatusHUD.Instance?.UpdatePlayerHealth(this);
    }
}
