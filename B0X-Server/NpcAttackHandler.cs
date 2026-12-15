internal static class NpcAttackHandler
{
    private const double CooldownSeconds = 0.12;

    public static AttackResponse Handle(
        AttackRequest request,
        ClientSession session,
        float damage,
        DateTimeOffset now)
    {
        PlayerHitRequest? hit = request.PlayerHit;
        if (hit is null ||
            (!string.Equals(request.Attack, "NpcPunch", StringComparison.OrdinalIgnoreCase) &&
             !string.Equals(request.Attack, "NpcKick", StringComparison.OrdinalIgnoreCase)) ||
            !IsValid(hit))
        {
            return new AttackResponse(false, "Invalid player hit request",
                session.PlayerHealth ?? ClientSession.InitialHealth, request.RequestId ?? 0);
        }

        string cooldownKey = $"{request.Attack}:{hit.AttackerId}";
        if (session.IsOnCooldown(cooldownKey, now, CooldownSeconds))
        {
            return new AttackResponse(false, "Cooldown",
                session.PlayerHealth ?? ClientSession.InitialHealth, request.RequestId ?? 0);
        }

        session.MarkAttack(cooldownKey, now);
        session.PlayerHealth ??= Math.Clamp(hit.PlayerMaximumHealth, 1f, 10000f);
        bool didHit = session.PlayerHealth > 0f && IsPlayerHit(hit);
        if (didHit)
            session.PlayerHealth = Math.Max(0f, session.PlayerHealth.Value - damage);

        return new AttackResponse(true, didHit ? "PlayerHit" : "Miss",
            session.PlayerHealth.Value, request.RequestId ?? 0, PlayerHit: didHit);
    }

    private static bool IsValid(PlayerHitRequest hit)
    {
        return !string.IsNullOrWhiteSpace(hit.AttackerId) &&
               hit.AttackerPosition is not null && hit.AttackerForward is not null &&
               hit.AttackOrigin is not null && hit.PlayerPosition is not null && hit.PlayerCenter is not null &&
               IsFinite(hit.AttackerPosition) && IsFinite(hit.AttackerForward) &&
               IsFinite(hit.AttackOrigin) && IsFinite(hit.PlayerPosition) && IsFinite(hit.PlayerCenter) &&
               hit.TargetPoints is { Length: <= 64 } &&
               hit.TargetPoints.All(point => point is not null && IsFinite(point)) &&
               hit.HitReach is > 0f and <= 10f &&
               hit.AttackRange is >= 0f and <= 10f &&
               hit.AttackRadius is > 0f and <= 2f &&
               hit.PlayerHitRadius is > 0f and <= 2f &&
               hit.PlayerMaximumHealth is >= 1f and <= 10000f;
    }

    private static bool IsPlayerHit(PlayerHitRequest hit)
    {
        float dx = hit.PlayerPosition.X - hit.AttackerPosition.X;
        float dz = hit.PlayerPosition.Z - hit.AttackerPosition.Z;
        float distance = MathF.Sqrt(dx * dx + dz * dz);
        if (distance > hit.HitReach || distance <= 0.0001f)
            return false;

        float forwardLength = MathF.Sqrt(hit.AttackerForward.X * hit.AttackerForward.X +
                                         hit.AttackerForward.Z * hit.AttackerForward.Z);
        if (forwardLength <= 0.0001f)
            return false;

        float dot = (hit.AttackerForward.X * dx + hit.AttackerForward.Z * dz) /
                    (forwardLength * distance);
        if (dot < 0.15f)
            return false;

        float ox = hit.PlayerCenter.X - hit.AttackOrigin.X;
        float oy = hit.PlayerCenter.Y - hit.AttackOrigin.Y;
        float oz = hit.PlayerCenter.Z - hit.AttackOrigin.Z;
        float contactDistance = hit.PlayerHitRadius + hit.AttackRadius;
        bool limbCloseEnough = ox * ox + oy * oy + oz * oz <= contactDistance * contactDistance;
        if (!limbCloseEnough && distance > hit.AttackRange)
            return false;

        float targetRadiusSquared = hit.PlayerHitRadius * hit.PlayerHitRadius;
        return hit.TargetPoints.Any(point =>
        {
            float px = point.X - hit.PlayerCenter.X;
            float py = point.Y - hit.PlayerCenter.Y;
            float pz = point.Z - hit.PlayerCenter.Z;
            return px * px + py * py + pz * pz <= targetRadiusSquared;
        });
    }

    private static bool IsFinite(Point3 point) =>
        float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z);
}
