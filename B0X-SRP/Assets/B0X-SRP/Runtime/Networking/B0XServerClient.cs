using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// B0X-Server TCP 학습용 클라이언트. 서버 응답의 체력을 Unity 메인 스레드로 전달
/// K 키는 연결 확인용 펀치 요청을 보냄
/// </summary>
public class B0XServerClient : MonoBehaviour
{
    public enum AttackType
    {
        Punch,
        Kick,
        HurricaneKick
    }

    [Serializable]
    public class HealthChangedEvent : UnityEvent<float> { }

    [Serializable]
    private class AttackResponse
    {
        public bool Accepted;
        public string Message;
        public float Health;
        public int RequestId;
        public NpcHealthResult[] Npcs;
        public bool PlayerHit;
        public double ServerProcessingMicroseconds;
    }

    [Serializable]
    private class NpcAttackRequest
    {
        public string Attack;
        public int ComboStep;
        public int RequestId;
        public float HitRadius;
        public NetworkPoint HitPoint;
        public NpcTargetSnapshot[] Targets;
    }

    [Serializable]
    private class PlayerHitRequestData
    {
        public string Attack;
        public int RequestId;
        public PlayerHitRequestPayload PlayerHit;
    }

    [Serializable]
    private class PlayerHitRequestPayload
    {
        public string AttackerId;
        public NetworkPoint AttackerPosition;
        public NetworkPoint AttackerForward;
        public NetworkPoint AttackOrigin;
        public NetworkPoint PlayerPosition;
        public NetworkPoint PlayerCenter;
        public float HitReach;
        public float AttackRange;
        public float AttackRadius;
        public float PlayerHitRadius;
        public float PlayerMaximumHealth;
        public NetworkPoint[] TargetPoints;
    }

    [Serializable]
    public class NetworkPoint
    {
        public float X;
        public float Y;
        public float Z;
    }

    [Serializable]
    public class NpcTargetSnapshot
    {
        public string TargetId;
        public float X;
        public float Y;
        public float Z;
        public float MaximumHealth;
    }

    [Serializable]
    public class NpcHealthResult
    {
        public string TargetId;
        public bool Hit;
        public float Health;
        public NetworkPoint ImpactPoint;
    }

    [Serializable]
    public class NpcAttackResponse
    {
        public bool Accepted;
        public string Message;
        public int RequestId;
        public NpcHealthResult[] Npcs;
        public int RequestSizeBytes;
        public int TargetCount;
        public double RoundTripMs;
        public double ServerProcessingMicroseconds;
    }

    [Serializable]
    public class PlayerHitResponse
    {
        public bool Accepted;
        public bool PlayerHit;
        public string Message;
        public int RequestId;
        public float Health;
    }

    [Header("Server")]
    [SerializeField] private string host = "127.0.0.1";
    [SerializeField, Min(1)] private int port = 5050;
    [SerializeField] private bool sendPunchOnK = true;

    [Header("Request Benchmark")]
    [SerializeField] private bool runBenchmarkOnB = true;
    [SerializeField] private int[] benchmarkTargetCounts = { 1, 10, 50, 100 };
    [SerializeField, Range(20, 30)] private int benchmarkSamplesPerCount = 25;
    [SerializeField, Min(0.13f)] private float benchmarkIntervalSeconds = 0.15f;

    [Header("Server Result")]
    [SerializeField] private float serverHealth;
    [SerializeField] private HealthChangedEvent onServerHealthChanged = new HealthChangedEvent();

    private sealed class OutgoingRequest
    {
        public string Payload;
        public string Attack;
        public int RequestId;
        public int SizeBytes;
        public int TargetCount;
    }

    private sealed class IncomingMessage
    {
        public string Payload;
        public string Attack;
        public string Status;
        public int RequestId;
        public int RequestSizeBytes;
        public int TargetCount;
        public double RoundTripMs;
    }

    private sealed class BenchmarkSummary
    {
        public int TargetCount;
        public readonly List<double> RequestSizes = new List<double>();
        public readonly List<double> RoundTripTimes = new List<double>();
        public readonly List<double> ServerProcessingTimes = new List<double>();
    }

    private readonly ConcurrentQueue<OutgoingRequest> outgoing = new ConcurrentQueue<OutgoingRequest>();
    private readonly ConcurrentQueue<IncomingMessage> incoming = new ConcurrentQueue<IncomingMessage>();
    private readonly System.Collections.Generic.Dictionary<int, Action<NpcAttackResponse>> npcAttackCallbacks =
        new System.Collections.Generic.Dictionary<int, Action<NpcAttackResponse>>();
    private readonly System.Collections.Generic.Dictionary<int, Action<PlayerHitResponse>> playerHitCallbacks =
        new System.Collections.Generic.Dictionary<int, Action<PlayerHitResponse>>();
    private CancellationTokenSource cancellation;
    private TcpClient tcpClient;
    private int nextRequestId;
    private bool benchmarkRunning;

    public float ServerHealth => serverHealth;
    public HealthChangedEvent OnServerHealthChanged => onServerHealthChanged;

    private void OnEnable()
    {
        cancellation = new CancellationTokenSource();
        tcpClient = new TcpClient();
        TcpClient clientForWorker = tcpClient;
        CancellationToken token = cancellation.Token;
        Task.Run(() => RunClient(clientForWorker, token));
    }

    private void Update()
    {
        if (!benchmarkRunning && sendPunchOnK && Input.GetKeyDown(KeyCode.K))
            SendAttack(AttackType.Punch);
        if (runBenchmarkOnB && Input.GetKeyDown(KeyCode.B))
            StartBenchmark();

        while (incoming.TryDequeue(out IncomingMessage message))
        {
            if (!string.IsNullOrEmpty(message.Status))
            {
                Debug.Log($"B0XServerClient: {message.Status}", this);
                continue;
            }

            AttackResponse response = JsonUtility.FromJson<AttackResponse>(message.Payload);
            if (response == null)
            {
                Debug.LogWarning($"B0XServerClient: 서버 응답을 읽지 못했습니다: {message.Payload}", this);
                continue;
            }

            double serverProcessingMs = response.ServerProcessingMicroseconds / 1000d;
            double remainingRoundTripMs = message.RoundTripMs - serverProcessingMs;
            Debug.Log(
                $"[B0X-NET] attack={message.Attack}, request={message.RequestId}, targets={message.TargetCount}, " +
                $"size={message.RequestSizeBytes}B, RTT={message.RoundTripMs:F3}ms, " +
                $"server={serverProcessingMs:F3}ms ({response.ServerProcessingMicroseconds:F1}µs), " +
                $"remaining={remainingRoundTripMs:F3}ms (transport + client/server I/O), " +
                $"accepted={response.Accepted}, result={response.Message}", this);
            if (response.Npcs == null && response.RequestId == 0)
            {
                serverHealth = response.Health;
                onServerHealthChanged.Invoke(serverHealth);
            }
            if (response.RequestId != 0 && npcAttackCallbacks.TryGetValue(response.RequestId, out Action<NpcAttackResponse> callback))
            {
                npcAttackCallbacks.Remove(response.RequestId);
                callback?.Invoke(new NpcAttackResponse
                {
                    Accepted = response.Accepted,
                    Message = response.Message,
                    RequestId = response.RequestId,
                    Npcs = response.Npcs,
                    RequestSizeBytes = message.RequestSizeBytes,
                    TargetCount = message.TargetCount,
                    RoundTripMs = message.RoundTripMs,
                    ServerProcessingMicroseconds = response.ServerProcessingMicroseconds
                });
            }
            if (response.RequestId != 0 && playerHitCallbacks.TryGetValue(response.RequestId, out Action<PlayerHitResponse> playerCallback))
            {
                playerHitCallbacks.Remove(response.RequestId);
                playerCallback?.Invoke(new PlayerHitResponse
                {
                    Accepted = response.Accepted,
                    PlayerHit = response.PlayerHit,
                    Message = response.Message,
                    RequestId = response.RequestId,
                    Health = response.Health
                });
            }
        }
    }

    /// <summary>
    /// 서버에 공격 요청을 큐에 넣음, 피해량은 전송하지 않음
    /// </summary>
    public void SendAttack(AttackType attack)
    {
        EnqueueRequest($"{{\"attack\":\"{attack}\"}}", attack.ToString(), 0, 0);
    }

    /// <summary>
    /// 클라이언트가 수집한 NPC 콜라이더 표면점으로 서버에 공격 판정을 요청
    /// </summary>
    public void RequestNpcHit(
        string attack,
        int comboStep,
        Vector3 hitPoint,
        float hitRadius,
        NpcTargetSnapshot[] targets,
        Action<NpcAttackResponse> onComplete)
    {
        int requestId = ++nextRequestId;
        if (onComplete != null)
            npcAttackCallbacks[requestId] = onComplete;

        string payload = JsonUtility.ToJson(new NpcAttackRequest
        {
            Attack = attack,
            ComboStep = comboStep,
            RequestId = requestId,
            HitRadius = hitRadius,
            HitPoint = new NetworkPoint { X = hitPoint.x, Y = hitPoint.y, Z = hitPoint.z },
            Targets = targets
        });
        EnqueueRequest(payload, attack, requestId, targets != null ? targets.Length : 0);
    }

    /// <summary>
    /// NPC가 보고한 공격 위치 스냅샷을 서버에 보내 플레이어 피격 여부를 요청
    /// </summary>
    public void RequestPlayerHit(
        string attack,
        string attackerId,
        Vector3 attackerPosition,
        Vector3 attackerForward,
        Vector3 attackOrigin,
        Vector3 playerPosition,
        Vector3 playerCenter,
        float hitReach,
        float attackRange,
        float attackRadius,
        float playerHitRadius,
        float playerMaximumHealth,
        Vector3[] targetPoints,
        Action<PlayerHitResponse> onComplete)
    {
        int requestId = ++nextRequestId;
        if (onComplete != null)
            playerHitCallbacks[requestId] = onComplete;

        string payload = JsonUtility.ToJson(new PlayerHitRequestData
        {
            Attack = attack,
            RequestId = requestId,
            PlayerHit = new PlayerHitRequestPayload
            {
                AttackerId = attackerId,
                AttackerPosition = ToPoint(attackerPosition),
                AttackerForward = ToPoint(attackerForward),
                AttackOrigin = ToPoint(attackOrigin),
                PlayerPosition = ToPoint(playerPosition),
                PlayerCenter = ToPoint(playerCenter),
                HitReach = hitReach,
                AttackRange = attackRange,
                AttackRadius = attackRadius,
                PlayerHitRadius = playerHitRadius,
                PlayerMaximumHealth = playerMaximumHealth,
                TargetPoints = ToPoints(targetPoints)
            }
        });
        EnqueueRequest(payload, attack, requestId, targetPoints != null ? targetPoints.Length : 0);
    }

    private void EnqueueRequest(string payload, string attack, int requestId, int targetCount)
    {
        outgoing.Enqueue(new OutgoingRequest
        {
            Payload = payload,
            Attack = attack,
            RequestId = requestId,
            SizeBytes = Encoding.UTF8.GetByteCount(payload),
            TargetCount = targetCount
        });
    }

    private void StartBenchmark()
    {
        if (benchmarkRunning)
            return;

        StartCoroutine(RunRequestSizeBenchmark());
    }

    private IEnumerator RunRequestSizeBenchmark()
    {
        benchmarkRunning = true;
        int sampleCount = Mathf.Clamp(benchmarkSamplesPerCount, 20, 30);
        float interval = Mathf.Max(0.13f, benchmarkIntervalSeconds);
        int[] targetCounts = benchmarkTargetCounts != null && benchmarkTargetCounts.Length > 0
            ? benchmarkTargetCounts
            : new[] { 1, 10, 50, 100 };
        var summaries = new List<BenchmarkSummary>(targetCounts.Length);

        Debug.Log($"B0X benchmark started: samples={sampleCount}, interval={interval:F2}s", this);
        foreach (int requestedCount in targetCounts)
        {
            int targetCount = Mathf.Clamp(requestedCount, 1, 512);
            var summary = new BenchmarkSummary { TargetCount = targetCount };
            summaries.Add(summary);

            for (int sample = 0; sample < sampleCount; sample++)
            {
                yield return new WaitForSecondsRealtime(interval);
                var targets = new NpcTargetSnapshot[targetCount];
                for (int i = 0; i < targets.Length; i++)
                {
                    targets[i] = new NpcTargetSnapshot
                    {
                        TargetId = $"bench{i:D8}",
                        X = 1000f + i * 2f,
                        Y = 0f,
                        Z = 0f,
                        MaximumHealth = 100f
                    };
                }

                bool completed = false;
                NpcAttackResponse response = null;
                RequestNpcHit("Punch", 1, Vector3.zero, 0.2f, targets, result =>
                {
                    response = result;
                    completed = true;
                });

                float timeout = 5f;
                while (!completed && timeout > 0f)
                {
                    timeout -= Time.unscaledDeltaTime;
                    yield return null;
                }

                if (response != null && response.Accepted)
                {
                    summary.RequestSizes.Add(response.RequestSizeBytes);
                    summary.RoundTripTimes.Add(response.RoundTripMs);
                    summary.ServerProcessingTimes.Add(response.ServerProcessingMicroseconds);
                }
                else
                {
                    Debug.LogWarning(
                        $"B0X benchmark sample failed: targets={targetCount}, sample={sample + 1}, " +
                        $"result={response?.Message ?? (completed ? "No response" : "Timed out")}", this);
                }

            }
        }

        double baselineSize = 0d;
        foreach (BenchmarkSummary summary in summaries)
        {
            if (summary.TargetCount == 1 && summary.RequestSizes.Count > 0)
            {
                baselineSize = Median(summary.RequestSizes);
                break;
            }
        }

        foreach (BenchmarkSummary summary in summaries)
        {
            double medianSize = Median(summary.RequestSizes);
            double bytesPerTarget = summary.TargetCount > 1
                ? (medianSize - baselineSize) / (summary.TargetCount - 1)
                : 0d;
            Debug.Log(
                $"B0X benchmark: targets={summary.TargetCount}, samples={summary.RequestSizes.Count}, " +
                $"size median/max={medianSize:F0}/{Maximum(summary.RequestSizes):F0}B, " +
                $"bytesPerTarget={bytesPerTarget:F2}B, " +
                $"roundTrip median/max={Median(summary.RoundTripTimes):F3}/{Maximum(summary.RoundTripTimes):F3}ms, " +
                $"server median/max={Median(summary.ServerProcessingTimes):F1}/{Maximum(summary.ServerProcessingTimes):F1}µs",
                this);
        }

        benchmarkRunning = false;
        Debug.Log("B0X benchmark finished.", this);
    }

    private static double Median(List<double> values)
    {
        if (values == null || values.Count == 0)
            return 0d;

        var sorted = new List<double>(values);
        sorted.Sort();
        int middle = sorted.Count / 2;
        return sorted.Count % 2 == 0
            ? (sorted[middle - 1] + sorted[middle]) * 0.5d
            : sorted[middle];
    }

    private static double Maximum(List<double> values)
    {
        if (values == null || values.Count == 0)
            return 0d;

        double maximum = values[0];
        for (int i = 1; i < values.Count; i++)
            maximum = Math.Max(maximum, values[i]);
        return maximum;
    }

    private static NetworkPoint ToPoint(Vector3 value) => new NetworkPoint { X = value.x, Y = value.y, Z = value.z };

    private static NetworkPoint[] ToPoints(Vector3[] values)
    {
        var points = new NetworkPoint[values != null ? values.Length : 0];
        for (int i = 0; i < points.Length; i++)
            points[i] = ToPoint(values[i]);
        return points;
    }

    private void RunClient(TcpClient client, CancellationToken token)
    {
        try
        {
            client.Connect(host, port);
            using (NetworkStream stream = client.GetStream())
            using (var reader = new StreamReader(stream, Encoding.UTF8, false, 1024, true))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, true) { AutoFlush = true })
            {
                incoming.Enqueue(new IncomingMessage { Status = $"Connected to {host}:{port}" });

                while (!token.IsCancellationRequested)
                {
                    if (!outgoing.TryDequeue(out OutgoingRequest request))
                    {
                        Thread.Sleep(10);
                        continue;
                    }

                    System.Diagnostics.Stopwatch roundTripTimer = System.Diagnostics.Stopwatch.StartNew();
                    writer.WriteLine(request.Payload);
                    string line = reader.ReadLine();
                    if (line == null)
                        throw new IOException("Server closed the connection.");
                    roundTripTimer.Stop();
                    incoming.Enqueue(new IncomingMessage
                    {
                        Payload = line,
                        Attack = request.Attack,
                        RequestId = request.RequestId,
                        RequestSizeBytes = request.SizeBytes,
                        TargetCount = request.TargetCount,
                        RoundTripMs = roundTripTimer.Elapsed.TotalMilliseconds
                    });
                }
            }
        }
        catch (Exception exception)
        {
            if (!token.IsCancellationRequested)
                incoming.Enqueue(new IncomingMessage { Status = $"Connection error: {exception.Message}" });
        }
        finally
        {
            client.Close();
        }
    }

    private void OnDisable()
    {
        benchmarkRunning = false;
        if (cancellation != null)
        {
            cancellation.Cancel();
            cancellation.Dispose();
            cancellation = null;
        }

        if (tcpClient != null)
        {
            tcpClient.Close();
            tcpClient = null;
        }
    }
}
