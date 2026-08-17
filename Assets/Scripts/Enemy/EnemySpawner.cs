using Unity.VisualScripting;
using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [Header("소환 대기 시간(초)")]
    [SerializeField] private float spawnInterval = 5f;

    // 현재 대기 시간 누적용 타이머
    private float timer = 0f;

    private void Update()
    {
        // 활성화된(진짜 살아있는) 자식이 있으면 아무것도 하지 않음
        if (HasActiveChild())
        {
            timer = 0f;
            return;
        }

        // 활성화된 자식이 없으면 타이머 누적
        timer += Time.deltaTime;

        if (timer >= spawnInterval)
        {
            SpawnMonster();
            timer = 0f;
        }
    }
    /// 자식 중에 활성화(active) 상태인 오브젝트가 하나라도 있는지 확인
    private bool HasActiveChild()
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            if (transform.GetChild(i).gameObject.activeSelf)
            {
                return true;
            }
        }
        return false;
    }

    private void SpawnMonster()
    {
        // 스포너 위치에 몬스터 생성 후, 스포너의 자식으로 설정
        Enemy enemy = Manager.Instance.pool.Get(3).GetComponent<Enemy>();
        enemy.Init();
        enemy.transform.SetParent(transform);
        enemy.transform.localPosition = new Vector3(0,1f,0);
    }
}