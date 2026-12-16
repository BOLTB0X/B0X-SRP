using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

const int port = 5050;
var damageByAttack = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
{
    ["Punch"] = 5f,
    ["Kick"] = 8f,
    ["HurricaneKick"] = 10f,
    ["NpcPunch"] = 8f,
    ["NpcKick"] = 12f,
};

var listener = new TcpListener(IPAddress.Loopback, port);
listener.Start();
Console.WriteLine($"B0X-Server listening on 127.0.0.1:{port}");
Console.WriteLine("Player punch/kick and NPC attack requests include client-side transform snapshots.");
Console.WriteLine("Press Ctrl+C to stop.");

using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    shutdown.Cancel();
    listener.Stop();
};

try
{
    while (!shutdown.IsCancellationRequested)
    {
        TcpClient client;
        try
        {
            client = await listener.AcceptTcpClientAsync(shutdown.Token);
        }
        catch (OperationCanceledException)
        {
            break;
        }
        catch (SocketException) when (shutdown.IsCancellationRequested)
        {
            break;
        }

        _ = HandleClientAsync(client, damageByAttack, shutdown.Token);
    }
}
finally
{
    listener.Stop();
}

static async Task HandleClientAsync(
    TcpClient client,
    IReadOnlyDictionary<string, float> damageByAttack,
    CancellationToken cancellationToken)
{
    using (client)
    using (var stream = client.GetStream())
    using (var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true))
    using (var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true })
    {
        var session = new ClientSession();

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                string? line = await reader.ReadLineAsync(cancellationToken);
                if (line is null)
                    break;

                if (line.Length > 65536)
                {
                    await WriteResponseAsync(writer,
                        new AttackResponse(false, "Request too large", session.LegacyHealth));
                    break;
                }

                AttackResponse response;
                Stopwatch processingTimer = Stopwatch.StartNew();
                try
                {
                    AttackRequest? request = JsonSerializer.Deserialize<AttackRequest>(line,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    response = HandleRequest(request, session, damageByAttack);
                }
                catch (JsonException)
                {
                    response = new AttackResponse(false, "Invalid JSON", session.LegacyHealth);
                }
                processingTimer.Stop();
                double processingMicroseconds =
                    processingTimer.ElapsedTicks * 1_000_000d / Stopwatch.Frequency;
                response = response with { ServerProcessingMicroseconds = processingMicroseconds };

                await WriteResponseAsync(writer, response);
                Console.WriteLine(
                    $"[B0X-SERVER-LATENCY] request={response.RequestId}, " +
                    $"processing={processingMicroseconds:F1}µs ({processingMicroseconds / 1000d:F3}ms)");
                string result = response.Npcs is { Length: > 0 }
                    ? string.Join(", ", response.Npcs.Select(npc => $"NPC {npc.TargetId} HP={npc.Health:0}"))
                    : $"health={response.Health:0}";
                Console.WriteLine($"{client.Client.RemoteEndPoint}: {response.Message}; {result}");
            }
        }
        catch (IOException)
        {
            // A client can disconnect at any time; release its connection cleanly.
        }
        catch (OperationCanceledException)
        {
            // The server is shutting down.
        }
    }
}

static AttackResponse HandleRequest(
    AttackRequest? request,
    ClientSession session,
    IReadOnlyDictionary<string, float> damageByAttack)
{
    if (request?.Attack is null || !damageByAttack.TryGetValue(request.Attack, out float damage))
        return new AttackResponse(false, "Unknown attack", session.LegacyHealth);

    DateTimeOffset now = DateTimeOffset.UtcNow;
    if (request.PlayerHit is not null)
        return NpcAttackHandler.Handle(request, session, damage, now);

    if (request.HitPoint is not null && request.Targets is not null)
        return PlayerAttackHandler.Handle(request, session, damage, now);

    const double legacyCooldownSeconds = 0.12;
    if (session.IsOnCooldown(request.Attack, now, legacyCooldownSeconds))
        return new AttackResponse(false, "Cooldown", session.LegacyHealth, request.RequestId ?? 0);

    session.MarkAttack(request.Attack, now);
    session.LegacyHealth = Math.Max(0f, session.LegacyHealth - damage);
    return new AttackResponse(true, "Hit", session.LegacyHealth, request.RequestId ?? 0);
}

static async Task WriteResponseAsync(StreamWriter writer, AttackResponse response) =>
    await writer.WriteLineAsync(JsonSerializer.Serialize(response));
