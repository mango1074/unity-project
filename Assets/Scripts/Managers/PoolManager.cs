using System.Collections.Generic;
using UnityEngine;

public class PoolManager : MonoBehaviour
{
    // 프리펩들을 보관할 변수
    public GameObject[] prefabs = new GameObject[0];

    // 프리펩으로 만든 오브젝트들을 담당하는 리스트
    public List<GameObject>[] pools;

    void Awake()
    {
        pools = new List<GameObject>[prefabs.Length]; // 리스트 배열 초기화

        for (int index = 0; index < pools.Length; index++)
        {
            pools[index] = new List<GameObject>(); // 각 리스트 초기화
        }
    }

    public GameObject Get(int index)
    {
        if (index < 0 || index >= prefabs.Length || prefabs[index] == null
            || pools == null || index >= pools.Length)
        {
            Debug.LogError("PoolManager: 등록된 프리팹과 풀 초기화를 확인하세요.", this);
            return null;
        }
        GameObject select = null;

        // 선택한 풀의 놀고 (비활성화 되어) 있는 게임오브젝트 접근
        // 발견하면 select 변수에 할당
        foreach (GameObject item in pools[index])
        {
            if (item != null && !item.activeSelf)
            {
                select = item;
                select.SetActive(true);
                break;
            }
        }
        // 못 찾으면 새롭게 생성하고 select 변수에 할당
        if (!select)
        {
            select = Instantiate(prefabs[index], transform); // 뒤의 transform은 만든 걸 GameManager 안에 넣게 만들어줌
            pools[index].Add(select);
        }
        return select;
    }

    // 숫자 ID와 이름 문자열을 사용하지 않고, 프리팹에 연결된 데이터로 찾는다.
    public bool TryGetEnemyPrefab(EnemyKind kind, EnemyData data, out Enemy prefab)
    {
        prefab = null;
        if (!TryFindEnemyIndex(kind, data, out int index)) return false;
        prefab = prefabs[index].GetComponent<Enemy>();
        return true;
    }

    public Enemy GetEnemy(EnemyKind kind, EnemyData data)
    {
        if (!TryFindEnemyIndex(kind, data, out int index))
        {
            Debug.LogError($"PoolManager: {kind} / {(data != null ? data.EnemyName : "미선택")}에 해당하는 프리팹을 하나만 등록하세요.", this);
            return null;
        }
        GameObject instance = Get(index);
        return instance != null ? instance.GetComponent<Enemy>() : null;
    }

    public Enemy GetEnemy(EnemySpawnSelection selection)
        => selection != null ? GetEnemy(selection.Kind, selection.Data) : null;

    private bool TryFindEnemyIndex(EnemyKind kind, EnemyData data, out int index)
    {
        index = -1;
        if (data == null || data.kind != kind) return false;
        for (int i = 0; i < prefabs.Length; i++)
        {
            if (!TryGetEnemyData(i, out EnemyData candidate) || candidate != data) continue;
            // 동일 데이터에 서로 다른 프리팹이 연결되면 임의로 하나를 고르지 않는다.
            if (index >= 0) return false;
            index = i;
        }
        return index >= 0;
    }

    // 기존 씬의 숫자 설정을 데이터 참조로 옮기기 위한 호환 경로.
    public bool TryGetEnemyData(int index, out EnemyData data)
    {
        data = null;
        if (index < 0 || index >= prefabs.Length || prefabs[index] == null) return false;
        Enemy enemy = prefabs[index].GetComponent<Enemy>();
        data = enemy != null ? enemy.Data : null;
        return data != null;
    }
}
