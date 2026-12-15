internal static class PlayerAttackHandler
{
    private const double CooldownSeconds = 0.12;

    public static AttackResponse Handle(
        AttackRequest request,
        ClientSession session,
        float damage,
        DateTimeOffset now)
    {
        bool isPunch = string.Equals(request.Attack, "Punch", StringComparison.OrdinalIgnoreCase);
        bool isSupportedAttack = isPunch ||
                                 string.Equals(request.Attack, "Kick", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(request.Attack, "HurricaneKick", StringComparison.OrdinalIgnoreCase);
        bool validComboStep = isPunch
            ? request.ComboStep is >= 1 and <= 4
            : request.ComboStep is 0 or null;

        string? invalidReason = null;
        if (!isSupportedAttack)
            invalidReason = "unsupported attack";
        else if (!validComboStep)
            invalidReason = "invalid combo step";
        else if (request.HitRadius is null or <= 0 or > 1f)
            invalidReason = "invalid hit radius";
        else if (request.HitPoint is null)
            invalidReason = "missing hit point";
        else if (request.Targets is null)
            invalidReason = "missing targets";
        else if (request.Targets.Length > 512)
            invalidReason = "too many targets";
        else if (!IsFinite(request.HitPoint.X, request.HitPoint.Y, request.HitPoint.Z))
            invalidReason = "non-finite hit point";

        if (invalidReason is not null)
        {
            return new AttackResponse(false,
                $"Invalid player attack request: {invalidReason}",
                session.LegacyHealth,
                request.RequestId ?? 0);
        }

        Point3 hitPoint = request.HitPoint!;
        float hitRadius = request.HitRadius!.Value;
        TargetSnapshot[] targets = request.Targets!;

        string cooldownKey = request.Attack ?? "Attack";
        if (session.IsOnCooldown(cooldownKey, now, CooldownSeconds))
            return new AttackResponse(false, "Cooldown", session.LegacyHealth, request.RequestId ?? 0);

        session.MarkAttack(cooldownKey, now);
        var hitPointsByNpc = new Dictionary<string, TargetSnapshot>(StringComparer.Ordinal);
        foreach (TargetSnapshot target in targets)
        {
            if (target is null || string.IsNullOrWhiteSpace(target.TargetId) ||
                !IsFinite(target.X, target.Y, target.Z) ||
                !float.IsFinite(target.MaximumHealth) || target.MaximumHealth <= 0f)
                continue;

            double dx = target.X - hitPoint.X;
            double dy = target.Y - hitPoint.Y;
            double dz = target.Z - hitPoint.Z;
            double reach = hitRadius;
            if (dx * dx + dy * dy + dz * dz <= reach * reach)
                hitPointsByNpc.TryAdd(target.TargetId, target);
        }

        var results = new List<NpcHealthResult>();
        foreach ((string npcId, TargetSnapshot target) in hitPointsByNpc)
        {
            if (!session.NpcHealth.TryGetValue(npcId, out float health))
                health = Math.Clamp(target.MaximumHealth, 1f, 10000f);

            if (health <= 0f)
                continue;

            health = Math.Max(0f, health - damage);
            session.NpcHealth[npcId] = health;
            results.Add(new NpcHealthResult(npcId, true, health,
                new Point3(target.X, target.Y, target.Z)));
        }

        return new AttackResponse(true, results.Count > 0 ? "Hit" : "Miss",
            ClientSession.InitialHealth, request.RequestId ?? 0, results.ToArray());
    }

    private static bool IsFinite(float x, float y, float z) =>
        float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(z);
}
