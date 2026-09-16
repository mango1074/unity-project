using UnityEngine;
using UnityEngine.Events;

/// 부모의 BoxCollider2D로 플레이어를 감지하고 모든 자식 일회성 스포너를 실행한다.
[RequireComponent(typeof(BoxCollider2D))]
public class EnemySpawnTrigger : MonoBehaviour
{
    [Tooltip("자식 소환이 시작될 때 경보음 등을 한 번 실행합니다.")]
    [SerializeField] private UnityEvent onTriggered = new UnityEvent();

    private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;
    private void Awake() => GetComponent<BoxCollider2D>().isTrigger = true;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!isActiveAndEnabled) return;
        bool isPlayer = other.CompareTag("Player")
            || (other.attachedRigidbody != null && other.attachedRigidbody.CompareTag("Player"));
        if (isPlayer) TriggerChildren();
    }

    public void TriggerChildren()
    {
        if (!isActiveAndEnabled) return;
        bool startedAny = false;
        // 손자 이하도 포함. 비활성화된 스포너는 실행하지 않는다.
        foreach (AreaEnemySpawner spawner in GetComponentsInChildren<AreaEnemySpawner>())
        {
            if (spawner.transform == transform) continue;
            // 각 자식이 일회성 여부를 관리하므로 재진입/다중 콜라이더에도 중복되지 않는다.
            if (spawner.TryTriggerSpawn()) startedAny = true;
        }
        if (startedAny) onTriggered.Invoke();
    }
}
