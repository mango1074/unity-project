using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(PlayerStats))]
public class PlayerStatsEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("기본 수치는 Base Data에서 설정합니다. Play 중에는 아래에 최종 수치가 표시됩니다.", MessageType.Info);
            return;
        }
        var stats = (PlayerStats)target;
        var value = stats.Current;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("최종 능력치 (읽기 전용)", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("최대 체력", value.maxHealth.ToString("F1"));
        EditorGUILayout.LabelField("근접 / 투척 공격력", value.meleeDamage + " / " + value.throwDamage);
        EditorGUILayout.LabelField("방어력", value.defence + "%");
        EditorGUILayout.LabelField("치명타 확률 / 배율", value.criticalChance + "% / " + value.criticalMultiplier);
        EditorGUILayout.LabelField("이동 속도 / 공격 간격", value.moveSpeed + " / " + value.attackInterval + "초");
        EditorGUILayout.LabelField("칼 / 기둥 최대 개수", stats.MaxKnifeCount + " / " + stats.MaxPillarCount);
        foreach (string description in stats.DescribeModifiers()) EditorGUILayout.LabelField(description);
        var health = stats.GetComponent<PlayerHealth>();
        if (health != null)
        {
            EditorGUILayout.LabelField("현재 체력", health.Current + " / " + health.Maximum + (health.IsDead ? " (사망)" : ""));
            if (GUILayout.Button("테스트: 원래 피해 20 받기")) health.TakeDamage(20);
            if (GUILayout.Button("테스트: 체력 20 회복")) health.Heal(20);
            if (GUILayout.Button("테스트: 부활 / 체력 가득 채우기")) health.Revive();
        }
        var equipment = stats.GetComponent<EquipmentManager>();
        if (equipment != null)
        {
            foreach (EquipmentSlotType slot in System.Enum.GetValues(typeof(EquipmentSlotType)))
            {
                Item item = equipment.GetEquipped(slot);
                if (item != null && GUILayout.Button(slot + ": " + item.itemName + " (장착 해제)")) equipment.Unequip(slot);
            }
        }
        Repaint();
    }
}
