using System;
using System.Collections.Concurrent;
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

    [Header("Server Result")]
    [SerializeField] private float serverHealth;
    [SerializeField] private HealthChangedEvent onServerHealthChanged = new HealthChangedEvent();

    private readonly ConcurrentQueue<string> outgoing = new ConcurrentQueue<string>();
    private readonly ConcurrentQueue<string> incoming = new ConcurrentQueue<string>();
    private readonly System.Collections.Generic.Dictionary<int, Action<NpcAttackResponse>> npcAttackCallbacks =
        new System.Collections.Generic.Dictionary<int, Action<NpcAttackResponse>>();
    private readonly System.Collections.Generic.Dictionary<int, Action<PlayerHitResponse>> playerHitCallbacks =
        new System.Collections.Generic.Dictionary<int, Action<PlayerHitResponse>>();
    private CancellationTokenSource cancellation;
    private TcpClient tcpClient;
    private int nextRequestId;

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
        if (sendPunchOnK && Input.GetKeyDown(KeyCode.K))
            SendAttack(AttackType.Punch);

        while (incoming.TryDequeue(out string line))
        {
            if (line.StartsWith("STATUS:", StringComparison.Ordinal))
            {
                Debug.Log($"B0XServerClient: {line.Substring(7).Trim()}", this);
                continue;
            }

            AttackResponse response = JsonUtility.FromJson<AttackResponse>(line);
            if (response == null)
            {
                Debug.LogWarning($"B0XServerClient: 서버 응답을 읽지 못했습니다: {line}", this);
                continue;
            }

            Debug.Log($"서버 판정: accepted={response.Accepted}, result={response.Message}", this);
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
                    Npcs = response.Npcs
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
        outgoing.Enqueue($"{{\"attack\":\"{attack}\"}}");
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

        outgoing.Enqueue(JsonUtility.ToJson(new NpcAttackRequest
        {
            Attack = attack,
            ComboStep = comboStep,
            RequestId = requestId,
            HitRadius = hitRadius,
            HitPoint = new NetworkPoint { X = hitPoint.x, Y = hitPoint.y, Z = hitPoint.z },
            Targets = targets
        }));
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

        outgoing.Enqueue(JsonUtility.ToJson(new PlayerHitRequestData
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
        }));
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
                incoming.Enqueue($"STATUS: Connected to {host}:{port}");

                while (!token.IsCancellationRequested)
                {
                    if (!outgoing.TryDequeue(out string request))
                    {
                        Thread.Sleep(10);
                        continue;
                    }

                    writer.WriteLine(request);
                    string line = reader.ReadLine();
                    if (line == null)
                        throw new IOException("Server closed the connection.");
                    incoming.Enqueue(line);
                }
            }
        }
        catch (Exception exception)
        {
            if (!token.IsCancellationRequested)
                incoming.Enqueue($"STATUS: Connection error: {exception.Message}");
        }
        finally
        {
            client.Close();
        }
    }

    private void OnDisable()
    {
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
