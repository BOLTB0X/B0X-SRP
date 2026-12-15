internal sealed class ClientSession
{
    public const float InitialHealth = 100f;

    private readonly Dictionary<string, DateTimeOffset> lastAttackAtByKey = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, float> NpcHealth { get; } = new(StringComparer.Ordinal);
    public float LegacyHealth { get; set; } = InitialHealth;
    public float? PlayerHealth { get; set; }

    public bool IsOnCooldown(string key, DateTimeOffset now, double cooldownSeconds)
    {
        return lastAttackAtByKey.TryGetValue(key, out DateTimeOffset previous) &&
               (now - previous).TotalSeconds < cooldownSeconds;
    }

    public void MarkAttack(string key, DateTimeOffset now)
    {
        lastAttackAtByKey[key] = now;
    }
}
