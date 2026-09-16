using UnityEngine;

[CreateAssetMenu(menuName = "Combat/Player Base Stats", fileName = "PlayerBaseStats")]
public class PlayerStatData : ScriptableObject
{
    [Tooltip("시작 능력치입니다. 장비와 음식 효과는 이 에셋에 기록하지 않습니다.")]
    public StatValues values = StatValues.Default;
}
