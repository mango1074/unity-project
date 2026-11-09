using System;
using UnityEngine;

public enum EnemyKind { Enemy, Boss }

/// 표시 이름이나 풀 번호가 바뀌어도 같은 데이터 에셋을 가리키는 선택값.
[Serializable]
public class EnemySpawnSelection
{
    [SerializeField] private EnemyKind kind;
    [SerializeField] private EnemyData data;

    public EnemyKind Kind => kind;
    public EnemyData Data => data;
    public bool IsValid => data != null && data.kind == kind;

    public EnemySpawnSelection() { }
    public EnemySpawnSelection(EnemyKind kind) { this.kind = kind; }
}
