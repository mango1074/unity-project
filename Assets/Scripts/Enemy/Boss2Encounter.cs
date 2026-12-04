using UnityEngine;

/// 방 진입 -> 입구 봉쇄 -> 보스 착지 -> 전투 -> 처치 시 개방. 같은 전투는 한 번만 시작한다.
[DefaultExecutionOrder(-200)]
[RequireComponent(typeof(BoxCollider2D))]
public class Boss2Encounter : MonoBehaviour
{
    public enum EncounterState { Ready, Entering, Fighting, Completed, Cancelled }
    [SerializeField] private Boss2 boss;
    [SerializeField] private GameObject entranceWall;
    private EncounterState state;
    private Vector3 bossStartPosition;
    public EncounterState State => state;
    internal Enemy ManagedBoss => boss;
    internal Vector3 RoomCenter => transform.TransformPoint(GetComponent<BoxCollider2D>().offset);

    private void Awake()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
        if (entranceWall != null) entranceWall.SetActive(false);
        if (boss != null)
        {
            bossStartPosition = boss.transform.position;
            boss.gameObject.SetActive(false);
        }
    }

    private void OnTriggerEnter2D(Collider2D other) => CheckPlayer(other);
    private void OnTriggerStay2D(Collider2D other) => CheckPlayer(other);

    private void CheckPlayer(Collider2D other)
    {
        // 음식/칼/InteractArea가 아니라 플레이어의 실제 몸체가 들어왔을 때만 시작한다.
        if (other.isTrigger || other.gameObject.layer != LayerMask.NameToLayer("Player")) return;
        if (other.GetComponentInParent<PlayerHealth>() != null) BeginEncounter();
    }

    public void BeginEncounter()
    {
        if (!isActiveAndEnabled || !CaveVisitReset.AllowsSpawning(this) || state != EncounterState.Ready || boss == null || entranceWall == null) return;
        state = EncounterState.Entering;
        CaveVisitReset.ClearEnemiesForBarrier(this, boss);
        entranceWall.SetActive(true);
        boss.gameObject.SetActive(true);
        boss.PlayEntrance();
    }

    private void Update()
    {
        if (state != EncounterState.Entering && state != EncounterState.Fighting) return;
        if (boss == null || boss.IsDead)
        {
            state = EncounterState.Completed;
            if (entranceWall != null) entranceWall.SetActive(false);
        }
        else if (!boss.isActiveAndEnabled)
        {
            state = EncounterState.Cancelled;
            if (entranceWall != null) entranceWall.SetActive(false);
        }
        else if (state == EncounterState.Entering && !boss.IsEntering)
            state = EncounterState.Fighting;
    }

    internal void ResetForDeparture()
    {
        state = EncounterState.Ready;
        if (entranceWall != null) entranceWall.SetActive(false);
        if (boss == null) return;
        boss.gameObject.SetActive(false);
        boss.transform.position = bossStartPosition;
        var body = boss.GetComponent<Rigidbody2D>();
        if (body != null) body.position = bossStartPosition;
    }

    private void OnDisable()
    {
        if (entranceWall != null) entranceWall.SetActive(false);
        if (state == EncounterState.Entering || state == EncounterState.Fighting)
        {
            state = EncounterState.Cancelled;
            if (boss != null) boss.gameObject.SetActive(false);
        }
    }
}
