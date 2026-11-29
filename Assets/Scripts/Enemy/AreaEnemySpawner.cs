using UnityEngine;
using UnityEngine.Events;

/// 부모 감지 영역에서 호출하는 일회성 스포너. 자체적으로 플레이어를 감지하지 않는다.
[RequireComponent(typeof(EnemySpawnSequence))]
public class AreaEnemySpawner : MonoBehaviour
{
    [Tooltip("경보음 AudioSource.Play 등의 함수를 연결할 수 있습니다.")]
    [SerializeField] private UnityEvent onTriggered = new UnityEvent();
    private EnemySpawnSequence sequence;
    private bool hasTriggered;
    public bool HasTriggered => hasTriggered;

    private void Awake()
    {
        sequence = GetComponent<EnemySpawnSequence>();
    }
    // 기존 UnityEvent에서 연결한 함수 이름은 유지한다.
    public void TriggerSpawn() => TryTriggerSpawn();

    public bool TryTriggerSpawn()
    {
        if (!isActiveAndEnabled || hasTriggered) return false;
        if (sequence == null) sequence = GetComponent<EnemySpawnSequence>();
        if (!sequence.TrySpawn(alwaysChasePlayer: true)) return false;
        hasTriggered = true;
        onTriggered.Invoke();
        return true;
    }
    private void OnDisable()
    {
        if (sequence != null) sequence.CancelSpawn();
    }
    internal void ResetForVisit()
    {
        hasTriggered = false;
        if (sequence == null) sequence = GetComponent<EnemySpawnSequence>();
        if (sequence != null) sequence.ResetForVisit();
    }
}
