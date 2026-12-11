using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(YBotNPCSpawner))]
public class YBotNPCSpawnerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        bool changed = DrawDefaultInspector();
        EditorGUILayout.Space();

        YBotNPCSpawner spawner = (YBotNPCSpawner)target;
        if (changed && Application.isPlaying)
        {
            spawner.ApplyIdleDanceSettingToSpawnedNPCs();
            spawner.ApplyHitEffectSettingsToSpawnedNPCs();
            spawner.ApplyKickPoseYawOffsetToPlayer();
        }

        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            if (GUILayout.Button("Spawn NPCs", GUILayout.Height(28f)))
                foreach (Object selected in targets)
                    ((YBotNPCSpawner)selected).SpawnNPCs();

            if (GUILayout.Button("Despawn NPCs", GUILayout.Height(28f)))
                foreach (Object selected in targets)
                    ((YBotNPCSpawner)selected).DespawnNPCs();

            if (GUILayout.Button("Respawn NPCs", GUILayout.Height(28f)))
            {
                foreach (Object selected in targets)
                {
                    YBotNPCSpawner selectedSpawner = (YBotNPCSpawner)selected;
                    selectedSpawner.DespawnNPCs();
                    selectedSpawner.SpawnNPCs();
                }
            }
        }

        if (!Application.isPlaying)
            EditorGUILayout.HelpBox("NPC 생성/해제 버튼은 Play Mode에서 사용할 수 있습니다.", MessageType.Info);
    }
}

[CustomEditor(typeof(YBotNPC))]
public class YBotNPCEditor : Editor
{
    public override void OnInspectorGUI()
    {
        bool changed = DrawDefaultInspector();

        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            if (GUILayout.Button("Apply NPC Animation Settings"))
                foreach (Object selected in targets)
                    ((YBotNPC)selected).ApplyInspectorSettings();
        }

        if (changed && Application.isPlaying)
            foreach (Object selected in targets)
                ((YBotNPC)selected).ApplyInspectorSettings();

        if (!Application.isPlaying)
            EditorGUILayout.HelpBox("Dance/Type 변경은 Play Mode에서 즉시 적용됩니다.", MessageType.Info);
    }
}
