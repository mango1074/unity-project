using UnityEngine;

[CreateAssetMenu(menuName = "Combat/Player Base Stats", fileName = "PlayerBaseStats")]
public class PlayerStatData : ScriptableObject
{
    [Tooltip("시작 능력치입니다. 장비와 음식 효과는 이 에셋에 기록하지 않습니다.")]
    public StatValues values = StatValues.Default;

    [Header("Knife / Pillar Capacity")]
    [Tooltip("동시에 던질 수 있는 칼의 최대 개수. 회수하면 다시 사용할 수 있습니다.")]
    [Min(0)] public int maxKnifeCount = 5;
    [Tooltip("동시에 설치 가능한 기둥 개수. 한도 초과 설치 시 가장 오래된 기둥을 교체합니다. 0이면 설치 불가.")]
    [Min(0)] public int maxPillarCount = 3;
}
