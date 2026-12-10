using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 지정한 YBot NPC 프리팹을 정해진 수만큼 생성하고 색상을 고르게 섞어 띄움
/// </summary>
public class YBotNPCSpawner : MonoBehaviour
{
    [Header("NPC Prefabs")]
    [SerializeField] private YBotNPC idlePrefab;
    [SerializeField] private YBotNPC walkPrefab;
    [SerializeField] private YBotNPC runPrefab;

    [Header("NPC Counts")]
    [SerializeField, Min(0)] private int idleCount = 2;
    [SerializeField, Min(0)] private int walkCount = 4;
    [SerializeField, Min(0)] private int runCount = 4;

    [Header("Materials (balanced random order)")]
    [SerializeField] private Material blueMaterial;
    [SerializeField] private Material greenMaterial;
    [SerializeField] private Material redMaterial;

    [Header("Combat Effects")]
    [SerializeField] private GameObject hitEffectPrefab;

    [Header("NPC Animation Overrides")]
    [SerializeField] private bool overrideIdleDanceSetting = true;
    [SerializeField] private bool idleDanceEnabled;

    [Header("Spawn Layout")]
    [SerializeField, Min(1)] private int columns = 5;
    [SerializeField, Min(0.1f)] private float spacing = 5.5f;
    [SerializeField] private bool spawnOnStart = true;

    private readonly List<YBotNPC> spawnedNpcs = new List<YBotNPC>();

    private void Awake()
    {
        if (FindAnyObjectByType<NPCStatusHUD>() == null)
            gameObject.AddComponent<NPCStatusHUD>();
    }

    private void Start()
    {
        if (spawnOnStart)
            SpawnNPCs();
    }

    public void SpawnNPCs()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("YBotNPCSpawner: NPC 생성은 Play Mode에서만 가능합니다.", this);
            return;
        }

        RemoveDestroyedNPCs();
        if (spawnedNpcs.Count > 0)
        {
            Debug.LogWarning("YBotNPCSpawner: 이미 NPC를 생성", this);
            return;
        }

        if (idlePrefab == null || walkPrefab == null || runPrefab == null ||
            blueMaterial == null || greenMaterial == null || redMaterial == null)
        {
            Debug.LogError("YBotNPCSpawner: Idle/Walk/Run 프리팹과 세 머티리얼 연결 필요", this);
            return;
        }

        List<YBotNPC> prefabs = new List<YBotNPC>(idleCount + walkCount + runCount);
        AddCopies(prefabs, idlePrefab, idleCount);
        AddCopies(prefabs, walkPrefab, walkCount);
        AddCopies(prefabs, runPrefab, runCount);

        if (prefabs.Count == 0)
        {
            Debug.LogWarning("YBotNPCSpawner: 생성할 NPC 수가 0", this);
            return;
        }

        List<Material> materials = CreateBalancedMaterialList(prefabs.Count);
        Shuffle(prefabs);

        int rowCount = Mathf.CeilToInt((float)prefabs.Count / columns);
        for (int i = 0; i < prefabs.Count; i++)
        {
            int row = i / columns;
            int column = i % columns;
            Vector3 localOffset = new Vector3(
                (column - (columns - 1) * 0.5f) * spacing,
                0f,
                (row - (rowCount - 1) * 0.5f) * spacing);
            Vector3 worldPosition = transform.TransformPoint(localOffset);
            Quaternion randomYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            Quaternion spawnRotation = transform.rotation * randomYaw;

            YBotNPC npc = Instantiate(prefabs[i], worldPosition, spawnRotation, transform);
            spawnedNpcs.Add(npc);
            npc.name = $"{prefabs[i].name}_{i + 1:00}";
            if (overrideIdleDanceSetting)
                npc.SetIdleDanceEnabled(idleDanceEnabled);
            ApplyMaterial(npc, materials[i]);
            YBotNPCHealth health = npc.GetComponent<YBotNPCHealth>();
            if (health == null)
                health = npc.gameObject.AddComponent<YBotNPCHealth>();
            health.SetHitEffectPrefab(hitEffectPrefab);
            NPCGameStats.RegisterSpawn();
        }
    }

    public void DespawnNPCs()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("YBotNPCSpawner: NPC 제거는 Play Mode에서만 가능합니다.", this);
            return;
        }

        foreach (YBotNPC npc in spawnedNpcs)
        {
            if (npc != null)
                Destroy(npc.gameObject);
        }

        spawnedNpcs.Clear();
    }

    public void ApplyIdleDanceSettingToSpawnedNPCs()
    {
        if (!Application.isPlaying || !overrideIdleDanceSetting)
            return;

        RemoveDestroyedNPCs();
        foreach (YBotNPC npc in spawnedNpcs)
            npc.SetIdleDanceEnabled(idleDanceEnabled);
    }

    private void RemoveDestroyedNPCs()
    {
        spawnedNpcs.RemoveAll(npc => npc == null);
    }

    private static void AddCopies(List<YBotNPC> destination, YBotNPC prefab, int count)
    {
        for (int i = 0; i < count; i++)
            destination.Add(prefab);
    }

    private List<Material> CreateBalancedMaterialList(int count)
    {
        Material[] palette = { blueMaterial, greenMaterial, redMaterial };
        List<Material> result = new List<Material>(count);
        int baseCount = count / palette.Length;
        int remainder = count % palette.Length;

        for (int colorIndex = 0; colorIndex < palette.Length; colorIndex++)
        {
            int colorCount = baseCount + (colorIndex < remainder ? 1 : 0);
            for (int i = 0; i < colorCount; i++)
                result.Add(palette[colorIndex]);
        }

        Shuffle(result);
        return result;
    }

    private static void ApplyMaterial(YBotNPC npc, Material material)
    {
        Renderer[] renderers = npc.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer target in renderers)
        {
            Material[] sharedMaterials = target.sharedMaterials;
            for (int i = 0; i < sharedMaterials.Length; i++)
                sharedMaterials[i] = material;
            target.sharedMaterials = sharedMaterials;
        }
    }

    private static void Shuffle<T>(List<T> items)
    {
        for (int i = items.Count - 1; i > 0; i--)
        {
            int swapIndex = Random.Range(0, i + 1);
            (items[i], items[swapIndex]) = (items[swapIndex], items[i]);
        }
    }
}
