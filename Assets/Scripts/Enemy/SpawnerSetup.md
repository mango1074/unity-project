# 적 소환 설정

## 시간제: EnemySpawner

기존 동작대로 소환한 적이 비활성화된 뒤 `Spawn Interval`만큼 기다립니다.
그다음 `EnemySpawnSequence`가 3초간 흙을 흔들고 적을 풀에서 꺼냅니다.
기본값은 **5초 대기 + 3초 예고**입니다. 이펙트나 SpawnPoint 자식은 적으로 세지 않습니다.

## 구역 감지 부모 + 일회성 소환 자식

`Assets/Prefabs/Spawner.prefab`은 자식이 없는 단일 일회성 소환 지점입니다. 자기 Transform 위치에서 소환합니다.
`Assets/Prefabs/EnemySpawnTrigger.prefab`은 자식 없이 감지 구역만 제공합니다.
Spawner를 개별 배치한 뒤 감지 구역 아래에 원하는 개수만큼 넣으세요. 씬 루트에만 두면 자동 소환하지 않으며 외부 TriggerSpawn 호출이 필요합니다.
직접 만들 때는 다음 구조를 사용하세요.

```
감지 구역 (EnemySpawnTrigger + BoxCollider2D, Is Trigger)
├─ 소환 위치 A (AreaEnemySpawner + EnemySpawnSequence)
├─ 소환 위치 B (AreaEnemySpawner + EnemySpawnSequence)
└─ 소환 위치 C (AreaEnemySpawner + EnemySpawnSequence)
```

- 부모 BoxCollider2D의 Size/Offset으로 감지 구역을 조절합니다. 3D BoxCollider가 아닌 BoxCollider2D입니다.
- 부모 진입 시 활성화된 모든 자식/손자 AreaEnemySpawner가 동시에 예고를 시작합니다. 비활성 자식은 건너뜁니다.
- 자식은 직접 플레이어를 감지하지 않습니다. Collider가 필요하지 않습니다.
- 자식 위치마다 한 마리씩 소환하며, 재진입하거나 적이 죽어도 다시 소환하지 않습니다.
- 부모 On Triggered에는 구역 전체의 경보음을, 자식 On Triggered에는 개별 연출을 연결할 수 있습니다.
- 부모 TriggerChildren()은 전체를, 자식 TriggerSpawn()은 해당 자식만 실행합니다.
- 자식 하나를 추가하려면 Spawner.prefab을 부모 아래에 넣으세요. EnemySpawner와 함께 붙이지 마세요.
- EnemySpawner는 기존 독립적인 시간제 반복 소환용으로 유지됩니다.

플레이어 쪽에는 Player 태그와 Rigidbody2D/Collider2D가 필요합니다.
Physics 2D 레이어 충돌 설정에서 플레이어와 구역 콜라이더의 접촉이 허용되어야 합니다.

## 공통: EnemySpawnSequence

- Enemy Pool Index: PoolManager.prefabs의 적 슬롯, 기본 3.
- Emergence Duration: 흙 예고 시간, 기본 3초(게임 시간, 일시정지 시 함께 멈춤).
- Spawn Point: Spawner 프리팹에서는 비워져 있어 자기 위치를 사용합니다. 별도 자식 오브젝트는 필요 없습니다.
- Ground Offset: 적 루트에서 발밑까지의 차이, 현재 SPUM 기준 (0, -1).
- Dirt Effect Prefab: 기본 Resources/EnemySpawn/DirtSpawnEffect를 자동 사용합니다.

예고 중에는 적을 활성화하지 않으므로 이동/피격/공격 판정도 없습니다.
스포너를 비활성화하면 진행 중인 예고는 취소됩니다.
구역형의 한 번 발동 기록은 비활성화 후 다시 켜도 유지됩니다.
등장한 적은 Enemy의 `Spawn Action Delay`(기본 0.5초) 동안 제자리에서 대기한 뒤 이동/공격합니다.
대기 중에도 피격과 사망은 가능하며, 풀에서 재사용할 때 대기 시간이 다시 적용됩니다.
