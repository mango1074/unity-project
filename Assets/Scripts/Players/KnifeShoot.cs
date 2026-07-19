using UnityEngine;
using UnityEngine.InputSystem;

public class KnifeShoot : MonoBehaviour
{
    [Header("발사 설정")]
    [SerializeField] private float fireCooldown = 0.1f; // 발사 쿨타임(연사 방지)

    private Transform firePoint;       // 화살이 생성될 위치 (자신의 위치)
    private float lastFireTime = -999f;
    private Camera mainCamera;

    private void Awake()
    {
        mainCamera = Camera.main;
        firePoint = transform;
    }

    private void Update()
    {
        // 마우스가 가리키는 방향으로 캐릭터(또는 활)를 회전시키고 싶다면 유지
        //RotateTowardsMouse();

        // 마우스 좌클릭으로 발사
        if (Mouse.current.leftButton.wasPressedThisFrame && Manager.Instance.knifeNum > 0 && Time.time >= lastFireTime + fireCooldown)
        {
            Shoot();
            lastFireTime = Time.time;
        }
        // else if (Mouse.current.leftButton.wasPressedThisFrame)
        // {
        //     GetComponentsInChildren<Knife>()[0].KnifeCollect(); // 버그 확인용 회수용 (나중에 삭제 예정)
        // }
    }

    /// 캐릭터가 마우스 방향을 바라보도록 회전 (아직 안씀)
    private void RotateTowardsMouse()
    {
        Vector2 mouseWorldPos = mainCamera.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        Vector2 direction = (mouseWorldPos - (Vector2)transform.position).normalized;

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    /// 마우스 방향으로 화살을 생성하고 발사
    private void Shoot()
    {
        Manager.Instance.knifeNum--;

        Vector2 mouseWorldPos = mainCamera.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        Vector2 direction = (mouseWorldPos - (Vector2)firePoint.position).normalized;

        Transform knife = Manager.Instance.pool.Get(0).transform;
        knife.parent = transform;
        knife.position = Manager.Instance.player.transform.position;
        knife.rotation = Quaternion.FromToRotation(Vector3.down, direction);
        knife.GetComponent<Knife>().Init(direction);
    }
}
