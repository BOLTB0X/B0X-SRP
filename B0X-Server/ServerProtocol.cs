internal sealed record AttackRequest(
    string? Attack,
    int? ComboStep,
    int? RequestId,
    float? HitRadius,
    Point3? HitPoint,
    TargetSnapshot[]? Targets,
    PlayerHitRequest? PlayerHit);

internal sealed record Point3(float X, float Y, float Z);

internal sealed record TargetSnapshot(string TargetId, float X, float Y, float Z, float MaximumHealth);

internal sealed record NpcHealthResult(string TargetId, bool Hit, float Health, Point3 ImpactPoint);

internal sealed record PlayerHitRequest(
    string AttackerId,
    Point3 AttackerPosition,
    Point3 AttackerForward,
    Point3 AttackOrigin,
    Point3 PlayerPosition,
    Point3 PlayerCenter,
    float HitReach,
    float AttackRange,
    float AttackRadius,
    float PlayerHitRadius,
    float PlayerMaximumHealth,
    Point3[] TargetPoints);

internal sealed record AttackResponse(
    bool Accepted,
    string Message,
    float Health,
    int RequestId = 0,
    NpcHealthResult[]? Npcs = null,
    bool PlayerHit = false,
    double ServerProcessingMicroseconds = 0d);
