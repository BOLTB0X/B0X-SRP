using System;
using UnityEngine;

/// <summary>플레이 중 생성된 NPC 수와 처치 수를 보관한다.</summary>
public static class NPCGameStats
{
    public static int TotalNPCs { get; private set; }
    public static int Kills { get; private set; }
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForPlayMode()
    {
        TotalNPCs = 0;
        Kills = 0;
        Changed = null;
    }

    public static void RegisterSpawn()
    {
        TotalNPCs++;
        Changed?.Invoke();
    }

    public static void RegisterKill()
    {
        Kills++;
        Changed?.Invoke();
    }
}
